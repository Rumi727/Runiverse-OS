#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using RuniOS.Effects;
using Unity.Profiling;
using UnityEngine;
using OutlineProfile = RuniOS.Effects.MergeOutlineEffect.OutlineProfile;

/// <summary>
/// MergeOutline 성능 측정용 테스트 컴포넌트. <see cref="MergeOutlineEffect"/>가 붙은 카메라에 붙이고 플레이 모드에서 실행.
/// 대상 개수 × 화면 덮는 비율마다 큐브를 만들고, 효과를 끈 기준값과 모양 × 두께 × 다운샘플 조합을 차례로 측정해
/// 콘솔과 CSV(persistentDataPath)로 남김.
/// </summary>
/// <remarks>
/// 측정하는 동안 장면의 다른 <see cref="MergeOutline"/>을 끄고 카메라의 프로필을 벤치마크 프로필 하나로 바꾸며, 끝나면 되돌림.
/// GPU 기록기는 모든 카메라의 패스를 합산하므로 에디터에서는 Scene 뷰를 닫고 재거나 Development Build 플레이어에서 잴 것.
/// </remarks>
[RequireComponent(typeof(MergeOutlineEffect))]
public sealed class MergeOutlineBenchmark : MonoBehaviour
{
    static readonly string[] passMarkers =
    {
        "MergeOutline Mask",
        "MergeOutline JFA Init",
        "MergeOutline JFA Flood",
        "MergeOutline Blur Prepare",
        "MergeOutline Blur Horizontal",
        "MergeOutline Blur Vertical",
        "MergeOutline Composite"
    };

    [SerializeField] bool runOnStart = true;

    [Header("Cases")]
    [SerializeField] OutlineShape[] shapes = { OutlineShape.CircleJFA, OutlineShape.SoftBlur };
    [SerializeField] float[] widths = { 1.5f, 5f, 20f };
    [SerializeField] int[] downsamples = { 1, 2, 4 };
    [SerializeField] int[] targetCounts = { 1, 10, 100 };
    [SerializeField, Tooltip("대상 격자가 화면을 덮는 비율")] float[] coverages = { 0.2f, 1f };

    [Header("Profile")]
    [SerializeField] OutlineVisibility visibility = OutlineVisibility.Normal;
    [SerializeField, Range(1, 4)] int iterations = 1;
    [SerializeField] float distance = 10f;
    [SerializeField, Tooltip("플레이어에서는 CreatePrimitive 기본 머티리얼이 빌드에 포함되지 않으므로 직접 지정")] Material? cubeMaterial;

    [Header("Frames")]
    [SerializeField] int warmupFrames = 30;
    [SerializeField] int measureFrames = 120;

    MergeOutlineEffect? effect;
    Camera? targetCamera;
    bool running;

    readonly List<OutlineProfile> savedProfiles = new List<OutlineProfile>();
    readonly List<MergeOutline> disabledOutlines = new List<MergeOutline>();
    readonly List<GameObject> cubes = new List<GameObject>();
    int savedVSync;
    int savedFrameRate;

    readonly ProfilerRecorder[] gpuRecorders = new ProfilerRecorder[passMarkers.Length];
    readonly ProfilerRecorder[] cpuRecorders = new ProfilerRecorder[passMarkers.Length];
    readonly FrameTiming[] frameTimings = new FrameTiming[1];

    void Start()
    {
        if (runOnStart)
            Run();
    }

    void OnDisable() => Restore();

