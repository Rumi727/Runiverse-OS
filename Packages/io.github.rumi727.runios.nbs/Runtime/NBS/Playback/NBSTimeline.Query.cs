#nullable enable
using Unity.Profiling;

namespace RuniOS.NBS
{
    public sealed partial class NBSTimeline
    {
        static readonly ProfilerMarker queryMarker = new("NBSTimeline.Query");

        /// <summary>
        /// Finds the sounds that start within a range of travel distance from a position.<br/>
        /// 위치에서 진행 거리 범위 안에 시작하는 소리를 찾습니다.
        /// </summary>
        /// <param name="position">
        /// The current song time in seconds.<br/>
        /// 초 단위 현재 곡 시간입니다.
        /// </param>
        /// <param name="rate">
        /// The playback rate. Nothing is found when <see cref="NBSPlaybackRate.canPlace"/> is <see langword="false"/>.<br/>
        /// 재생 속도입니다. <see cref="NBSPlaybackRate.canPlace"/>가 <see langword="false"/>이면 아무것도 찾지 않습니다.
        /// </param>
        /// <param name="loop">
        /// The loop range, or <see langword="null"/> without looping.<br/>
        /// 반복 범위이며, 반복하지 않으면 <see langword="null"/>입니다.
        /// </param>
        /// <param name="fromDistance">
        /// The start of the distance range in timeline seconds. A negative value also finds starts that are slightly behind.<br/>
        /// 타임라인 초 단위 거리 범위의 시작입니다. 음수이면 약간 지난 시작도 찾습니다.
        /// </param>
        /// <param name="includeFrom">
        /// Whether a start exactly at <paramref name="fromDistance"/> is included.<br/>
        /// 정확히 <paramref name="fromDistance"/>에 있는 시작을 포함할지 여부입니다.
        /// </param>
        /// <param name="toDistance">
        /// The inclusive end of the distance range in timeline seconds.<br/>
        /// 포함되는 타임라인 초 단위 거리 범위의 끝입니다.
        /// </param>
        /// <param name="output">
        /// The list that receives the sounds, in no particular order.<br/>
        /// 소리를 받을 리스트이며 순서는 정해져 있지 않습니다.
        /// </param>
        public void Query(double position, in NBSPlaybackRate rate, NBSLoopRange? loop, double fromDistance, bool includeFrom, double toDistance, List<NBSPlannedVoice> output)
        {
            using ProfilerMarker.AutoScope profilerScope = queryMarker.Auto();

            ArgumentNullException.ThrowIfNull(output);
            if (!rate.canPlace || toDistance < fromDistance)
                return;

            bool forward = rate.tempo > 0;
            Window window = new Window(rate, loop, fromDistance, includeFrom, toDistance, GetUnitPlacement(rate).entry);

            if (loop is not { } range || (forward ? position >= range.end : position < range.start))
            {
                QuerySegment(window, position, forward ? double.PositiveInfinity : double.NegativeInfinity, 0, true, output);
                return;
            }

            double segmentStart = position;
            double offset = 0;
            for (int segment = 0; offset <= toDistance; segment++)
            {
                double boundary = forward ? range.end : range.start;
                QuerySegment(window, segmentStart, boundary, offset, segment == 0, output);

                offset += Math.Abs(boundary - segmentStart);
                segmentStart = forward ? range.start : range.end;
            }
        }

        static readonly ProfilerMarker queryActiveMarker = new("NBSTimeline.QueryActive");

        /// <summary>
        /// Finds the sounds that are already playing at a position, entered before it and ending after it.<br/>
        /// 위치에서 이미 재생 중인 소리, 즉 그 이전에 진입하고 그 이후에 끝나는 소리를 찾습니다.
        /// </summary>
        /// <param name="position">
        /// The current song time in seconds.<br/>
        /// 초 단위 현재 곡 시간입니다.
        /// </param>
        /// <param name="rate">
        /// The playback rate. Nothing is found when <see cref="NBSPlaybackRate.canPlace"/> is <see langword="false"/>.<br/>
        /// 재생 속도입니다. <see cref="NBSPlaybackRate.canPlace"/>가 <see langword="false"/>이면 아무것도 찾지 않습니다.
        /// </param>
        /// <param name="loop">
        /// The loop range, or <see langword="null"/> without looping.<br/>
        /// 반복 범위이며, 반복하지 않으면 <see langword="null"/>입니다.
        /// </param>
        /// <param name="output">
        /// The list that receives the sounds with a distance of <c>0</c> and their offsets.<br/>
        /// 거리 <c>0</c>과 오프셋을 가진 소리를 받을 리스트입니다.
        /// </param>
        /// <remarks>
        /// A sound that starts exactly at <paramref name="position"/> is not included; <see cref="Query"/> finds it with <c>includeFrom</c>.<br/>
        /// 정확히 <paramref name="position"/>에서 시작하는 소리는 포함하지 않으며, <c>includeFrom</c>을 지정한 <see cref="Query"/>가 찾습니다.
        /// </remarks>
        public void QueryActive(double position, in NBSPlaybackRate rate, NBSLoopRange? loop, List<NBSPlannedVoice> output)
        {
            using ProfilerMarker.AutoScope profilerScope = queryActiveMarker.Auto();

            ArgumentNullException.ThrowIfNull(output);
            if (!rate.canPlace)
                return;

            bool forward = rate.tempo > 0;
            bool looping = loop is { } range && (forward ? position < range.end : position >= range.start);

            Domain domain = Domain.Create(loop, looping, forward, true);
            QueryContaining(rate, domain, position, position, 0, output);
        }

