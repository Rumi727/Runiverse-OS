#nullable enable
#if UNITY_EDITOR
using RuniOS.Rhythm;
using RuniOS.Sounds;
using RuniOS.Utility;
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// 씬의 소스를 따라가는 RhythmClock을 메트로놈과 1박자마다 내려오는 노트로 확인하는 테스트 창입니다.
/// </summary>
public sealed partial class RhythmClockTestWindow : EditorWindow
{
    [MenuItem("RuniOS/Rhythm Clock Test")]
    static void Open() => GetWindow<RhythmClockTestWindow>("Rhythm Clock Test");

    /// <summary>
    /// 인스펙터에서 편집하기 위한 BPMChange입니다.
    /// </summary>
    [Serializable]
    struct Change
    {
        public double beat;
        public double bpm;
        [Tooltip("한 마디의 박자 수입니다. 0이면 앞의 값을 그대로 씁니다.")] public double beatsPerMeasure;
    }

    const int tickFrequency = 48000;
    const double tickLength = 0.04;

    public static readonly Color beatColor = new Color(0.2f, 0.65f, 1);
    public static readonly Color measureColor = new Color(1, 0.55f, 0.2f);

    [SerializeField] RuniAudioSource? source;
    [SerializeField] double offset;
    [SerializeField] double initialBPM = 120;
    [SerializeField] double initialBeatsPerMeasure = 4;
    [SerializeField] List<Change> changes = new List<Change>();
    [SerializeField] bool metronome = true;
    [SerializeField, Range(0, 1)] float metronomeVolume = 0.5f;
    [SerializeField, Range(0, 1)] float hitSoundVolume = 0.7f;
    [SerializeField] double startTime = -2;
    [SerializeField, Tooltip("스피커에서 소리가 실제로 들리기까지 더 걸리는 시간(ms)입니다. 노트와 판정이 이만큼 늦춰집니다.")] double outputLatency;
    [SerializeField, Tooltip("노트가 내려오는 속도(초당 픽셀)입니다.")] float scrollSpeed = 500;

    RhythmClock? clock;

    RhythmTestLane? lane;
    HelpBox? errorBox;
    Label? status;
    Label? judgement;