    [ContextMenu("Run Benchmark")]
    public void Run()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("MergeOutlineBenchmark: 플레이 모드에서만 실행할 수 있습니다.");
            return;
        }
        if (running)
            return;

        StartCoroutine(RunRoutine());
    }

    IEnumerator RunRoutine()
    {
        running = true;
        effect = GetComponent<MergeOutlineEffect>();
        targetCamera = GetComponent<Camera>();

        if (!SystemInfo.supportsGpuRecorder)
            Debug.LogWarning("MergeOutlineBenchmark: 이 그래픽스 API는 GPU 기록기를 지원하지 않아 패스 GPU 시간이 0으로 나옵니다. 프레임 GPU 시간이나 RenderDoc을 참고하세요.");
        if (!FrameTimingManager.IsFeatureEnabled())
            Debug.LogWarning("MergeOutlineBenchmark: Frame Timing Stats가 꺼져 있어 프레임 시간이 0으로 나올 수 있습니다. (Player Settings → Frame Timing Stats)");

        Prepare();

        var csv = new StringBuilder("targets,coverage,shape,width,downsample,passGpuMs,passCpuMs,frameGpuMs,frameCpuMs\n");
        try
        {
            foreach (int count in targetCounts)
            {
                foreach (float coverage in coverages)
                {
                    SpawnCubes(count, coverage);

                    effect.enabled = false;
                    yield return Measure(csv, count, coverage, "Baseline", 0, 0);
                    effect.enabled = true;

                    foreach (OutlineShape shape in shapes)
                    {
                        foreach (float width in widths)
                        {
                            foreach (int downsample in downsamples)
                            {
                                effect.profiles[0] = new OutlineProfile
                                {
                                    name = "Benchmark",
                                    color = Color.yellow,
                                    width = width,
                                    shape = shape,
                                    iterations = iterations,
                                    visibility = visibility,
                                    downsample = downsample
                                };
                                yield return Measure(csv, count, coverage, shape.ToString(), width, downsample);
                            }
                        }
                    }

                    DestroyCubes();
                }
            }

            string path = Path.Combine(Application.persistentDataPath, $"MergeOutlineBenchmark_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            File.WriteAllText(path, csv.ToString());
            Debug.Log($"MergeOutlineBenchmark: 완료. 결과를 저장했습니다: {path}");
        }
        finally
        {
            Restore();
        }
    }

    void Prepare()
    {
        if (effect == null)
            return;

        savedProfiles.Clear();
        savedProfiles.AddRange(effect.profiles);
        effect.profiles.Clear();
        effect.profiles.Add(new OutlineProfile());

        foreach (var outline in FindObjectsByType<MergeOutline>())
        {
            if (!outline.enabled)
                continue;

            outline.enabled = false;
            disabledOutlines.Add(outline);
        }

        savedVSync = QualitySettings.vSyncCount;
        savedFrameRate = Application.targetFrameRate;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;

        for (int i = 0; i < passMarkers.Length; i++)
        {
            gpuRecorders[i] = ProfilerRecorder.StartNew(ProfilerCategory.Render, passMarkers[i], 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.GpuRecorder);
            cpuRecorders[i] = ProfilerRecorder.StartNew(ProfilerCategory.Render, passMarkers[i]);
        }
    }

    void Restore()
    {
        if (!running)
            return;
        running = false;

        DestroyCubes();

        if (effect != null)
        {
            effect.enabled = true;
            effect.profiles.Clear();
            effect.profiles.AddRange(savedProfiles);
        }
        savedProfiles.Clear();

        foreach (var outline in disabledOutlines)
        {
            if (outline != null)
                outline.enabled = true;
        }
        disabledOutlines.Clear();

        QualitySettings.vSyncCount = savedVSync;
        Application.targetFrameRate = savedFrameRate;

        for (int i = 0; i < passMarkers.Length; i++)
        {
            gpuRecorders[i].Dispose();
            cpuRecorders[i].Dispose();
        }
    }

    IEnumerator Measure(StringBuilder csv, int count, float coverage, string shape, float width, int downsample)
    {
        for (int i = 0; i < warmupFrames; i++)
            yield return null;

        double passGpu = 0, passCpu = 0, frameGpu = 0, frameCpu = 0;
        for (int i = 0; i < measureFrames; i++)
        {
            yield return null;

            // 기록기는 직전에 끝난 프레임 값을 줌 (GPU는 몇 프레임 늦지만 같은 조건을 계속 그리므로 평균에는 영향 없음)
            for (int j = 0; j < passMarkers.Length; j++)
            {
                passGpu += gpuRecorders[j].LastValue;
                passCpu += cpuRecorders[j].LastValue;
            }

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, frameTimings) > 0)
            {
                frameGpu += frameTimings[0].gpuFrameTime;
                frameCpu += frameTimings[0].cpuFrameTime;
            }
        }

        const double nsToMs = 1e-6;
        double n = measureFrames;
        string line = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5:F4},{6:F4},{7:F4},{8:F4}",
            count, coverage, shape, width, downsample, (passGpu * nsToMs) / n, (passCpu * nsToMs) / n, frameGpu / n, frameCpu / n);

        csv.AppendLine(line);
        Debug.Log($"MergeOutlineBenchmark: {line}");
    }

    void SpawnCubes(int count, float coverage)
    {
        DestroyCubes();
        if (targetCamera == null)
            return;

        Transform cameraTransform = targetCamera.transform;
        float height = targetCamera.orthographic ? targetCamera.orthographicSize * 2f : 2f * distance * Mathf.Tan(targetCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float width = height * targetCamera.aspect;

        int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
        int rows = Mathf.CeilToInt(count / (float)columns);
        float cellWidth = (width * coverage) / columns;
        float cellHeight = (height * coverage) / rows;
        // 칸의 절반 크기로 두어 외곽선이 그려질 틈을 남김
        float size = Mathf.Min(cellWidth, cellHeight) * 0.5f;

        Vector3 center = cameraTransform.position + (cameraTransform.forward * distance);
        for (int i = 0; i < count; i++)
        {
            int column = i % columns;
            int row = i / columns;
            float x = ((column + 0.5f) * cellWidth) - (width * coverage * 0.5f);
            float y = ((row + 0.5f) * cellHeight) - (height * coverage * 0.5f);

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "MergeOutline Benchmark Cube";
            cube.transform.SetPositionAndRotation(center + (cameraTransform.right * x) + (cameraTransform.up * y), cameraTransform.rotation);
            cube.transform.localScale = Vector3.one * size;
            if (cubeMaterial != null)
                cube.GetComponent<MeshRenderer>().sharedMaterial = cubeMaterial;
            cube.AddComponent<MergeOutline>();
            cubes.Add(cube);
        }
    }

    void DestroyCubes()
    {
        foreach (var cube in cubes)
        {
            if (cube != null)
                Destroy(cube);
        }
        cubes.Clear();
    }
}
