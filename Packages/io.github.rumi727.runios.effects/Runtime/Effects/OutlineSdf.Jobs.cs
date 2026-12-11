#nullable enable
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace RuniOS.Effects
{
    // 잡들은 CompileSynchronously로 컴파일함. 에디터에서 Burst 컴파일이 끝나기 전에 스케줄하면
    // 관리 코드로 대신 돌아서 굽기가 수십 배 느려지기 때문 (첫 사용 때 한 번 컴파일을 기다림, 빌드에는 영향 없음)
    public sealed partial class OutlineSdf
    {
        /// <summary>볼륨의 격자 배치</summary>
        struct Layout
        {
            public int3 dims;
            public float3 min;
            public float voxel;

            public readonly float3 size => (float3)dims * voxel;
            public readonly int count => dims.x * dims.y * dims.z;

            public readonly float3 Center(int x, int y, int z) => min + ((new float3(x, y, z) + 0.5f) * voxel);

            /// <param name="padding">바운드 바깥으로 덮을 여유 (메시의 가장 긴 변 대비 비율)</param>
            public static Layout Create(float3 boundsMin, float3 boundsMax, int resolution, float padding)
            {
                float3 extent = boundsMax - boundsMin;
                float longest = math.max(math.cmax(extent), 1e-4f);
                float voxel = (longest * (1 + (padding * 2))) / resolution;
                int3 dims = math.max((int3)math.ceil(((extent / voxel) + resolution) - (longest / voxel)), 2);
                return new Layout { dims = dims, min = ((boundsMin + boundsMax) * 0.5f) - ((float3)dims * (voxel * 0.5f)), voxel = voxel };
            }
        }

        /// <summary>볼륨 하나를 굽는 데 쓰는 배열들</summary>
        struct Volume
        {
            public Layout layout;
            /// <summary>최근접점까지 거리의 제곱 (아직 모르면 무한대). <see cref="SeedJob"/>이 초기화함</summary>
            public NativeArray<float> best;
            public NativeArray<float3> closest;
            /// <summary>최근접 면이 이 복셀을 얼마나 정면으로 보는지 (부호 = 안팎)</summary>
            public NativeArray<float> facing;
            /// <summary>삼각형에서 직접 최근접점을 구한 복셀이면 1</summary>
            public NativeArray<byte> seeded;
            /// <summary>half 형식. 채널 1개(거리) 또는 4개(최근접점 벡터 + 거리)</summary>
            public NativeArray<ushort> data;

            public static Volume Allocate(Layout layout, int channels)
            {
                int count = layout.count;
                return new Volume
                {
                    layout = layout,
                    best = new NativeArray<float>(count, Allocator.Persistent, NativeArrayOptions.UninitializedMemory),
                    closest = new NativeArray<float3>(count, Allocator.Persistent, NativeArrayOptions.UninitializedMemory),
                    facing = new NativeArray<float>(count, Allocator.Persistent),
                    seeded = new NativeArray<byte>(count, Allocator.Persistent),
                    data = new NativeArray<ushort>(count * channels, Allocator.Persistent, NativeArrayOptions.UninitializedMemory)
                };
            }

            public readonly void Dispose()
            {
                // ReSharper disable PossiblyImpureMethodCallOnReadonlyVariable
                best.Dispose();
                closest.Dispose();
                facing.Dispose();
                seeded.Dispose();
                data.Dispose();
                // ReSharper restore PossiblyImpureMethodCallOnReadonlyVariable
            }
        }

        /// <summary>진행 중인 굽기. 모든 잡이 끝나면 <see cref="Poll"/>이 결과를 텍스처로 옮기고 해제함</summary>
        sealed class Baking
        {
            public JobHandle handle;
            public Volume fine;
            public Volume coarse;
            public NativeArray<float4> support;
            /// <summary>[0]: 볼록하지 않으면 1</summary>
            public NativeArray<int> nonConvex;
            /// <summary>[0]: <see cref="centerGap"/></summary>
            public NativeArray<float> centerGap;
            /// <summary>볼록 메시의 면 평면들. xyz: 바깥 노멀, w: 노멀 방향 위치 (로컬 좌표에서 dot(노멀, p) ≤ w가 안쪽)</summary>
            public NativeArray<float4> planes;
            /// <summary>[0]: <see cref="planes"/>에서 쓰는 개수 (볼록하지 않거나 <see cref="MaxPlaneCount"/>개보다 많으면 0)</summary>
            public NativeArray<int> planeCount;

            NativeArray<float3> vertices;
            NativeArray<int> indices;
            NativeArray<float3> points;
            NativeArray<int> pointCount;

            public static Baking Schedule(Mesh mesh)
            {
                Baking baking = new Baking();
                ReadMesh(mesh, out baking.vertices, out baking.indices);

                // 바운드에 따라 볼륨 크기가 정해지므로 이 단계만 바로 실행
                baking.points = new NativeArray<float3>(baking.vertices.Length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                baking.pointCount = new NativeArray<int>(1, Allocator.Persistent);
                NativeArray<float3> bounds = new NativeArray<float3>(2, Allocator.TempJob);
                new PrepareJob
                {
                    vertices = baking.vertices,
                    indices = baking.indices,
                    points = baking.points,
                    pointCount = baking.pointCount,
                    bounds = bounds
                }.Run();

                float3 boundsMin = bounds[0], boundsMax = bounds[1];
                bounds.Dispose();
                if (baking.indices.Length == 0)
                    boundsMin = boundsMax = float3.zero;

                baking.fine = Volume.Allocate(Layout.Create(boundsMin, boundsMax, FineResolution, 0.1f), 1);
                baking.coarse = Volume.Allocate(Layout.Create(boundsMin, boundsMax, CoarseResolution, 1f), 4);
                baking.support = new NativeArray<float4>(SupportResolution * SupportResolution, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                baking.nonConvex = new NativeArray<int>(1, Allocator.Persistent);
                baking.centerGap = new NativeArray<float>(1, Allocator.Persistent);
                baking.planes = new NativeArray<float4>(MaxPlaneCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                baking.planeCount = new NativeArray<int>(1, Allocator.Persistent);

                JobHandle fineHandle = ScheduleVolume(baking.fine, baking.vertices, baking.indices, false);
                JobHandle coarseHandle = ScheduleVolume(baking.coarse, baking.vertices, baking.indices, true);

                float3 center = baking.fine.layout.min + (baking.fine.layout.size * 0.5f);
                JobHandle supportHandle = new SupportJob
                {
                    points = baking.points,
                    pointCount = baking.pointCount,
                    center = center,
                    data = baking.support
                }.Schedule(SupportResolution * SupportResolution, 16);

                // 평면/선 같은 퇴화 메시는 볼록으로 보지 않음 (레이마칭으로 그림).
                // 볼록 껍질에서 벗어난 정도가 정밀 볼륨 복셀 반 칸보다 작으면 거리장 오차보다 작으므로 볼록으로 봄
                // (예: 내장 구는 극점 근처 삼각형이 구 크기의 0.2%만큼 튀어나와 있음)
                JobHandle convexHandle = default;
                if (baking.indices.Length < 12)
                    baking.nonConvex[0] = 1;
                else
                {
                    convexHandle = new ConvexJob
                    {
                        vertices = baking.vertices,
                        indices = baking.indices,
                        points = baking.points,
                        pointCount = baking.pointCount,
                        tolerance = baking.fine.layout.voxel * 0.5f,
                        nonConvex = baking.nonConvex
                    }.Schedule(baking.indices.Length / 3, 16);
                }

                JobHandle centerGapHandle = new CenterGapJob
                {
                    vertices = baking.vertices,
                    indices = baking.indices,
                    center = center,
                    nonConvex = baking.nonConvex,
                    centerGap = baking.centerGap
                }.Schedule(convexHandle);

                JobHandle planeHandle = new PlaneJob
                {
                    vertices = baking.vertices,
                    indices = baking.indices,
                    nonConvex = baking.nonConvex,
                    tolerance = baking.fine.layout.voxel * 0.05f,
                    planes = baking.planes,
                    planeCount = baking.planeCount
                }.Schedule(convexHandle);

                baking.handle = JobHandle.CombineDependencies(
                    JobHandle.CombineDependencies(fineHandle, coarseHandle),
                    JobHandle.CombineDependencies(supportHandle, centerGapHandle, planeHandle));
                JobHandle.ScheduleBatchedJobs();
                return baking;
            }

            static JobHandle ScheduleVolume(Volume volume, NativeArray<float3> vertices, NativeArray<int> indices, bool storeClosest)
            {
                JobHandle handle = new SeedJob
                {
                    vertices = vertices,
                    indices = indices,
                    layout = volume.layout,
                    best = volume.best,
                    closest = volume.closest,
                    facing = volume.facing,
                    seeded = volume.seeded
                }.Schedule(volume.layout.dims.z, 1);

                handle = new SweepJob
                {
                    layout = volume.layout,
                    best = volume.best,
                    closest = volume.closest,
                    seeded = volume.seeded
                }.Schedule(handle);

                return new EncodeJob
                {
                    layout = volume.layout,
                    storeClosest = storeClosest,
                    best = volume.best,
                    closest = volume.closest,
                    facing = volume.facing,
                    seeded = volume.seeded,
                    data = volume.data
                }.Schedule(volume.layout.count, 256, handle);
            }

            /// <summary>
            /// 정점과 삼각형 인덱스를 복사함 (메시는 메인 스레드에서만 읽을 수 있음).
            /// 사각형 서브메시는 삼각형 두 개로 나눔
            /// </summary>
            static void ReadMesh(Mesh mesh, out NativeArray<float3> vertices, out NativeArray<int> indices)
            {
                using Mesh.MeshDataArray meshDataArray = Mesh.AcquireReadOnlyMeshData(mesh);
                Mesh.MeshData meshData = meshDataArray[0];

                vertices = new NativeArray<float3>(meshData.vertexCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                meshData.GetVertices(vertices.Reinterpret<Vector3>());

                int indexCount = 0;
                for (int i = 0; i < meshData.subMeshCount; i++)
                {
                    var subMesh = meshData.GetSubMesh(i);
                    if (subMesh.topology == MeshTopology.Triangles)
                        indexCount += subMesh.indexCount;
                    else if (subMesh.topology == MeshTopology.Quads)
                        indexCount += (subMesh.indexCount / 4) * 6;
                }

                indices = new NativeArray<int>(indexCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                int offset = 0;
                for (int i = 0; i < meshData.subMeshCount; i++)
                {
                    var subMesh = meshData.GetSubMesh(i);
                    if (subMesh.topology == MeshTopology.Triangles)
                    {
                        meshData.GetIndices(indices.GetSubArray(offset, subMesh.indexCount), i);
                        offset += subMesh.indexCount;
                    }
                    else if (subMesh.topology == MeshTopology.Quads)
                    {
                        int quadCount = subMesh.indexCount / 4;
                        meshData.GetIndices(indices.GetSubArray(offset, quadCount * 6), i);

                        // 사각형 인덱스를 앞에 읽어 두고 뒤에서부터 삼각형으로 펼침 (쓰는 위치가 항상 읽는 위치 이상이라 안전)
                        for (int q = quadCount - 1; q >= 0; q--)
                        {
                            int a = indices[offset + (q * 4)], b = indices[offset + (q * 4) + 1], c = indices[offset + (q * 4) + 2], d = indices[offset + (q * 4) + 3];
                            int k = offset + (q * 6);
                            indices[k] = a; indices[k + 1] = b; indices[k + 2] = c;
                            indices[k + 3] = a; indices[k + 4] = c; indices[k + 5] = d;
                        }
                        offset += quadCount * 6;
                    }
                }
            }

            public void Dispose()
            {
                handle.Complete();
                fine.Dispose();
                coarse.Dispose();
                support.Dispose();
                nonConvex.Dispose();
                centerGap.Dispose();
                planes.Dispose();
                planeCount.Dispose();
                vertices.Dispose();
                indices.Dispose();
                points.Dispose();
                pointCount.Dispose();
            }
        }

        /// <summary>삼각형이 쓰는 바운드를 구하고, 삼각형이 쓰는 정점만 모음</summary>
        [BurstCompile(CompileSynchronously = true)]
        struct PrepareJob : IJob
        {
            [ReadOnly] public NativeArray<float3> vertices;
            [ReadOnly] public NativeArray<int> indices;
            [WriteOnly] public NativeArray<float3> points;
            [WriteOnly] public NativeArray<int> pointCount;
            [WriteOnly] public NativeArray<float3> bounds;

            public void Execute()
            {
                NativeArray<bool> used = new NativeArray<bool>(vertices.Length, Allocator.Temp);
                float3 boundsMin = float.PositiveInfinity, boundsMax = float.NegativeInfinity;
                for (int i = 0; i < indices.Length; i++)
                {
                    int index = indices[i];
                    boundsMin = math.min(boundsMin, vertices[index]);
                    boundsMax = math.max(boundsMax, vertices[index]);
                    used[index] = true;
                }

                int count = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (used[i])
                        points[count++] = vertices[i];
                }

                used.Dispose();
                pointCount[0] = count;
                bounds[0] = boundsMin;
                bounds[1] = boundsMax;
            }
        }

        /// <summary>
        /// 삼각형 주변 복셀에 정확한 최근접점을 기록함 (표면 근처는 면 노멀로 안팎 부호 결정).
        /// z 슬라이스 하나를 한 작업으로 처리해서 작업끼리 같은 복셀에 쓰지 않음
        /// </summary>
        [BurstCompile(CompileSynchronously = true)]
        struct SeedJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> vertices;
            [ReadOnly] public NativeArray<int> indices;
            public Layout layout;
            [NativeDisableParallelForRestriction] public NativeArray<float> best;
            [NativeDisableParallelForRestriction] public NativeArray<float3> closest;
            [NativeDisableParallelForRestriction] public NativeArray<float> facing;
            [NativeDisableParallelForRestriction] public NativeArray<byte> seeded;

            public void Execute(int z)
            {
                int nx = layout.dims.x, ny = layout.dims.y;
                float voxel = layout.voxel;
                float3 origin = layout.min;
                float band = voxel * 1.75f;
                float tolerance = 1e-6f * voxel * voxel;

                for (int i = z * nx * ny; i < (z + 1) * nx * ny; i++)
                    best[i] = float.PositiveInfinity;

                for (int t = 0; t + 2 < indices.Length; t += 3)
                {
                    float3 a = vertices[indices[t]], b = vertices[indices[t + 1]], c = vertices[indices[t + 2]];
                    float3 tmin = math.min(a, math.min(b, c)) - band;
                    float3 tmax = math.max(a, math.max(b, c)) + band;
                    int z0 = math.max(0, (int)math.floor(((tmin.z - origin.z) / voxel) - 0.5f));
                    int z1 = math.min(layout.dims.z - 1, (int)math.ceil(((tmax.z - origin.z) / voxel) - 0.5f));
                    if (z < z0 || z > z1)
                        continue;

                    float3 normal = math.cross(b - a, c - a);
                    float normalLength = math.length(normal);
                    bool hasNormal = normalLength > 1e-12f;
                    if (hasNormal)
                        normal /= normalLength;

                    int x0 = math.max(0, (int)math.floor(((tmin.x - origin.x) / voxel) - 0.5f));
                    int y0 = math.max(0, (int)math.floor(((tmin.y - origin.y) / voxel) - 0.5f));
                    int x1 = math.min(nx - 1, (int)math.ceil(((tmax.x - origin.x) / voxel) - 0.5f));
                    int y1 = math.min(ny - 1, (int)math.ceil(((tmax.y - origin.y) / voxel) - 0.5f));

                    for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float3 p = layout.Center(x, y, z);
                        // 평면에서 멀면 삼각형에서도 멂 (큰 삼각형의 바운드 안 빈 공간 건너뛰기)
                        if (hasNormal && math.abs(math.dot(p - a, normal)) > band)
                            continue;

                        float3 cp = ClosestPointOnTriangle(p, a, b, c);
                        float3 offset = p - cp;
                        float d2 = math.lengthsq(offset);
                        int i = (((z * ny) + y) * nx) + x;

                        // 거리가 같으면 (모서리/꼭짓점 공유) 점을 가장 정면으로 보는 면의 노멀로 부호를 정함
                        float dist = math.sqrt(d2);
                        float f = hasNormal && dist > 1e-9f ? math.dot(offset, normal) / dist : 0f;
                        if (d2 < best[i] - tolerance || (d2 <= best[i] + tolerance && math.abs(f) > math.abs(facing[i])))
                        {
                            best[i] = math.min(d2, best[i]);
                            closest[i] = cp;
                            facing[i] = f;
                            seeded[i] = 1;
                        }
                    }
                }
            }
        }

        /// <summary>최근접점을 이웃 복셀로 전파해 나머지 복셀의 거리를 근사함 (정방향/역방향 스윕 두 번)</summary>
        [BurstCompile(CompileSynchronously = true)]
        struct SweepJob : IJob
        {
            public Layout layout;
            public NativeArray<float> best;
            public NativeArray<float3> closest;
            [ReadOnly] public NativeArray<byte> seeded;

            public void Execute()
            {
                int nx = layout.dims.x, ny = layout.dims.y, nz = layout.dims.z;
                for (int iteration = 0; iteration < 2; iteration++)
                {
                    for (int z = 0; z < nz; z++)
                    for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                        Propagate(x, y, z, -1);

                    for (int z = nz - 1; z >= 0; z--)
                    for (int y = ny - 1; y >= 0; y--)
                    for (int x = nx - 1; x >= 0; x--)
                        Propagate(x, y, z, 1);
                }
            }

            void Propagate(int x, int y, int z, int direction)
            {
                int nx = layout.dims.x, ny = layout.dims.y, nz = layout.dims.z;
                int i = (((z * ny) + y) * nx) + x;
                if (seeded[i] != 0)
                    return;

                float3 p = layout.Center(x, y, z);
                // 스윕 방향 기준으로 이미 지나온 이웃 13개만 확인
                for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int order = (dz * 9) + (dy * 3) + dx;
                    if (order == 0 || math.sign(order) != direction)
                        continue;

                    int sx = x + dx, sy = y + dy, sz = z + dz;
                    if (sx < 0 || sy < 0 || sz < 0 || sx >= nx || sy >= ny || sz >= nz)
                        continue;

                    int j = (((sz * ny) + sy) * nx) + sx;
                    if (float.IsPositiveInfinity(best[j]))
                        continue;

                    float d2 = math.lengthsq(p - closest[j]);
                    if (d2 < best[i])
                    {
                        best[i] = d2;
                        closest[i] = closest[j];
                    }
                }
            }
        }

        /// <summary>거리를 텍스처용 half 데이터로 변환함</summary>
        [BurstCompile(CompileSynchronously = true)]
        struct EncodeJob : IJobParallelFor
        {
            public Layout layout;
            public bool storeClosest;
            [ReadOnly] public NativeArray<float> best;
            [ReadOnly] public NativeArray<float3> closest;
            [ReadOnly] public NativeArray<float> facing;
            [ReadOnly] public NativeArray<byte> seeded;
            [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<ushort> data;

            public void Execute(int i)
            {
                bool empty = float.IsPositiveInfinity(best[i]);
                float d = empty ? 60000f : math.sqrt(best[i]);
                if (storeClosest)
                {
                    // 넓은 볼륨은 정밀 볼륨 바깥에서만 쓰므로 부호 없이 최근접점 벡터 + 거리
                    int nx = layout.dims.x, ny = layout.dims.y;
                    float3 offset = empty ? float3.zero : closest[i] - layout.Center(i % nx, (i / nx) % ny, i / (nx * ny));
                    data[i * 4] = Half(offset.x);
                    data[(i * 4) + 1] = Half(offset.y);
                    data[(i * 4) + 2] = Half(offset.z);
                    data[(i * 4) + 3] = Half(d);
                }
                else
                {
                    // 표면 바로 근처만 부호를 붙여서 표면에서 거리가 0을 지나도록 함 (보간 시 표면 위치가 정확해짐)
                    if (seeded[i] != 0 && d < layout.voxel * 1.5f && facing[i] < 0)
                        d = -d;
                    data[i] = Half(d);
                }
            }
        }

        /// <summary>
        /// 팔면체 매핑된 방향마다 가장 먼 정점을 찾음 (셰이더의 OctDecode와 같은 매핑).
        /// 셰이더가 정점 좌표로 정확한 다각형 거리를 구하므로 float로 저장
        /// </summary>
        [BurstCompile(CompileSynchronously = true)]
        struct SupportJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> points;
            [ReadOnly] public NativeArray<int> pointCount;
            public float3 center;
            [WriteOnly] public NativeArray<float4> data;

            public void Execute(int index)
            {
                // ReSharper disable once PossibleLossOfFraction
                float2 uv = (new float2(index % SupportResolution, index / SupportResolution) + 0.5f) / SupportResolution;
                float3 u = OctDecode(uv);

                int count = pointCount[0];
                float best = count == 0 ? 0f : float.NegativeInfinity;
                float3 bestPoint = float3.zero;
                for (int i = 0; i < count; i++)
                {
                    float3 point = points[i] - center;
                    float h = math.dot(point, u);
                    if (h > best)
                    {
                        best = h;
                        bestPoint = point;
                    }
                }

                data[index] = new float4(bestPoint, best);
            }
        }

        /// <summary>모든 정점이 모든 삼각형 평면의 안쪽(또는 위)에 있으면 볼록. 삼각형 하나를 한 작업으로 처리함</summary>
        [BurstCompile(CompileSynchronously = true)]
        struct ConvexJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> vertices;
            [ReadOnly] public NativeArray<int> indices;
            [ReadOnly] public NativeArray<float3> points;
            [ReadOnly] public NativeArray<int> pointCount;
            public float tolerance;
            // 여러 작업이 같은 값(1)만 쓰므로 경쟁해도 결과가 같음. 이미 볼록이 아니라고 밝혀졌으면 나머지는 건너뜀
            [NativeDisableParallelForRestriction] public NativeArray<int> nonConvex;

            public void Execute(int triangle)
            {
                if (nonConvex[0] != 0)
                    return;

                int t = triangle * 3;
                float3 a = vertices[indices[t]], b = vertices[indices[t + 1]], c = vertices[indices[t + 2]];
                float3 normal = math.cross(b - a, c - a);
                float length = math.length(normal);
                if (length < 1e-12f)
                    return;
                normal /= length;

                int count = pointCount[0];
                for (int i = 0; i < count; i++)
                {
                    if (math.dot(points[i] - a, normal) > tolerance)
                    {
                        nonConvex[0] = 1;
                        return;
                    }
                }
            }
        }

        /// <summary>볼록하지 않은 메시만 정밀 볼륨 중심에서 메시까지 거리를 구함 (볼록이면 중심이 안에 있으므로 0)</summary>
        [BurstCompile(CompileSynchronously = true)]
        struct CenterGapJob : IJob
        {
            [ReadOnly] public NativeArray<float3> vertices;
            [ReadOnly] public NativeArray<int> indices;
            public float3 center;
            [ReadOnly] public NativeArray<int> nonConvex;
            [WriteOnly] public NativeArray<float> centerGap;

            public void Execute()
            {
                if (nonConvex[0] == 0)
                {
                    centerGap[0] = 0f;
                    return;
                }

                float best = float.PositiveInfinity;
                for (int t = 0; t + 2 < indices.Length; t += 3)
                {
                    float3 cp = ClosestPointOnTriangle(center, vertices[indices[t]], vertices[indices[t + 1]], vertices[indices[t + 2]]);
                    best = math.min(best, math.lengthsq(center - cp));
                }
                centerGap[0] = float.IsPositiveInfinity(best) ? 0f : math.sqrt(best);
            }
        }

        /// <summary>볼록 메시의 서로 다른 면 평면을 모음 (같은 평면 위의 삼각형은 하나로 합침). 볼록하지 않거나 너무 많으면 0개</summary>
        [BurstCompile(CompileSynchronously = true)]
        struct PlaneJob : IJob
        {
            [ReadOnly] public NativeArray<float3> vertices;
            [ReadOnly] public NativeArray<int> indices;
            [ReadOnly] public NativeArray<int> nonConvex;
            public float tolerance;
            public NativeArray<float4> planes;
            [WriteOnly] public NativeArray<int> planeCount;

            public void Execute()
            {
                int count = 0;
                if (nonConvex[0] == 0)
                {
                    for (int t = 0; t + 2 < indices.Length; t += 3)
                    {
                        float3 a = vertices[indices[t]], b = vertices[indices[t + 1]], c = vertices[indices[t + 2]];
                        float3 normal = math.cross(b - a, c - a);
                        float length = math.length(normal);
                        if (length < 1e-12f)
                            continue;
                        normal /= length;
                        float offset = math.dot(normal, a);

                        bool duplicate = false;
                        for (int i = 0; i < count; i++)
                        {
                            float4 plane = planes[i];
                            if (math.dot(plane.xyz, normal) > 1f - 1e-5f && math.abs(plane.w - offset) < tolerance)
                            {
                                duplicate = true;
                                break;
                            }
                        }

                        if (duplicate)
                            continue;
                        if (count == MaxPlaneCount)
                        {
                            count = 0;
                            break;
                        }
                        planes[count++] = new float4(normal, offset);
                    }
                }
                planeCount[0] = count;
            }
        }

        static ushort Half(float value) => (ushort)math.f32tof16(value);

        static float3 OctDecode(float2 uv)
        {
            float2 f = (uv * 2f) - 1f;
            float3 n = new float3(f.x, f.y, 1f - math.abs(f.x) - math.abs(f.y));
            float t = math.saturate(-n.z);
            n.x += n.x >= 0 ? -t : t;
            n.y += n.y >= 0 ? -t : t;
            return math.normalize(n);
        }

        static float3 ClosestPointOnTriangle(float3 p, float3 a, float3 b, float3 c)
        {
            float3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = math.dot(ab, ap), d2 = math.dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;

            float3 bp = p - b;
            float d3 = math.dot(ab, bp), d4 = math.dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;

            float vc = (d1 * d4) - (d3 * d2);
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + (ab * (d1 / (d1 - d3)));

            float3 cp = p - c;
            float d5 = math.dot(ab, cp), d6 = math.dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;

            float vb = (d5 * d2) - (d1 * d6);
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + (ac * (d2 / (d2 - d6)));

            float va = (d3 * d6) - (d5 * d4);
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
                return b + ((c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6))));

            float denominator = 1f / (va + vb + vc);
            return a + (ab * (vb * denominator)) + (ac * (vc * denominator));
        }
    }
}