    void CreateGUI()
    {
        SerializedObject serializedObject = new SerializedObject(this);

        VisualElement root = rootVisualElement;
        root.style.flexDirection = FlexDirection.Row;

        lane = new RhythmTestLane { style = { width = 220, flexShrink = 0 } };
        root.Add(lane);

        VisualElement panel = new VisualElement { style = { flexGrow = 1, flexBasis = 0, paddingLeft = 6, paddingRight = 6, paddingTop = 6, paddingBottom = 6 } };
        root.Add(panel);

        VisualElement buttons = new VisualElement { style = { flexDirection = FlexDirection.Row, flexShrink = 0, marginBottom = 6 } };
        buttons.Add(new Button(() => Control(x => x.Play(startTime))) { text = "재생" });
        buttons.Add(new Button(() => Control(x => x.isPaused = !x.isPaused)) { text = "일시 정지" });
        buttons.Add(new Button(() => Control(x => x.Stop())) { text = "정지" });
        buttons.Add(new Button(ResetJudgement) { text = "기록 지우기" });
        panel.Add(buttons);

        judgement = new Label { style = { fontSize = 28, unityFontStyleAndWeight = FontStyle.Bold, whiteSpace = WhiteSpace.Pre, flexShrink = 0 } };
        panel.Add(judgement);

        status = new Label { style = { whiteSpace = WhiteSpace.Pre, flexShrink = 0, marginBottom = 6 } };
        panel.Add(status);

        errorBox = new HelpBox(string.Empty, HelpBoxMessageType.Error) { style = { display = DisplayStyle.None, flexShrink = 0 } };
        panel.Add(errorBox);

        ScrollView settings = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1 } };
        foreach (string name in new[] { nameof(source), nameof(offset), nameof(initialBPM), nameof(initialBeatsPerMeasure), nameof(changes), nameof(metronome), nameof(metronomeVolume), nameof(hitSoundVolume), nameof(startTime), nameof(outputLatency), nameof(scrollSpeed) })
            settings.Add(new PropertyField(serializedObject.FindProperty(name)));
        panel.Add(settings);

        root.Bind(serializedObject);
        root.TrackSerializedObjectValue(serializedObject, _ => UpdateClock());
        UpdateClock();
        ResetJudgement();
    }

    void Control(Action<RuniAudioSource> action)
    {
        if (source != null)
            action.Invoke(source);

        // Keys are only taken while the lane has the focus.
        lane?.Focus();
    }

    void OnEnable() => input = new X11RawInput(OnKeyDown, OnButtonDown);

    void OnDisable()
    {
        // Stopped first, because the input thread plays the clips.
        input?.Dispose();
        input = null;

        CancelTicks();

        beatClip?.Dispose();
        measureClip?.Dispose();
        hitClip?.Dispose();
        beatClip = null;
        measureClip = null;
        hitClip = null;
    }

    void UpdateClock()
    {
        CancelTicks();
        Volatile.Write(ref lastHitBeat, double.NegativeInfinity);

        if (source == null)
        {
            clock = null;
            SetError(string.Empty);

            return;
        }

        BPMChange[] bpmChanges = new BPMChange[changes.Count];
        double beatsPerMeasure = initialBeatsPerMeasure;
        for (int i = 0; i < bpmChanges.Length; i++)
        {
            if (changes[i].beatsPerMeasure > 0)
                beatsPerMeasure = changes[i].beatsPerMeasure;

            bpmChanges[i] = new BPMChange(changes[i].beat, changes[i].bpm, beatsPerMeasure);
        }

        string error = string.Empty;
        try
        {
            BPMMap map = new BPMMap(initialBPM, initialBeatsPerMeasure, (IEnumerable<BPMChange>)bpmChanges);

            // The same clock is kept while playing, so that replacing its properties is tested too.
            clock ??= new RhythmClock(source, map);
            clock.source = source;
            clock.bpmMap = map;
            clock.offset = offset;
        }
        catch (ArgumentOutOfRangeException e)
        {
            // The previous map stays in use until the order is fixed.
            error = e.Message;
        }

        SetError(error);
    }

    void SetError(string error)
    {
        if (errorBox == null)
            return;

        errorBox.text = error;
        errorBox.style.display = error.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void Update()
    {
        // The window may be updated before its UI is created.
        if (status == null || lane == null)
            return;

        UpdateClips();
        UpdateJudgement(lane);

        if (clock == null || clock.source == null)
        {
            CancelTicks();
            status.text = "Source를 지정하세요.";

            return;
        }

        UpdateMetronome(clock);
        UpdateDisplay(clock, status);
    }

    void UpdateDisplay(RhythmClock clock, Label status)
    {
        double outputBeat = clock.outputBeat;
        BPMSegment segment = clock.bpmMap.GetSegmentAtBeat(outputBeat);

        status.text =
            $"beat\t\t{clock.beat:0.000}\n" +
            $"time\t\t{clock.time:0.000}\n" +
            $"output beat\t{outputBeat:0.000}\n" +
            $"output time\t{clock.outputTime:0.000}\n" +
            $"BPM\t\t{segment.bpm}\n" +
            $"measure\t\t{clock.bpmMap.GetBeatInMeasure(outputBeat):0.000} / {segment.beatsPerMeasure}";
    }

    void UpdateClips()
    {
        // Resetting the sound system disposes its clips.
        SoundSystem system = SoundSystem.main;
        if (beatClip == null || beatClip.isDisposed)
            beatClip = CreateTickClip(system, 1000);
        if (measureClip == null || measureClip.isDisposed)
            measureClip = CreateTickClip(system, 1600);
        if (hitClip == null || hitClip.isDisposed)
            hitClip = CreateTickClip(system, 2500);
    }

    /// <param name="startClock">소리를 시작할 DSP clock이며, 0이면 바로 시작합니다.</param>
    static SoundChannel PlayClip(WaveAudioClip clip, float volume, ulong startClock = 0)
    {
        SoundChannel channel = clip.system.PlaySound(clip, true);
        channel.spatialBlend = 0;
        channel.volume = volume;
        channel.SetDelay(startClock);
        channel.UnPause();

        return channel;
    }

    static WaveAudioClip CreateTickClip(SoundSystem system, double pitch)
    {
        byte[] pcm = new byte[(int)(tickFrequency * tickLength) * 2];
        for (int i = 0; i < pcm.Length / 2; i++)
        {
            double time = i / (double)tickFrequency;
            short sample = (short)((time * pitch * Math.PI * 2).Sin() * (-time * 120).Exp() * short.MaxValue * 0.8);

            pcm[i * 2] = (byte)sample;
            pcm[(i * 2) + 1] = (byte)(sample >> 8);
        }

        return system.CreatePCM(pcm, 1, tickFrequency, PCMFormat.PCM16);
    }
}
#endif
