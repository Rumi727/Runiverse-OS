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

// ReSharper disable All

/// <summary>
/// 씬의 소스를 따라가는 RhythmClock을 메트로놈과 1박자마다 내려오는 노트로 확인하는 테스트 창입니다.
/// </summary>
public sealed partial class RhythmClockTestWindow : EditorWindow
{
    [MenuItem("RuniOS/Tests/Rhythm Clock Test")]
    static void Open() => GetWindow<RhythmClockTestWindow>("Rhythm Clock Test");

    /// <summary>
    /// 인스펙터에서 편집하기 위한 BPMChange입니다.
    /// </summary>
    [Serializable]
    struct Change
    {
        public double beat;
        public double bpm;
        [Tooltip("한 마디의 박자 수입니다. 값이 있으면 마디를 새로 시작하고, 0이면 BPM만 바꾸고 마디를 이어갑니다.")] public double beatsPerMeasure;
    }

    /// <summary>
    /// 곡마다 다른 설정입니다.
    /// </summary>
    [Serializable]
    sealed class Song
    {
        public string name = string.Empty;
        public RuniAudioSource? source;
        public string sourceId = string.Empty;
        public double offset;
        public double initialBPM = 120;
        public double initialBeatsPerMeasure = 4;
        public List<Change> changes = new List<Change>();
    }

    const int tickFrequency = 48000;
    const double tickLength = 0.04;

    public static readonly Color beatColor = new Color(0.2f, 0.65f, 1);
    public static readonly Color measureColor = new Color(1, 0.55f, 0.2f);

    [SerializeField] List<Song> songs = new List<Song>();
    [SerializeField] int songIndex;

    [SerializeField] bool metronome = true;
    [SerializeField, Range(0, 1)] float metronomeVolume = 0.5f;
    [SerializeField, Range(0, 1)] float hitSoundVolume = 0.7f;
    [SerializeField] double startTime = -2;
    [SerializeField, Tooltip("스피커에서 소리가 실제로 들리기까지 더 걸리는 시간(ms)입니다. 노트와 판정이 이만큼 늦춰집니다.")] double outputLatency;
    [SerializeField, Tooltip("노트가 내려오는 속도(초당 픽셀)입니다.")] float scrollSpeed = 500;

    Song song => songs[songIndex];

    RhythmClock? clock;

    SerializedObject? serializedObject;
    DropdownField? songField;
    VisualElement? songSettings;
    int shownSongIndex;

    RhythmTestLane? lane;
    HelpBox? errorBox;
    Label? status;
    Label? inputStatus;
    Label? judgement;

