#nullable enable
using FMOD;
using System.Threading;

namespace RuniOS.Sounds
{
    public readonly partial struct SoundChannel
    {
        /// <summary>
        /// The state behind the handles of one playback at a time. A sound system reuses a slot for later playbacks, and the generation tells their handles apart.
        /// </summary>
        /// <remarks>
        /// The END callback takes <see cref="stopLock"/>, so no FMOD call may run under it.
        /// </remarks>
        internal sealed class Slot
        {
            public Slot(SoundSystem system)
            {
                this.system = system;
                retryPendingTimeSample = RetryPendingTimeSample;
            }

            public readonly SoundSystem system;

            // Guards the playback that owns this slot: generation, native, clip and onStop change together when a playback starts or ends,
            // and a stop handler is added or removed only while its playback still owns the slot.
            public readonly Lock stopLock = new();

            /// <summary>Written under <see cref="stopLock"/>; read with <see cref="Volatile"/> elsewhere.</summary>
            public int generation;
            Channel native;
            WaveAudioClip? clip;
            Action<SoundChannel>? onStop;

            // Guards the pending position: it, its onUpdate subscription and the setPosition call that sets or clears it change together,
            // so a later position replaces or cancels an earlier pending one.
            public readonly Lock positionLock = new();
            uint pendingTimeSample;
            Channel pendingNative;
            int pendingGeneration;
            bool hasPendingTimeSample;
            readonly Action retryPendingTimeSample;

            // Guards a read-modify-write of the channel MODE bits, and the loop count that the loop setter writes with them.
            public readonly Lock modeLock = new();

            // Guards a read-modify-write of the loop points.
            public readonly Lock loopPointsLock = new();

            // Guards a read-modify-write of the 3D minimum and maximum distances.
            public readonly Lock distanceLock = new();

            // Guards GetFadePoints, which reads the point count and then the points, against the calls that change the points.
            public readonly Lock fadePointsLock = new();

            // Guards GetMixMatrix, which reads the matrix size and then the matrix, against SetMixMatrix.
            public readonly Lock mixMatrixLock = new();

            public SoundChannel Start(Channel native, WaveAudioClip clip)
            {
                lock (stopLock)
                {
                    this.native = native;
                    this.clip = clip;
                    return new SoundChannel(this, native, clip, generation);
                }
            }

            public void AddStopHandler(int generation, Action<SoundChannel> handler)
            {
                lock (stopLock)
                {
                    // A handler added after its playback ended would be invoked for a later playback.
                    if (this.generation == generation)
                        onStop += handler;
                }
            }

            public void RemoveStopHandler(int generation, Action<SoundChannel> handler)
            {
                lock (stopLock)
                {
                    if (this.generation == generation)
                        onStop -= handler;
                }
            }

            /// <summary>
            /// Ends the current playback: its handles become disposed, and its stop handlers run once.
            /// </summary>
            public void End()
            {
                SoundChannel ended;
                Action<SoundChannel>? handlers;

                lock (stopLock)
                {
                    ended = new SoundChannel(this, native, clip, generation);
                    handlers = onStop;

                    native = default;
                    clip = null;
                    onStop = null;
                    Volatile.Write(ref generation, generation + 1);
                }

                handlers.SafeInvoke(ended);
            }

            /// <summary>
            /// Records the position that FMOD was not ready to take, so <see cref="SoundSystem.Update"/> applies it later. The caller holds <see cref="positionLock"/>.
            /// </summary>
            public void SetPendingTimeSampleUnsafe(Channel native, int generation, uint sample)
            {
                // A playback that already ended must not leave a position for a later playback.
                if (Volatile.Read(ref this.generation) != generation)
                    return;

                if (!hasPendingTimeSample)
                    system.onUpdate += retryPendingTimeSample;

                pendingTimeSample = sample;
                pendingNative = native;
                pendingGeneration = generation;
                hasPendingTimeSample = true;
            }

            /// <summary>
            /// Drops the pending position of the playback of <paramref name="generation"/>, because a position set now replaces it. The caller holds <see cref="positionLock"/>.
            /// </summary>
            public void ClearPendingTimeSampleUnsafe(int generation)
            {
                if (!hasPendingTimeSample || pendingGeneration != generation)
                    return;

                hasPendingTimeSample = false;
                system.onUpdate -= retryPendingTimeSample;
            }

            void RetryPendingTimeSample()
            {
                lock (positionLock)
                {
                    if (!hasPendingTimeSample)
                        return;

                    RESULT result = pendingNative.setPosition(pendingTimeSample, TIMEUNIT.PCM);
                    if (result == RESULT.ERR_NOTREADY)
                        return;

                    hasPendingTimeSample = false;
                    system.onUpdate -= retryPendingTimeSample;

                    // The playback ended before FMOD became ready, so there is nothing to apply the position to.
                    if (result == RESULT.ERR_INVALID_HANDLE || result == RESULT.ERR_CHANNEL_STOLEN)
                        return;

                    result.ThrowIfNotOk();
                }
            }
        }
    }
}
