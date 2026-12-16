#nullable enable
#if UNITY_EDITOR
using RuniOS.Rhythm;
using RuniOS.Sounds;
using RuniOS.Utility;
using System.Collections.Generic;
using System.Diagnostics;

// ReSharper disable All

public sealed partial class RhythmClockTestWindow
{
    /// <summary>
    /// 메트로놈을 미리 예약해 두는 시간입니다. 창이 이보다 오래 갱신되지 않으면 그 사이의 박자는 건너뜁니다.
    /// </summary>
    const double lookahead = 0.25;

    /// <summary>
    /// 예상한 시간과 이보다 많이 다르면 탐색이나 루프로 보고 메트로놈을 다시 예약합니다.
    /// </summary>
    const double seekThreshold = 0.03;

    /// <summary>
    /// 입력 중인 BPM이 너무 크거나 음수여도 에디터가 멈추지 않게 한 번에 예약하는 수를 제한합니다.
    /// </summary>
    const int maxTicksPerUpdate = 16;

    WaveAudioClip? beatClip;
    WaveAudioClip? measureClip;

    readonly List<SoundChannel> ticks = new List<SoundChannel>();
    double nextBeat;
    double lastTime;
    float lastTempo;
    long lastTimestamp;
    bool scheduling;

    void UpdateMetronome(RhythmClock clock)
    {
        RuniAudioSource? source = clock.source;
        if (source == null)
            return;

        float tempo = source.tempo;

        if (!metronome || !source.isPlaying || source.isPaused || tempo <= 0)
        {
            CancelTicks();
            return;
        }

        SoundSystem system = SoundSystem.main;
        if (!system.Execute(static x => (x.TryGetMixStamp(out SoundMixStamp stamp), stamp), out (bool hasStamp, SoundMixStamp stamp) mix) || !mix.hasStamp)
        {
            CancelTicks();
            return;
        }

        long timestamp = Stopwatch.GetTimestamp();
        double time = clock.time;

        double expectedTime = lastTime + (((timestamp - lastTimestamp) / (double)Stopwatch.Frequency) * tempo);
        if (scheduling && (tempo != lastTempo || (time - expectedTime).Abs() > seekThreshold))
            CancelTicks();

        lastTime = time;
        lastTempo = tempo;
        lastTimestamp = timestamp;

        if (!scheduling)
        {
            nextBeat = clock.beat.Ceil();
            scheduling = true;
        }

        for (int i = ticks.Count - 1; i >= 0; i--)
        {
            if (ticks[i].isDisposed)
                ticks.RemoveAt(i);
        }

        for (int i = 0; i < maxTicksPerUpdate; i++)
        {
            double delay = (clock.bpmMap.BeatToTime(nextBeat) - time) / tempo;
            if (!(delay < lookahead))
                break;

            // A beat that has already passed is skipped instead of being played late.
            if (delay >= 0)
            {
                double stampDelay = delay + ((timestamp - mix.stamp.timestamp) / (double)Stopwatch.Frequency);
                ulong startClock = mix.stamp.dspClock + (ulong)(stampDelay * system.outputSampleRate);

                WaveAudioClip? clip = clock.bpmMap.GetBeatInMeasure(nextBeat) == 0 ? measureClip : beatClip;
                if (clip != null)
                    ticks.Add(PlayClip(clip, metronomeVolume, startClock));
            }

            nextBeat++;
        }
    }

    void CancelTicks()
    {
        foreach (SoundChannel tick in ticks)
        {
            if (!tick.isDisposed)
                tick.Stop();
        }

        ticks.Clear();
        scheduling = false;
    }
}
#endif
