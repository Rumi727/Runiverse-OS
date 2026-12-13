#nullable enable
#if UNITY_EDITOR
using RuniOS.Rhythm;
using RuniOS.Sounds;
using RuniOS.Utility;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using UnityEditorInternal;
using UnityEngine;

// ReSharper disable All

public sealed partial class RhythmClockTestWindow
{
    /// <summary>
    /// 노트와 이보다 많이 차이 나면(초) 판정하지 않습니다.
    /// </summary>
    const double judgementWindow = 0.15;

    X11RawInput? input;

    // Read by the input thread.
    volatile WaveAudioClip? hitClip;
    volatile bool acceptingKeys;
    volatile bool acceptingButtons;

    double lastHitBeat = double.NegativeInfinity;
    readonly ConcurrentQueue<double> errors = new ConcurrentQueue<double>();

    int errorCount;
    double errorMean;
    double errorSquareSum;

    void OnKeyDown(int key, long timestamp)
    {
        // D, F, J, K, Space
        if (acceptingKeys && key is (40 or 41 or 44 or 45 or 65))
            Hit(timestamp);
    }

    void OnButtonDown(int button, long timestamp)
    {
        // Left, Right
        if (acceptingButtons && button is (1 or 3))
            Hit(timestamp);
    }

    /// <summary>
    /// 입력 스레드에서 호출됩니다. 유니티 프레임을 기다리지 않고 히트사운드를 재생하고 판정합니다.
    /// </summary>
    void Hit(long timestamp)
    {
        try
        {
            WaveAudioClip? clip = hitClip;
            if (clip != null)
                PlayClip(clip, hitSoundVolume);

            RhythmClock? clock = this.clock;
            if (clock == null || !clock.source.isPlaying || clock.source.isPaused)
                return;

            // Goes back to the moment the key arrived, so that playing the sound does not delay the judgement.
            double elapsed = (Stopwatch.GetTimestamp() - timestamp) / (double)Stopwatch.Frequency;
            Judge(clock, GetJudgementTime(clock) - (elapsed * clock.source.tempo));
        }
        catch (InvalidOperationException)
        {
            // The sound system was reset or disposed while the key was handled.
        }
    }

    void Judge(RhythmClock clock, double time)
    {
        BPMMap map = clock.bpmMap;
        float tempo = clock.source.tempo;
        if (tempo <= 0)
            return;

        double note = map.TimeToBeat(time).Floor();
        if (map.BeatToTime(note + 1) - time < time - map.BeatToTime(note))
            note++;

        // Each note is judged once.
        double lastHit = GetLastHitBeat(map, time, tempo);
        if (note <= lastHit)
            note = lastHit + 1;

        double error = (time - map.BeatToTime(note)) / tempo;
        if (error.Abs() > judgementWindow)
            return;

        Volatile.Write(ref lastHitBeat, note);
        errors.Enqueue(error);
    }

    /// <summary>
    /// 지금 들리는 시간을 가져옵니다.
    /// </summary>
    double GetJudgementTime(RhythmClock clock) => clock.outputTime - ((outputLatency / 1000) * clock.source.tempo);

    /// <summary>
    /// 마지막으로 친 노트를 가져옵니다. 시간을 되돌려 그 노트가 다시 내려오는 중이면 친 노트가 없는 것으로 봅니다.
    /// </summary>
    double GetLastHitBeat(BPMMap map, double time, float tempo)
    {
        double beat = Volatile.Read(ref lastHitBeat);
        return (map.BeatToTime(beat) - time) / tempo > judgementWindow * 2 ? double.NegativeInfinity : beat;
    }

    void UpdateJudgement(RhythmTestLane lane)
    {
        acceptingKeys = InternalEditorUtility.isApplicationActive && focusedWindow == this && lane.focusController?.focusedElement == lane;

        acceptingButtons = acceptingKeys && lane.hovered;

        lane.acceptingKeys = acceptingKeys;
        lane.scrollSpeed = scrollSpeed;
        lane.map = clock?.bpmMap;

        if (clock != null && clock.source != null)
        {
            lane.tempo = clock.source.tempo;
            lane.time = GetJudgementTime(clock);
            lane.lastHitBeat = GetLastHitBeat(clock.bpmMap, lane.time, lane.tempo);
        }

        lane.MarkDirtyRepaint();

        bool judged = false;
        double error = 0;
        while (errors.TryDequeue(out double result))
        {
            error = result * 1000;
            judged = true;

            errorCount++;
            double difference = error - errorMean;
            errorMean += difference / errorCount;
            errorSquareSum += difference * (error - errorMean);
        }

        if (input?.error is string inputError)
            SetError(inputError);

        if (!judged || judgement == null)
            return;

        judgement.style.color = error.Abs() <= 20 ? new Color(0.3f, 0.85f, 0.4f) : error < 0 ? beatColor : measureColor;
        judgement.text =
            $"{error:+0.0;-0.0;0.0}ms\n" +
            $"<size=12>평균 {errorMean:+0.0;-0.0;0.0}ms, 표준 편차 {(errorSquareSum / errorCount).Sqrt():0.0}ms, {errorCount}번</size>";
    }

    void ResetJudgement()
    {
        errors.Clear();
        errorCount = 0;
        errorMean = 0;
        errorSquareSum = 0;

        if (judgement != null)
        {
            judgement.style.color = Color.gray;
            judgement.text = "-\n<size=12>음수는 일찍, 양수는 늦게 누른 것입니다.</size>";
        }
    }
}
#endif