    void CreateGUI()
    {
        serializedObject = new SerializedObject(this);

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

        inputStatus = new Label { style = { whiteSpace = WhiteSpace.Pre, flexShrink = 0, marginBottom = 6 } };
        panel.Add(inputStatus);

        errorBox = new HelpBox(string.Empty, HelpBoxMessageType.Error) { style = { display = DisplayStyle.None, flexShrink = 0 } };
        panel.Add(errorBox);

        ScrollView settings = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1 } };

        VisualElement songRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
        settings.Add(songRow);

        songField = new DropdownField("곡") { style = { flexGrow = 1, flexShrink = 1 } };
        songField.RegisterValueChangedCallback(_ => SelectSong(songField.index));
        songRow.Add(songField);
        songRow.Add(new Button(() => AddSong(new Song())) { text = "추가" });
        songRow.Add(new Button(() => AddSong(CloneSong(song))) { text = "복제" });
        songRow.Add(new Button(RemoveSong) { text = "삭제" });

        songSettings = new VisualElement { style = { marginBottom = 12 } };
        settings.Add(songSettings);

        foreach (string name in new[] { nameof(metronome), nameof(metronomeVolume), nameof(hitSoundVolume), nameof(startTime), nameof(outputLatency), nameof(scrollSpeed) })
            settings.Add(new PropertyField(serializedObject.FindProperty(name)));
        panel.Add(settings);

        root.Bind(serializedObject);
        root.TrackSerializedObjectValue(serializedObject, _ =>
        {
            UpdateSongs();
            UpdateClock();
        });

        shownSongIndex = -1;
        UpdateSongs();
        UpdateClock();
        ResetJudgement();
    }

    void AddSong(Song song)
    {
        Undo.RecordObject(this, "Add Song");
        songs.Add(song);
        SelectSong(songs.Count - 1);
    }

    static Song CloneSong(Song song) => new Song
    {
        name = song.name,
        source = song.source,
        sourceId = song.sourceId,
        offset = song.offset,
        initialBPM = song.initialBPM,
        initialBeatsPerMeasure = song.initialBeatsPerMeasure,
        changes = new List<Change>(song.changes)
    };

    void RemoveSong()
    {
        Undo.RecordObject(this, "Remove Song");

        RuniAudioSource? oldSource = song.source;
        songs.RemoveAt(songIndex);
        if (songs.Count == 0)
            songs.Add(new Song());

        songIndex = songIndex.Clamp(0, songs.Count - 1);
        OnSongChanged(oldSource);
    }

    void SelectSong(int index)
    {
        RuniAudioSource? oldSource = song.source;
        songIndex = index;
        OnSongChanged(oldSource);
    }

    void OnSongChanged(RuniAudioSource? oldSource)
    {
        // Songs that share a source keep playing, so that their settings can be compared.
        if (oldSource != null && oldSource != song.source)
            oldSource.Stop();

        serializedObject?.Update();
        shownSongIndex = -1;

        UpdateSongs();
        UpdateClock();
        ResetJudgement();
    }

    void UpdateSongs()
    {
        if (serializedObject == null || songField == null || songSettings == null)
            return;

        // Undo can remove the selected song.
        songIndex = songIndex.Clamp(0, songs.Count - 1);

        List<string> names = new List<string>(songs.Count);
        for (int i = 0; i < songs.Count; i++)
            names.Add($"{i + 1}. {(songs[i].name.Length > 0 ? songs[i].name : "이름 없음")}");

        songField.choices = names;
        songField.SetValueWithoutNotify(names[songIndex]);

        if (shownSongIndex == songIndex)
            return;

        shownSongIndex = songIndex;
        songSettings.Clear();

        SerializedProperty property = serializedObject.FindProperty(nameof(songs)).GetArrayElementAtIndex(songIndex);
        foreach (string name in new[] { nameof(Song.name), nameof(Song.source), nameof(Song.offset), nameof(Song.initialBPM), nameof(Song.initialBeatsPerMeasure), nameof(Song.changes) })
            songSettings.Add(new PropertyField(property.FindPropertyRelative(name)));

        songSettings.Bind(serializedObject);

        // The tracker is a child, so that it is removed together with the fields of the previous song.
        VisualElement sourceTracker = new VisualElement();
        songSettings.Add(sourceTracker);

        int index = songIndex;
        sourceTracker.TrackPropertyValue(property.FindPropertyRelative(nameof(Song.source)), _ => OnSourceChanged(index));
    }

    void Control(Action<RuniAudioSource> action)
    {
        if (song.source != null)
            action.Invoke(song.source);

        // Keys are only taken while the lane has the focus.
        lane?.Focus();
    }

    void OnEnable()
    {
        // A window that was not restored by the editor starts from the saved settings.
        if (songs.Count == 0)
            Load();
        if (songs.Count == 0)
            songs.Add(new Song());

        // The committed songs may be fewer than when the index was saved.
        songIndex = songIndex.Clamp(0, songs.Count - 1);

        UpdateSourceIds();
        RestoreSources();

        StartInput();
    }

    void OnDisable()
    {
        Save();

        // Stopped first, because the input thread plays the clips.
        StopInput();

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

        Song song = this.song;
        if (song.source == null)
        {
            clock = null;
            SetError(string.Empty);

            return;
        }

        BPMChange[] bpmChanges = new BPMChange[song.changes.Count];
        for (int i = 0; i < bpmChanges.Length; i++)
        {
            Change change = song.changes[i];
            bpmChanges[i] = new BPMChange(change.beat, change.bpm, change.beatsPerMeasure > 0 ? change.beatsPerMeasure : (double?)null);
        }

        string error = string.Empty;
        try
        {
            BPMMap map = new BPMMap(song.initialBPM, song.initialBeatsPerMeasure, (IEnumerable<BPMChange>)bpmChanges);

            // The same clock is kept while playing, so that replacing its properties is tested too.
            clock ??= new RhythmClock(song.source, map);
            clock.source = song.source;
            clock.bpmMap = map;
            clock.offset = song.offset;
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
        UpdateInputStatus();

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
