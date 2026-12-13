#nullable enable
using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace RuniOS.Rhythm
{
    /// <summary>
    /// Converts between beats and time across BPM changes, and tells the position of beats in measures.<br/>
    /// BPM 변화를 반영하여 박자와 시간을 서로 변환하고, 박자의 마디 안 위치를 알려줍니다.
    /// </summary>
    /// <remarks>
    /// Beat <c>0</c> is <c>0</c> seconds, and song offsets are not included.<br/>
    /// Positions before the first change use the initial BPM, and positions after the last change use the last BPM.<br/>
    /// A measure begins at beat <c>0</c> and at each change that has a time signature. Other changes continue the measure.<br/>
    /// The map is immutable and can be read from any thread.
    /// <br/><br/>
    /// 0박자는 0초이며, 곡 오프셋은 포함하지 않습니다.<br/>
    /// 첫 변화 이전의 위치는 시작 BPM으로, 마지막 변화 이후의 위치는 마지막 BPM으로 계산합니다.<br/>
    /// 마디는 0박자와 박자표가 있는 변화에서 시작합니다. 그 외의 변화에서는 마디가 이어집니다.<br/>
    /// 맵은 불변이며 어느 스레드에서든 읽을 수 있습니다.
    /// </remarks>
    public sealed class BPMMap
    {
        /// <summary>
        /// Gets the segments in ascending beat order. The first segment always has the initial BPM and time signature.<br/>
        /// 구간을 박자 오름차순으로 가져옵니다. 첫 구간은 항상 시작 BPM과 시작 박자표를 가집니다.
        /// </summary>
        /// <remarks>
        /// The first segment begins at beat <c>0</c>, or at the first change when that is before beat <c>0</c>.<br/>
        /// Changes that share a beat are all kept, so a segment may have no length.
        /// <br/><br/>
        /// 첫 구간은 0박자에서 시작하며, 첫 변화가 0박자보다 앞이면 그 변화의 박자에서 시작합니다.<br/>
        /// 같은 박자의 변화를 모두 유지하므로 길이가 없는 구간이 있을 수 있습니다.
        /// </remarks>
        public ImmutableArray<BPMSegment> segments { get; }

        /// <summary>
        /// Initializes a BPM map from an initial BPM, an initial time signature, and their changes.<br/>
        /// 시작 BPM, 시작 박자표 및 변화로 BPM 맵을 초기화합니다.
        /// </summary>
        /// <param name="initialBPM">
        /// The BPM used until the first change.<br/>
        /// 첫 변화 전까지 사용할 BPM입니다.
        /// </param>
        /// <param name="initialBeatsPerMeasure">
        /// The number of beats in a measure until the first change, which may be fractional.<br/>
        /// 첫 변화 전까지 한 마디에 들어가는 박자 수이며, 소수일 수 있습니다.
        /// </param>
        /// <param name="changes">
        /// The changes in ascending beat order. Beats may be negative. When several changes share a beat, the last one applies from that beat.<br/>
        /// 박자 오름차순의 변화입니다. 박자는 음수일 수 있습니다. 같은 박자에 여러 변화가 있으면 그 박자부터 마지막 변화가 적용됩니다.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when a beat in <paramref name="changes"/> is less than the beat before it.<br/>
        /// <paramref name="changes"/>의 박자가 바로 앞의 박자보다 작은 경우 발생합니다.
        /// </exception>
        public BPMMap(double initialBPM, double initialBeatsPerMeasure, params ReadOnlySpan<BPMChange> changes)
        {
            BPMSegment[] result = new BPMSegment[changes.Length + 1];
            result[0] = new BPMSegment(changes.Length > 0 ? Min(changes[0].beat, 0) : 0, initialBPM, initialBeatsPerMeasure, 0, 0);

            // The segment that contains beat 0.
            BPMSegment origin = result[0];

            for (int i = 0; i < changes.Length; i++)
            {
                (double beat, double bpm, double? beatsPerMeasure) = changes[i];
                BPMSegment previous = result[i];

                if (beat < previous.beat)
                    throw new ArgumentOutOfRangeException(nameof(changes), beat, "BPM changes must be in ascending beat order.");

                result[i + 1] = new BPMSegment(beat, bpm, beatsPerMeasure ?? previous.beatsPerMeasure, BeatToTime(previous, beat), beatsPerMeasure != null ? beat : previous.measureBeat);
                if (beat <= 0)
                    origin = result[i + 1];
            }

            // Times were accumulated from the first segment, so they are shifted to make beat 0 be 0 seconds.
            double originTime = BeatToTime(origin, 0);
            for (int i = 0; i < result.Length; i++)
                result[i] = result[i] with { time = result[i].time - originTime };

            segments = ImmutableCollectionsMarshal.AsImmutableArray(result);
        }

        /// <inheritdoc cref="BPMMap(double, double, ReadOnlySpan{BPMChange})"/>
        public BPMMap(double initialBPM, double initialBeatsPerMeasure, IEnumerable<BPMChange> changes) : this(initialBPM, initialBeatsPerMeasure, changes.ToArray().AsSpan()) { }

        /// <summary>
        /// Converts a beat to time in seconds.<br/>
        /// 박자를 초 단위 시간으로 변환합니다.
        /// </summary>
        /// <param name="beat">
        /// The beat to convert, which may be fractional or negative.<br/>
        /// 소수이거나 음수일 수 있는 변환할 박자입니다.
        /// </param>
        /// <returns>
        /// The time in seconds.<br/>
        /// 초 단위 시간을 반환합니다.
        /// </returns>
        public double BeatToTime(double beat) => BeatToTime(GetSegmentAtBeat(beat), beat);

        static double BeatToTime(BPMSegment segment, double beat) => segment.time + (((beat - segment.beat) * 60) / segment.bpm);

        /// <summary>
        /// Converts time in seconds to a beat.<br/>
        /// 초 단위 시간을 박자로 변환합니다.
        /// </summary>
        /// <param name="time">
        /// The time in seconds to convert, which may be negative.<br/>
        /// 음수일 수 있는 변환할 초 단위 시간입니다.
        /// </param>
        /// <returns>
        /// The fractional beat.<br/>
        /// 소수 박자를 반환합니다.
        /// </returns>
        public double TimeToBeat(double time)
        {
            BPMSegment segment = GetSegmentAtTime(time);
            return segment.beat + (((time - segment.time) * segment.bpm) / 60);
        }

        /// <summary>
        /// Gets the position of a beat from the start of its measure.<br/>
        /// 박자가 속한 마디의 시작부터 센 위치를 가져옵니다.
        /// </summary>
        /// <param name="beat">
        /// The beat to query, which may be fractional or negative.<br/>
        /// 소수이거나 음수일 수 있는 조회할 박자입니다.
        /// </param>
        /// <returns>
        /// The number of beats from the start of the measure, which is <c>0</c> at the start.<br/>
        /// 마디 시작부터의 박자 수를 반환하며, 마디의 시작이면 <c>0</c>입니다.
        /// </returns>
        public double GetBeatInMeasure(double beat)
        {
            BPMSegment segment = GetSegmentAtBeat(beat);
            return (beat - segment.measureBeat).Repeat(segment.beatsPerMeasure);
        }

        /// <summary>
        /// Gets the BPM segment active at a beat.<br/>
        /// 박자에서 활성화된 BPM 구간을 가져옵니다.
        /// </summary>
        /// <param name="beat">
        /// The beat to query.<br/>
        /// 조회할 박자입니다.
        /// </param>
        /// <returns>
        /// The active segment, or the first segment when the beat is before all of them.<br/>
        /// 활성 구간을 반환하며, 모든 구간보다 앞이면 첫 구간을 반환합니다.
        /// </returns>
        public BPMSegment GetSegmentAtBeat(double beat)
        {
            int low = 0;
            int high = segments.Length - 1;
            while (low < high)
            {
                int middle = (low + high + 1) >> 1;
                if (segments[middle].beat <= beat)
                    low = middle;
                else
                    high = middle - 1;
            }

            return segments[low];
        }

        /// <summary>
        /// Gets the BPM segment active at a time.<br/>
        /// 시간에서 활성화된 BPM 구간을 가져옵니다.
        /// </summary>
        /// <param name="time">
        /// The time in seconds to query.<br/>
        /// 조회할 초 단위 시간입니다.
        /// </param>
        /// <returns>
        /// The active segment, or the first segment when the time is before all of them.<br/>
        /// 활성 구간을 반환하며, 모든 구간보다 앞이면 첫 구간을 반환합니다.
        /// </returns>
        public BPMSegment GetSegmentAtTime(double time)
        {
            int low = 0;
            int high = segments.Length - 1;
            while (low < high)
            {
                int middle = (low + high + 1) >> 1;
                if (segments[middle].time <= time)
                    low = middle;
                else
                    high = middle - 1;
            }

            return segments[low];
        }
    }
}
