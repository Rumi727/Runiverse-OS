Shader "Custom/SimpleMeshOutline"
{
    // 외곽선 = 시선이 물체 표면에서 (갭, 갭 + 두께] 거리 안을 지나가는 픽셀.
    // 물체를 감싸는 박스를 그리고, 픽셀마다 메시의 거리장(SDF)을 따라 레이마칭해서 판정함.
    // 인스턴스별 데이터(트랜스폼, 색, 갭, 두께)는 OutlineRenderer가 _OutlineInstances 버퍼로 넘김.
    Properties
    {
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Int) = 4
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    #define MAX_STEPS 64
    // 갭이 감싸는 구 반지름의 이 배수보다 크면 레이마칭 대신 지지 함수로 계산 (OutlineRenderer.FarFieldRatio와 같아야 함)
    #define FAR_FIELD_RATIO 1.5

    struct OutlineInstance
    {
        float4x4 objectToWorld;
        float4x4 worldToObject;
        float4 color;
        float4 shape; // x: 갭, y: 두께, z: 플래그 (1 = 갭 픽셀, 2 = 두께 픽셀, 4 = 각진 모서리)
    };

    StructuredBuffer<OutlineInstance> _OutlineInstances;
    int _StartIndex;

    Texture3D<float> _SdfTex;
    SamplerState sampler_linear_clamp;
    float4 _SdfMin;  // xyz: 거리장 볼륨 최소 좌표 (로컬)
    float4 _SdfSize; // xyz: 볼륨 크기 (로컬), w: 복셀 크기
    Texture3D<float4> _FarTex; // 넓은 볼륨. xyz: 최근접 표면점까지 벡터, w: 거리
    float4 _FarMin;
    float4 _FarSize;
    Texture2D<float4> _SupportTex; // 팔면체 매핑. xyz: 그 방향으로 가장 먼 정점 (볼륨 중심 기준), w: 지지 함수 값
    Texture2D<float4> _PlaneTex; // 볼록 메시의 면 평면 (한 줄). xyz: 바깥 노멀, w: 위치 (dot(노멀, p) <= w가 안쪽)
    int _PlaneCount; // 0이면 볼록하지 않거나 평면이 너무 많은 메시 → 각진 모서리를 지원하지 않음

    struct appdata
    {
        float4 vertex : POSITION;
        uint instanceID : SV_InstanceID;
    };

    struct v2f
    {
        float4 pos : SV_POSITION;
        float3 localPos : TEXCOORD0;
        nointerpolation uint index : TEXCOORD1;
        nointerpolation float2 radius : TEXCOORD2; // x: 안쪽 반경(갭), y: 바깥 반경(갭 + 두께), 로컬 단위
        nointerpolation float farField : TEXCOORD3;  // 1이면 지지 함수로 계산
    };

    float LocalScale(OutlineInstance inst)
    {
        return (length(inst.objectToWorld._m00_m10_m20) + length(inst.objectToWorld._m01_m11_m21) + length(inst.objectToWorld._m02_m12_m22)) / 3.0;
    }

    // 화면 1픽셀이 물체 중심 깊이에서 로컬 단위로 얼마인지
    float LocalPerPixel(OutlineInstance inst)
    {
        float3 centerWS = mul(inst.objectToWorld, float4(_SdfMin.xyz + _SdfSize.xyz * 0.5, 1)).xyz;
        float scale = LocalScale(inst);
        float projY = abs(UNITY_MATRIX_P[1][1]);
        float worldPerPixel = unity_OrthoParams.w > 0.5
            ? 2.0 / (projY * _ScreenParams.y)
            : 2.0 * max(-mul(UNITY_MATRIX_V, float4(centerWS, 1)).z, 1e-4) / (projY * _ScreenParams.y);
        return worldPerPixel / max(scale, 1e-6);
    }

    float2 OutlineRadius(OutlineInstance inst)
    {
        uint flags = (uint)inst.shape.z;
        float perPixel = (flags & 3) != 0 ? LocalPerPixel(inst) : 1.0;
        float gapValue = inst.shape.x * ((flags & 1) ? perPixel : 1.0);
        float widthValue = inst.shape.y * ((flags & 2) ? perPixel : 1.0);
        return float2(gapValue, gapValue + widthValue);
    }

    // 0: 박스 프록시, 1: 고리 프록시. 인스턴스마다 둘 중 하나만 그려지고 나머지는 정점을 버림
    int _ProxyMode;
    float _Convex; // 1이면 볼록 메시 → 항상 지지 함수로 계산
    float _CenterGap; // 볼륨 중심에서 메시까지 거리 (볼록이면 0)
    float _RingOuterScale; // 다각형 고리가 바깥 원을 완전히 덮도록 하는 배율 (1 / cos(PI / 분할 수))

    bool IsSharp(OutlineInstance inst)
    {
        return ((uint)inst.shape.z & 4) != 0 && _PlaneCount > 0;
    }

    v2f vert(appdata v)
    {
        v2f o = (v2f)0;
        uint index = (uint)_StartIndex + v.instanceID;
        OutlineInstance inst = _OutlineInstances[index];
        float2 radius = OutlineRadius(inst);
        o.index = index;
        o.radius = radius;

        // 물체를 감싸는 구 기준으로, 외곽선이 생길 수 있는 영역 = 중심에서 시선까지 거리가 (안쪽 - 구 반지름, 바깥 + 구 반지름) 사이
        float3 centerWS = mul(inst.objectToWorld, float4(_SdfMin.xyz + _SdfSize.xyz * 0.5, 1)).xyz;
        float boundRadius = length(_SdfSize.xyz) * 0.5;
        float scaleX = length(inst.objectToWorld._m00_m10_m20), scaleY = length(inst.objectToWorld._m01_m11_m21), scaleZ = length(inst.objectToWorld._m02_m12_m22);
        // 중심에서 시선까지 거리가 (갭 - 중심에서 메시까지 거리)보다 작으면 시선이 반드시 갭 안을 지나감
        float rhoIn = (radius.x - _CenterGap) * min(scaleX, min(scaleY, scaleZ));
        float rhoOut = (radius.y + boundRadius) * max(scaleX, max(scaleY, scaleZ));

        bool ortho = unity_OrthoParams.w > 0.5;
        float3 toCenter = centerWS - _WorldSpaceCameraPos;
        float centerDistance = length(toCenter);
        // 카메라가 갭 안쪽 깊이 있으면 모든 시선이 갭 안을 지나가므로 외곽선 없음
        bool hidden = !ortho && rhoIn > 0 && centerDistance < rhoIn;
        // 갭이 커서 가운데가 비면 고리만 그림 (박스로 그리면 빈 가운데까지 전부 계산하게 됨)
        bool farField = _Convex > 0.5 || radius.x > boundRadius * FAR_FIELD_RATIO;
        // 가운데 구멍이 충분히 클 때만 고리가 박스보다 이득
        // 각진 모서리는 박스 안에서 평면으로 직접 계산하므로 고리를 쓰지 않음
        bool ring = !IsSharp(inst) && farField && radius.x - _CenterGap > boundRadius && (ortho || centerDistance > rhoOut * 1.001);
        o.farField = farField ? 1 : 0;
        if (hidden || ring != (_ProxyMode == 1))
        {
            o.pos = float4(2, 2, 2, 1); // 모든 정점이 같은 화면 밖 점 → 삼각형이 그려지지 않음
            return o;
        }

        float3 worldPos;
        if (ring)
        {
            // 중심을 지나고 시선에 수직인 평면 위의 고리. 원근이면 구에 접하는 원뿔이 평면과 만나는 반지름으로 환산
            float3 viewDir = ortho ? -UNITY_MATRIX_V[2].xyz : toCenter / centerDistance;
            float3 right = normalize(cross(viewDir, abs(viewDir.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0)));
            float3 up = cross(right, viewDir);
            float d2 = centerDistance * centerDistance;
            float rIn = ortho ? rhoIn : rhoIn * centerDistance * rsqrt(max(d2 - rhoIn * rhoIn, 1e-8));
            float rOut = ortho ? rhoOut : rhoOut * centerDistance * rsqrt(max(d2 - rhoOut * rhoOut, 1e-8));
            float r = v.vertex.z > 0.5 ? rOut * _RingOuterScale : rIn;
            worldPos = centerWS + (right * v.vertex.x + up * v.vertex.y) * r;
            o.localPos = mul(inst.worldToObject, float4(worldPos, 1)).xyz;
        }
        else
        {
            // 거리장 볼륨을 바깥 반경만큼 키운 박스 (기본 큐브 메시는 -0.5 ~ 0.5)
            float3 boxMin = _SdfMin.xyz - radius.y;
            float3 boxMax = _SdfMin.xyz + _SdfSize.xyz + radius.y;
            o.localPos = lerp(boxMin, boxMax, v.vertex.xyz + 0.5);
            worldPos = mul(inst.objectToWorld, float4(o.localPos, 1)).xyz;
        }

        o.pos = mul(UNITY_MATRIX_VP, float4(worldPos, 1));
        return o;
    }

    // 로컬 좌표에서 메시 표면까지 거리
    float SurfaceDistance(float3 p)
    {
        // 정밀 볼륨 안 (표면 근처)
        float3 uvw = (p - _SdfMin.xyz) / _SdfSize.xyz;
        if (all(uvw >= 0) && all(uvw <= 1))
            return _SdfTex.SampleLevel(sampler_linear_clamp, uvw, 0);

        // 넓은 볼륨 안
        float3 farUvw = (p - _FarMin.xyz) / _FarSize.xyz;
        if (all(farUvw >= 0) && all(farUvw <= 1))
            return _FarTex.SampleLevel(sampler_linear_clamp, farUvw, 0).w;

        // 그보다 멀면: 넓은 볼륨 경계 점의 최근접 표면점까지 거리 (멀수록 정확해짐)
        float3 lo = _FarMin.xyz, hi = _FarMin.xyz + _FarSize.xyz;
        float3 q = clamp(p, lo, hi);
        float3 closest = q + _FarTex.SampleLevel(sampler_linear_clamp, saturate(farUvw), 0).xyz;
        float distance = length(p - closest);

        // 보정: 찾은 표면점에서 p 쪽으로 가다 볼륨 경계를 만나는 점의 최근접 표면점도 확인 (더 가까우면 채택)
        [unroll]
        for (int i = 0; i < 2; i++)
        {
            float3 dir = (p - closest) / max(distance, 1e-6);
            float3 exitT = ((dir > 0 ? hi : lo) - closest) / (abs(dir) > 1e-6 ? dir : 1e-6);
            float3 boundary = closest + dir * (min(min(exitT.x, exitT.y), exitT.z) * 0.999);
            float3 candidate = boundary + _FarTex.SampleLevel(sampler_linear_clamp, saturate((boundary - lo) / _FarSize.xyz), 0).xyz;
            float candidateDistance = length(p - candidate);
            if (candidateDistance < distance)
            {
                distance = candidateDistance;
                closest = candidate;
            }
        }
        return distance;
    }

    // 표면에서 radius 거리인 껍질과 만나는지 스피어 트레이싱. 만나면 t를 그 지점으로 옮기고 true
    // 허용 오차는 t에서의 픽셀 크기에 비례 (먼 곳/스치는 시선에서 스텝이 바닥나 점 노이즈가 생기는 것 방지)
    bool TraceShell(float3 ro, float3 rd, inout float t, float tEnd, float radius, float2 cone)
    {
        [loop]
        for (int i = 0; i < MAX_STEPS; i++)
        {
            float epsilon = cone.x + cone.y * t;
            float d = SurfaceDistance(ro + rd * t) - radius;
            if (d < epsilon)
                return true;
            t += d;
            if (t > tEnd)
                return false;
        }
        return false;
    }

    float2 OctEncode(float3 n)
    {
        n /= abs(n.x) + abs(n.y) + abs(n.z);
        if (n.z < 0)
            n.xy = (1 - abs(n.yx)) * (n.xy >= 0 ? 1 : -1);
        return n.xy * 0.5 + 0.5;
    }

    // 그 방향으로 가장 먼 정점. 보간하면 서로 다른 정점이 섞여 껍질 밖의 점이 나오므로 가장 가까운 텍셀을 그대로 씀
    float3 SupportPoint(float3 direction)
    {
        uint width, height;
        _SupportTex.GetDimensions(width, height);
        uint2 texel = min((uint2)(OctEncode(direction) * float2(width, height)), uint2(width, height) - 1);
        return _SupportTex.Load(int3(texel, 0)).xyz;
    }

    // 시선에 수직인 평면(e1, e2)에서 본 볼록 껍질의 지지점에서 시선 위치를 뺀 점 (원점까지 거리 = 시선과 껍질 사이 거리)
    float2 SupportOffset(float2 direction, float3 e1, float3 e2, float2 linePoint)
    {
        float3 s = SupportPoint(normalize(e1 * direction.x + e2 * direction.y));
        return float2(dot(s, e1), dot(s, e2)) - linePoint;
    }

    // 원점에서 선분 ab까지 가장 가까운 점
    float2 ClosestOnSegment(float2 a, float2 b)
    {
        float2 ab = b - a;
        float t = saturate(-dot(a, ab) / max(dot(ab, ab), 1e-20));
        return a + ab * t;
    }

    // 시선(직선)과 메시의 볼록 껍질 사이 최단 거리. 갭이 물체보다 충분히 크면 오목한 부분은 외곽선에 영향이 없으므로 이걸로 충분
    // 시선에 수직인 평면에 투영하면 점과 볼록 다각형 사이 거리가 되므로 2D GJK로 구함.
    // 지지 맵에서 실제 정점을 가져와 그 정점들의 다각형까지 거리를 구하므로 변이 곧고 정확함
    // center: 지지 맵 기준점, 반환 y: 최단 지점의 시선 위치 t
    float2 FarFieldDistance(float3 ro, float3 rd, float3 center)
    {
        float tc = dot(center - ro, rd);
        float3 w = ro + rd * tc - center; // 중심에서 시선으로 내린 수선 (시선에 수직)
        float wLength = length(w);
        float3 e1 = wLength > 1e-6 ? w / wLength : normalize(cross(rd, abs(rd.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0)));
        float3 e2 = cross(rd, e1);
        float2 linePoint = float2(wLength, 0);

        // 단체(simplex)는 점 1개 또는 선분 a-b. v = 단체에서 원점에 가장 가까운 점
        float2 a = SupportOffset(float2(1, 0), e1, e2, linePoint);
        float2 b = a;
        float2 v = a;
        [loop]
        for (int i = 0; i < 24; i++)
        {
            float vv = dot(v, v);
            if (vv < 1e-14)
                break;

            float2 p = SupportOffset(-v, e1, e2, linePoint);
            // 새 지지점이 v보다 원점 쪽으로 나아가지 않으면 수렴
            if (vv - dot(v, p) <= vv * 1e-6)
                break;

            // 삼각형 p-a-b가 원점을 감싸면 시선이 껍질을 통과 (거리 0)
            float c1 = p.x * a.y - p.y * a.x, c2 = a.x * b.y - a.y * b.x, c3 = b.x * p.y - b.y * p.x;
            if ((c1 >= 0 && c2 >= 0 && c3 >= 0) || (c1 <= 0 && c2 <= 0 && c3 <= 0))
            {
                if (abs(c1) + abs(c2) + abs(c3) > 1e-12)
                {
                    v = 0;
                    break;
                }
            }

            // 새 점을 포함한 두 선분 중 원점에 더 가까운 쪽을 남김
            float2 va = ClosestOnSegment(p, a), vb = ClosestOnSegment(p, b);
            if (dot(va, va) <= dot(vb, vb))
            {
                b = a;
                v = va;
            }
            else
                v = vb;
            a = p;
        }
        return float2(length(v), tc);
    }

    // 각진 모서리: 면 평면들을 radius만큼 바깥으로 민 다면체와 시선이 만나는지 판정 (x: 안쪽, y: 바깥 반경).
    // 뾰족한 꼭짓점이 끝없이 길어지지 않도록 정밀 볼륨 박스를 같은 반경만큼 키운 것과 교차시킴 (정육면체는 그대로 정육면체).
    // 바깥 다면체와 만나는 첫 위치를 반환하고, 바깥과 안 만나거나 안쪽과 만나면 음수
    float SharpOutline(float3 ro, float3 rd, float2 radius)
    {
        float3 inv = 1.0 / rd;
        float3 t0 = (_SdfMin.xyz - ro) * inv;
        float3 t1 = (_SdfMin.xyz + _SdfSize.xyz - ro) * inv;
        float3 tSmall = min(t0, t1), tLarge = max(t0, t1);
        float3 grow = abs(inv); // 박스를 radius만큼 키우면 각 축의 진입/진출 t가 radius / |rd|만큼 바깥으로 이동
        float2 enter = max(max(max(tSmall.x - grow.x * radius, tSmall.y - grow.y * radius), tSmall.z - grow.z * radius), 0);
        float2 exit = min(min(tLarge.x + grow.x * radius, tLarge.y + grow.y * radius), tLarge.z + grow.z * radius);

        [loop]
        for (int i = 0; i < _PlaneCount; i++)
        {
            float4 plane = _PlaneTex.Load(int3(i, 0, 0));
            float denominator = dot(plane.xyz, rd);
            float2 numerator = plane.w + radius - dot(plane.xyz, ro); // 시선 시작점이 평면 안쪽이면 양수
            if (denominator < -1e-9)
                enter = max(enter, numerator / denominator);
            else if (denominator > 1e-9)
                exit = min(exit, numerator / denominator);
            else
                exit = numerator < 0 ? -1 : exit; // 평면과 나란하고 바깥에 있으면 만나지 않음

            if (enter.y > exit.y)
                return -1; // 바깥 다면체와도 만나지 않음
        }
        return enter.x <= exit.x ? -1 : enter.y;
    }

    float DeviceDepth(OutlineInstance inst, float3 localPoint)
    {
        float4 clip = mul(UNITY_MATRIX_VP, mul(inst.objectToWorld, float4(localPoint, 1)));
        float depth = clip.z / clip.w;
        #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
        depth = depth * 0.5 + 0.5;
        #endif
        return depth;
    }

    fixed4 frag(v2f i, out float outDepth : SV_Depth) : SV_Target
    {
        OutlineInstance inst = _OutlineInstances[i.index];
        float innerRadius = i.radius.x;
        float outerRadius = i.radius.y;

        // 로컬 공간의 시선 (비균일 스케일이어도 거리장과 같은 공간에서 계산)
        float3 rd, ro;
        if (unity_OrthoParams.w > 0.5)
        {
            float3 forwardWS = -UNITY_MATRIX_V[2].xyz;
            rd = normalize(mul((float3x3)inst.worldToObject, forwardWS));
            ro = i.localPos - rd * (dot(_SdfSize.xyz, 1) + outerRadius) * 4;
        }
        else
        {
            ro = mul(inst.worldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
            rd = normalize(i.localPos - ro);
        }

        // 볼륨을 감싸는 구로 빠르게 걸러내기: 확실히 바깥이거나 확실히 갭 안쪽이면 레이마칭 생략
        float3 center = _SdfMin.xyz + _SdfSize.xyz * 0.5;
        float boundRadius = length(_SdfSize.xyz) * 0.5;
        float3 oc = center - ro;
        float closestT = max(dot(oc, rd), 0);
        float centerDistance = length(oc - rd * closestT);
        // 각진 모서리면 바깥 반경만큼 키운 박스의 감싸는 구까지 퍼질 수 있음
        bool sharp = IsSharp(inst);
        if (centerDistance > boundRadius + outerRadius * (sharp ? 1.7320508 : 1) || centerDistance + _CenterGap < innerRadius)
            discard;

        if (sharp)
        {
            float tSharp = SharpOutline(ro, rd, float2(innerRadius, outerRadius));
            if (tSharp < 0)
                discard;
            outDepth = DeviceDepth(inst, ro + rd * tSharp);
            return inst.color;
        }

        // 바깥 반경까지 키운 박스와 시선의 교차 구간
        float3 boxMin = _SdfMin.xyz - outerRadius;
        float3 boxMax = _SdfMin.xyz + _SdfSize.xyz + outerRadius;
        float3 inv = 1.0 / rd;
        float3 t0 = (boxMin - ro) * inv;
        float3 t1 = (boxMax - ro) * inv;
        float3 tSmall = min(t0, t1);
        float3 tLarge = max(t0, t1);
        float tEnter = max(max(max(tSmall.x, tSmall.y), tSmall.z), 0);
        float tExit = min(min(tLarge.x, tLarge.y), tLarge.z);
        if (tEnter > tExit)
            discard;

        // 볼록 껍질까지 거리 = 실제 거리의 하한 (볼록 메시거나 갭이 충분히 크면 사실상 정확한 값)
        float2 hull = FarFieldDistance(ro, rd, center);
        bool behind = unity_OrthoParams.w < 0.5 && hull.y < 0;
        if (i.farField > 0.5)
        {
            if (hull.x <= innerRadius || hull.x > outerRadius || behind)
                discard;
            outDepth = DeviceDepth(inst, ro + rd * max(hull.y, 0));
            return inst.color;
        }

        // 오목한 메시: 하한이 바깥 반경보다 크면 확실히 외곽선 밖
        float margin = _SdfSize.w;
        if (hull.x - margin > outerRadius)
            discard;

        // 상한: 중심에 가장 가까운 구간의 몇 점에서 거리장 값 중 최솟값
        float upper = 1e9, tUpper = tEnter;
        float sampleStart = clamp(hull.y - boundRadius, tEnter, tExit);
        float sampleEnd = clamp(hull.y + boundRadius, tEnter, tExit);
        [unroll]
        for (int k = 0; k < 4; k++)
        {
            float ts = lerp(sampleStart, sampleEnd, (k + 0.5) / 4);
            float ds = SurfaceDistance(ro + rd * ts);
            if (ds < upper)
            {
                upper = ds;
                tUpper = ts;
            }
        }
        if (upper <= innerRadius)
            discard; // 확실히 갭(또는 물체) 안을 지나감
        if (hull.x - margin > innerRadius && upper <= outerRadius)
        {
            outDepth = DeviceDepth(inst, ro + rd * tUpper); // 확실히 외곽선
            return inst.color;
        }

        // 애매한 픽셀만 레이마칭
        // 허용 오차: 복셀의 일부 + 반 픽셀 (원근이면 거리에 비례)
        float pixel = 2.0 / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
        float2 cone = unity_OrthoParams.w > 0.5
            ? float2(_SdfSize.w * 0.02 + 0.5 * pixel / LocalScale(inst), 0)
            : float2(_SdfSize.w * 0.02, 0.5 * pixel);

        float t = tEnter;
        if (!TraceShell(ro, rd, t, tExit, outerRadius, cone))
            discard;

        float tOutline = t;
        if (TraceShell(ro, rd, t, tExit, innerRadius, cone))
            discard; // 갭(또는 물체) 안을 지나가는 시선

        outDepth = DeviceDepth(inst, ro + rd * tOutline);
        return inst.color;
    }
    ENDCG

    // URP
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite Off
            ZTest [_ZTest]
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            ENDCG
        }
    }

    // Built-in
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Name "Outline"
            Cull Front ZWrite Off
            ZTest [_ZTest]
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            ENDCG
        }
    }
}