        /// <param name="entryOffset">Where the entry of every note lies, in lengths from the note time: <c>0</c>, <c>1</c>, or <c>-1</c>.</param>
        readonly record struct Window(NBSPlaybackRate rate, NBSLoopRange? loop, double from, bool includeFrom, double to, double entryOffset)
        {
            public bool Contains(double distance) => (includeFrom ? distance >= from : distance > from) && distance <= to;
        }

        /// <summary>The notes whose base length has the same power of two, in time order, and the longest base length among them.</summary>
        readonly record struct LengthClass(int[] notes, double maximumBase);

        /*
         * A note is placed at most its own length away from its time, so a search by time widens its range by the longest length it can meet.
         * Widening every search by the longest note of the map scans every note around a position, even where only short notes play,
         * so the notes are grouped by length, and each group is searched only as far as its own longest note reaches.
         * Grouping by the power of two keeps each search within twice the length of every note it scans, for any tempo and pitch.
         */
        static LengthClass[] CreateLengthClasses(double[] bases)
        {
            int minimumExponent = int.MaxValue;
            int maximumExponent = int.MinValue;
            for (int i = 0; i < bases.Length; i++)
            {
                if (!double.IsFinite(bases[i]))
                    continue;

                int exponent = Math.ILogB(bases[i]);
                minimumExponent = Math.Min(minimumExponent, exponent);
                maximumExponent = Math.Max(maximumExponent, exponent);
            }

            if (minimumExponent > maximumExponent)
                return [];

            // A counting sort by exponent, which keeps the time order within each group. It runs only when the timeline is built.
            int[] counts = new int[(maximumExponent - minimumExponent) + 1];
            double[] maximumBases = new double[counts.Length];
            int groupCount = 0;
            for (int i = 0; i < bases.Length; i++)
            {
                if (!double.IsFinite(bases[i]))
                    continue;

                int group = Math.ILogB(bases[i]) - minimumExponent;
                if (counts[group]++ == 0)
                    groupCount++;

                maximumBases[group] = Math.Max(maximumBases[group], bases[i]);
            }

            int[][] groups = new int[counts.Length][];
            for (int group = 0; group < counts.Length; group++)
            {
                groups[group] = counts[group] == 0 ? [] : new int[counts[group]];
                counts[group] = 0;
            }

            for (int i = 0; i < bases.Length; i++)
            {
                if (double.IsFinite(bases[i]))
                {
                    int group = Math.ILogB(bases[i]) - minimumExponent;
                    groups[group][counts[group]++] = i;
                }
            }

            LengthClass[] classes = new LengthClass[groupCount];
            int classIndex = 0;
            for (int group = 0; group < groups.Length; group++)
            {
                if (groups[group].Length != 0)
                    classes[classIndex++] = new LengthClass(groups[group], maximumBases[group]);
            }

            return classes;
        }

        /// <summary>Gets the placement of a note at time <c>0</c> with a length of <c>1</c>, which tells on which side of the note time every note lies at a rate.</summary>
        static NBSNotePlacement GetUnitPlacement(in NBSPlaybackRate rate) => NBSNotePlacement.Compute(0, 1, 1, rate);

        /// <summary>Finds the first note of a group at or after a time.</summary>
        int FindNoteAtOrAfter(int[] group, double time)
        {
            ReadOnlySpan<NBSMapNote> notes = map.notes.AsSpan();
            int low = 0;
            int high = group.Length;
            while (low < high)
            {
                int middle = (low + high) >> 1;
                if (notes[group[middle]].time < time)
                    low = middle + 1;
                else
                    high = middle;
            }

            return low;
        }

