#nullable enable
using RuniOS.Sounds;
using Unity.Profiling;

namespace RuniOS.NBS
{
    public sealed partial class NBSVoiceScheduler<TTransport>
    {
        /// <summary>Records one sound handed to FMOD: what it plays and the clocks it was scheduled with.</summary>
        sealed class Voice(SoundChannel channel, int mapIndex, double startPosition, WaveAudioClip clip, double ratio, NBSNoteMix mix, ulong startClock, ulong endClock)
        {
            public readonly SoundChannel channel = channel;
            public readonly int mapIndex = mapIndex;

            /// <summary>The song time, in the coordinates of the note, where the sound starts.</summary>
            public readonly double startPosition = startPosition;
            public readonly WaveAudioClip clip = clip;
            public readonly double ratio = ratio;

            /// <summary>The mix of the note, kept so a mix change does not read a timeline that the worker may have replaced.</summary>
            public readonly NBSNoteMix mix = mix;

            public ulong startClock = startClock;
            public ulong endClock = endClock;

            /// <summary>The timeline distance to the stop point while the end clock is released, or <see cref="double.NaN"/>.</summary>
            public double heldEndDistance = double.NaN;
        }

        /// <summary>The first unmixed DSP clock of one operation and the timeline position there. Nothing is scheduled before <see cref="clock"/>.</summary>
        readonly record struct ClockSnapshot(ulong clock, int sampleRate, double position)
        {
            public double ToClock(double distance, double absoluteTempo) => clock + ((distance / absoluteTempo) * sampleRate);

            public double ToDistance(double clockValue, double absoluteTempo) => ((clockValue - clock) / sampleRate) * absoluteTempo;
        }

        static readonly ProfilerMarker clockSnapshotMarker = new("NBSVoiceScheduler.TryTakeClockSnapshot");

        /// <summary>Reads the first unmixed clock and the transport position there, both on the DSP clock, so no wall clock is involved.</summary>
        bool TryTakeClockSnapshot(in NBSPlaybackRate rate, NBSLoopRange? loop, out ClockSnapshot snapshot)
        {
            using ProfilerMarker.AutoScope profilerScope = clockSnapshotMarker.Auto();

            snapshot = default;
            int sampleRate = system.outputSampleRate;
            if (sampleRate <= 0 || !NBSClockAnchor.TryGetNextMixClock(system, out ulong clock))
                return false;

            // An anchor after the next mix clock belongs to a clock that was reset or could not be read, and the transport moves it again.
            NBSClockAnchor anchor = transport.clockAnchor;
            if (anchor.dspClock > clock)
                return false;

            double linear = transport.isPlaying && !transport.isPaused ? anchor.GetTime(clock, rate.tempo, sampleRate) : anchor.time;
            double position = loop is { } range ? range.Fold(linear, rate.tempo) : linear;
            snapshot = new ClockSnapshot(clock, sampleRate, position);
            return double.IsFinite(position);
        }

        static ulong ToClock(double value) => value <= 0 ? 0 : value >= ulong.MaxValue ? ulong.MaxValue : (ulong)Math.Round(value);

        static readonly ProfilerMarker createVoiceMarker = new("NBSVoiceScheduler.CreateVoiceUnsafe");
        static readonly ProfilerMarker playSoundMarker = new("NBSVoiceScheduler.PlaySound");

        void CreateVoiceUnsafe(in NBSPlannedVoice plan, in NBSPlaybackRate rate, in ClockSnapshot snapshot)
        {
            using ProfilerMarker.AutoScope profilerScope = createVoiceMarker.Auto();

            WaveAudioClip? clip = timeline.GetClip(plan.mapIndex);
            if (clip == null || clip.isDisposed)
                return;

            double ratio = timeline.GetRatio(plan.mapIndex);
            double sourceScale = plan.placement.sourceScale;
            bool forwardSource = plan.placement.startsAtAttack;
            double sourceLength = plan.length * sourceScale;

            // A late start skips the part of the sound that should already have been heard.
            double sourceTime = plan.sourceTime;
            if (plan.distance < 0)
                sourceTime += (forwardSource ? -plan.distance : plan.distance) * sourceScale;

            double remainingSource = forwardSource ? sourceLength - sourceTime : sourceTime;
            if (!(remainingSource > 0))
                return;

            double absolutePitch = Math.Abs((double)rate.pitch);
            ulong startClock = Math.Max(snapshot.clock, ToClock(snapshot.ToClock(Math.Max(0, plan.distance), Math.Abs((double)rate.tempo))));
            ulong endClock = plan.stopped && forwardSource
                ? ToClock(startClock + ((remainingSource / (ratio * absolutePitch)) * snapshot.sampleRate))
                : 0;

            SoundChannel channel;
            using (playSoundMarker.Auto())
            {
                if (!system.Execute(static (soundSystem, sound) => soundSystem.PlaySound(sound, true), clip, out channel))
                    return;
            }

            Voice voice = new Voice(channel, plan.mapIndex, plan.position, clip, ratio, timeline.GetMix(plan.mapIndex), startClock, endClock);
            try
            {
                channel.frequency = (float)(clip.frequency * ratio * absolutePitch * Math.Sign(rate.pitch));
                channel.timeSample = (uint)Math.Clamp(Math.Round(sourceTime * clip.frequency), 0, clip.samples - 1d);
                channel.SetDelay(startClock, endClock);

                // A mix change either sees the voice in the list or is seen by ApplyMix, so no voice keeps an old mix.
                lock (mixLock)
                {
                    ApplyMix(voice);
                    lock (voiceLock)
                        voices.Add(voice);
                }

                // The cached handler is shared by every voice, so subscribing allocates nothing.
                channel.onStop += removeVoiceHandler;
                channel.UnPause();
            }
            catch (ObjectDisposedException)
            {
                RemoveVoice(channel);
            }
        }

        void RemoveVoice(SoundChannel channel)
        {
            lock (voiceLock)
            {
                for (int i = 0; i < voices.Count; i++)
                {
                    if (voices[i].channel == channel)
                    {
                        voices.RemoveAt(i);
                        return;
                    }
                }
            }
        }

        /// <summary>Copies the voices so FMOD calls never run under <see cref="voiceLock"/>, which the stop callback takes.</summary>
        List<Voice> SnapshotVoicesUnsafe()
        {
            voiceSnapshot.Clear();
            lock (voiceLock)
                voiceSnapshot.AddRange(voices);

            return voiceSnapshot;
        }

        void StopVoice(Voice voice)
        {
            // Removing a handler that the channel does not have, such as one of a voice whose channel already stopped, does nothing.
            voice.channel.onStop -= removeVoiceHandler;

            RemoveVoice(voice.channel);
            voice.channel.Stop();
        }

        static readonly ProfilerMarker stopAllVoicesMarker = new("NBSVoiceScheduler.StopAllVoicesUnsafe");

        void StopAllVoicesUnsafe()
        {
            using ProfilerMarker.AutoScope profilerScope = stopAllVoicesMarker.Auto();

            List<Voice> snapshot = SnapshotVoicesUnsafe();
            for (int i = 0; i < snapshot.Count; i++)
                StopVoice(snapshot[i]);
        }

        void CancelPendingVoicesUnsafe(ulong now)
        {
            List<Voice> snapshot = SnapshotVoicesUnsafe();
            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i].startClock > now)
                    StopVoice(snapshot[i]);
            }
        }

        void SetFrequency(Voice voice, float pitch)
        {
            voice.channel.frequency = (float)(voice.clip.frequency * voice.ratio * Math.Abs((double)pitch) * Math.Sign(pitch));
        }
    }
}
