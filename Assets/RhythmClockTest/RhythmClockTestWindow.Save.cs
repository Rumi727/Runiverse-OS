#nullable enable
#if UNITY_EDITOR
using RuniOS.Sounds;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// ReSharper disable All

public sealed partial class RhythmClockTestWindow
{
    // Committed, so it holds only what is the same on every machine.
    const string songsPath = "Assets/RhythmClockTest/Songs.json";
    const string settingsPath = "UserSettings/RhythmClockTestWindow.json";

    [Serializable]
    sealed class SongList
    {
        public List<Song> songs = new List<Song>();
    }

    /// <summary>
    /// 사람과 장치마다 다른 설정입니다.
    /// </summary>
    [Serializable]
    sealed class Settings
    {
        public int songIndex;
        public bool metronome;
        public float metronomeVolume;
        public float hitSoundVolume;
        public double startTime;
        public double outputLatency;
        public float scrollSpeed;
    }

    void Save()
    {
        SongList list = new SongList();
        foreach (Song song in songs)
        {
            // The reference is only valid in this session and would change the file every time. The ID is enough to find the source again.
            Song saved = CloneSong(song);
            saved.source = null;
            list.songs.Add(saved);
        }

        // Rewriting the same content would make Unity import the file again.
        string json = JsonUtility.ToJson(list, true) + "\n";
        if (!File.Exists(songsPath) || File.ReadAllText(songsPath).Replace("\r\n", "\n") != json)
            File.WriteAllText(songsPath, json);

        Settings settings = new Settings
        {
            songIndex = songIndex,
            metronome = metronome,
            metronomeVolume = metronomeVolume,
            hitSoundVolume = hitSoundVolume,
            startTime = startTime,
            outputLatency = outputLatency,
            scrollSpeed = scrollSpeed
        };

        File.WriteAllText(settingsPath, JsonUtility.ToJson(settings, true));
    }

    void Load()
    {
        if (File.Exists(songsPath))
            songs = JsonUtility.FromJson<SongList>(File.ReadAllText(songsPath)).songs;

        if (File.Exists(settingsPath))
        {
            Settings settings = JsonUtility.FromJson<Settings>(File.ReadAllText(settingsPath));
            songIndex = settings.songIndex;
            metronome = settings.metronome;
            metronomeVolume = settings.metronomeVolume;
            hitSoundVolume = settings.hitSoundVolume;
            startTime = settings.startTime;
            outputLatency = settings.outputLatency;
            scrollSpeed = settings.scrollSpeed;
        }
    }

    static string GetSourceId(RuniAudioSource? source) => source != null ? GlobalObjectId.GetGlobalObjectIdSlow(source).ToString() : string.Empty;

    void OnSourceChanged(int index)
    {
        if (index >= songs.Count)
            return;

        // A destroyed source is not really null. It went missing with its scene, so its ID is kept to find it again.
        Song song = songs[index];
        if (song.source != null || ReferenceEquals(song.source, null))
            song.sourceId = GetSourceId(song.source);
    }

    void UpdateSourceIds()
    {
        foreach (Song song in songs)
        {
            if (song.source != null)
                song.sourceId = GetSourceId(song.source);
        }
    }

    /// <summary>
    /// 열려 있는 씬에서 저장된 ID로 소스를 다시 찾습니다.
    /// </summary>
    bool RestoreSources()
    {
        bool restored = false;
        foreach (Song song in songs)
        {
            if (song.source != null || !GlobalObjectId.TryParse(song.sourceId, out GlobalObjectId id))
                continue;

            song.source = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as RuniAudioSource;
            restored |= song.source != null;
        }

        return restored;
    }

    // The scene of a source may be opened after the window.
    void OnHierarchyChange()
    {
        if (!RestoreSources())
            return;

        serializedObject?.Update();
        UpdateClock();
    }
}
#endif
