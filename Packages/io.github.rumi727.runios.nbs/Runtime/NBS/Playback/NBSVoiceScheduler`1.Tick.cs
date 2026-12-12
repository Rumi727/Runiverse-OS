#nullable enable
using System.Threading;
using Unity.Profiling;

namespace RuniOS.NBS
{
    public sealed partial class NBSVoiceScheduler<TTransport>
    {
        static readonly ProfilerMarker tickMarker = new("NBSVoiceScheduler.Tick");

        void NBSPlaybackWorker.IClient.Tick()
        {
            using ProfilerMarker.AutoScope profilerScope = tickMarker.Auto();

            // The transport is read before the gate to keep the lock order transport -> scheduler.
            // A command that runs in between bumps the generation, and this pass is skipped.
            long observedGeneration = Volatile.Read(ref generation);
            long observedResyncRequest = Volatile.Read(ref resyncRequest);
            bool resync = observedResyncRequest != handledResyncRequest;
            if (!resync && (!transport.isPlaying || transport.isPaused))
                return;

            NBSPlaybackRate rate = ReadRate();
            NBSLoopRange? loop = ReadLoop();
            bool hasSnapshot = TryTakeClockSnapshot(rate, loop, out ClockSnapshot snapshot);
            if (!resync && (!rate.canPlace || !hasSnapshot))
                return;

            lock (gate)
            {
                if (isDisposed || observedGeneration != Volatile.Read(ref generation))
                    return;

                // A resync requested by Resync. Without a readable clock the sounds only stop, and scheduling starts again once the clock is back.
                // Only the requests seen before the transport was read are handled, so a later one resyncs again on the next pass.
                if (resync)
                {
                    handledResyncRequest = observedResyncRequest;
                    if (snapshot.sampleRate > 0)
                        ResyncUnsafe(rate, loop, snapshot);
                    else
                    {
                        StopAllVoicesUnsafe();
                        hasCursor = false;
                    }

                    return;
                }

                if (!ReferenceEquals(clip.map, timeline.map) || !hasCursor)
                {
                    ResyncUnsafe(rate, loop, snapshot);
                    return;
                }

                double absoluteTempo = Math.Abs((double)rate.tempo);
                double fromDistance = snapshot.ToDistance(cursorClock, absoluteTempo);
                double toDistance = NBSPlaybackSettings.schedulingLookahead * absoluteTempo;
                if (toDistance <= fromDistance)
                    return;

                ScheduleUnsafe(rate, loop, snapshot, fromDistance, false, toDistance);
            }
        }

        static readonly ProfilerMarker scheduleMarker = new("NBSVoiceScheduler.ScheduleUnsafe");

        void ScheduleUnsafe(in NBSPlaybackRate rate, NBSLoopRange? loop, in ClockSnapshot snapshot, double fromDistance, bool includeFrom, double toDistance)
        {
            using ProfilerMarker.AutoScope profilerScope = scheduleMarker.Auto();

            planned.Clear();
            timeline.Query(snapshot.position, rate, loop, fromDistance, includeFrom, toDistance, planned);
            for (int i = 0; i < planned.Count; i++)
                CreateVoiceUnsafe(planned[i], rate, snapshot);

            cursorClock = snapshot.ToClock(toDistance, Math.Abs((double)rate.tempo));
            hasCursor = true;
        }

        static readonly ProfilerMarker resyncMarker = new("NBSVoiceScheduler.ResyncUnsafe");

        void ResyncUnsafe(in NBSPlaybackRate rate, NBSLoopRange? loop, in ClockSnapshot snapshot)
        {
            using ProfilerMarker.AutoScope profilerScope = resyncMarker.Auto();

            StopAllVoicesUnsafe();
            hasCursor = false;
            committedRate = rate;

            NBSMap map = clip.map;
            if (!ReferenceEquals(map, timeline.map))
                Volatile.Write(ref timeline, new NBSTimeline(map, bank));

            if (!transport.isPlaying || transport.isPaused || !rate.canPlace)
                return;

            planned.Clear();
            timeline.QueryActive(snapshot.position, rate, loop, planned);
            for (int i = 0; i < planned.Count; i++)
                CreateVoiceUnsafe(planned[i], rate, snapshot);

            ScheduleUnsafe(rate, loop, snapshot, 0, true, NBSPlaybackSettings.schedulingLookahead * Math.Abs((double)rate.tempo));
        }
    }
}