        /// <summary>The range of note times whose attack the traversal reaches.</summary>
        readonly record struct Domain(double low, double high)
        {
            public bool Contains(double time) => time >= low && time < high;

            public static Domain Create(NBSLoopRange? loop, bool looping, bool forward, bool firstPass)
            {
                if (!looping || loop is not { } range)
                    return new Domain(double.NegativeInfinity, double.PositiveInfinity);

                // The first forward pass also plays the intro; later passes and reverse passes stay inside the loop.
                if (firstPass)
                    return forward ? new Domain(double.NegativeInfinity, range.end) : new Domain(range.start, double.PositiveInfinity);

                return new Domain(range.start, range.end);
            }
        }

        void QuerySegment(in Window window, double segmentStart, double boundary, double offset, bool firstSegment, List<NBSPlannedVoice> output)
        {
            bool forward = window.rate.tempo > 0;

            // Late starts are only searched behind the current position, never across a wrap.
            double nearDistance = firstSegment ? window.from - offset : Math.Max(0, window.from - offset);
            double farDistance = window.to - offset;
            double nearPosition = forward ? segmentStart + nearDistance : segmentStart - nearDistance;
            double farPosition = forward ? Math.Min(boundary, segmentStart + farDistance) : Math.Max(boundary, segmentStart - farDistance);
            double low = Math.Min(nearPosition, farPosition);
            double high = Math.Max(nearPosition, farPosition);

            Domain domain = Domain.Create(window.loop, window.loop != null && !double.IsInfinity(boundary), forward, firstSegment);
            ReadOnlySpan<NBSMapNote> notes = map.notes.AsSpan();
            for (int c = 0; c < lengthClasses.Length; c++)
            {
                // The entry is the note time plus entryOffset lengths, so the note times lie on one side of the entries, or on them.
                int[] group = lengthClasses[c].notes;
                double maximumLength = window.rate.timelineScale * lengthClasses[c].maximumBase;
                double first = low - (Math.Max(window.entryOffset, 0) * maximumLength);
                double last = high - (Math.Min(window.entryOffset, 0) * maximumLength);
                for (int j = FindNoteAtOrAfter(group, first); j < group.Length && notes[group[j]].time <= last; j++)
                {
                    int i = group[j];
                    if (!domain.Contains(notes[i].time) || !TryPlace(i, window.rate, out NBSNotePlacement placement, out double length, out bool stopped))
                        continue;

                    double entry = placement.entry;
                    if (forward ? entry >= boundary || (!firstSegment && entry < segmentStart) : entry < boundary || (!firstSegment && entry > segmentStart))
                        continue;

                    double distance = offset + (forward ? entry - segmentStart : segmentStart - entry);
                    if (window.Contains(distance))
                        output.Add(new NBSPlannedVoice(i, distance, entry, placement.GetSourceTime(entry), placement, length, stopped));
                }
            }
        }

        void QueryContaining(in NBSPlaybackRate rate, Domain domain, double point, double searchCenter, double distance, List<NBSPlannedVoice> output)
        {
            // A note covers its time plus unit.low to unit.high lengths, so a note that covers the point lies within that many lengths on the other side of it.
            NBSNotePlacement unit = GetUnitPlacement(rate);
            ReadOnlySpan<NBSMapNote> notes = map.notes.AsSpan();
            for (int c = 0; c < lengthClasses.Length; c++)
            {
                int[] group = lengthClasses[c].notes;
                double maximumLength = rate.timelineScale * lengthClasses[c].maximumBase;
                double first = searchCenter - (unit.high * maximumLength);
                double last = searchCenter - (unit.low * maximumLength);
                for (int j = FindNoteAtOrAfter(group, first); j < group.Length && notes[group[j]].time <= last; j++)
                {
                    int i = group[j];
                    if (!domain.Contains(notes[i].time) || !TryPlace(i, rate, out NBSNotePlacement placement, out double length, out bool stopped))
                        continue;

                    if (placement.low < point && point < placement.high)
                        output.Add(new NBSPlannedVoice(i, distance, point, placement.GetSourceTime(point), placement, length, stopped));
                }
            }
        }

        bool TryPlace(int mapIndex, in NBSPlaybackRate rate, out NBSNotePlacement placement, out double length, out bool stopped)
        {
            placement = default;
            stopped = false;
            length = double.NaN;
            if (!IsAudible(mapIndex, rate))
                return false;

            length = GetLength(mapIndex, rate, out stopped);
            if (!(length > 0))
                return false;

            placement = GetPlacement(mapIndex, length, rate);
            return true;
        }
    }
}
