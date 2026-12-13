#nullable enable
using RuniOS.Sounds;

namespace RuniOS.Rhythm
{
    /// <summary>
    /// Tells the current beat of a song from the playback time of a <see cref="RuniAudioSource"/>.<br/>
    /// <see cref="RuniAudioSource"/>의 재생 시간으로 곡의 현재 박자를 알려줍니다.
    /// </summary>
    /// <remarks>
    /// The clock does not advance time by itself. Playing, pausing, seeking, and the tempo are controlled through <see cref="source"/>.<br/>
    /// 시계는 시간을 직접 진행시키지 않습니다. 재생, 일시 정지, 탐색 및 템포는 <see cref="source"/>로 제어합니다.
    /// </remarks>
    public sealed class RhythmClock
    {
        /// <summary>
        /// Gets or sets the source whose playback time the clock follows.<br/>
        /// 시계가 따라갈 재생 시간을 가진 소스를 가져오거나 설정합니다.
        /// </summary>
        public RuniAudioSource? source { get; set; }

        /// <summary>
        /// Gets or sets the map that converts the time to beats. It can be replaced during playback.<br/>
        /// 시간을 박자로 변환하는 맵을 가져오거나 설정합니다. 재생 중에도 교체할 수 있습니다.
        /// </summary>
        public BPMMap bpmMap { get; set; }

        /// <summary>
        /// Gets or sets the playback time of beat <c>0</c> in seconds.<br/>
        /// 0박자의 재생 시간을 초 단위로 가져오거나 설정합니다.
        /// </summary>
        public double offset { get; set; }

        /// <summary>
        /// Gets the time from beat <c>0</c> in seconds, based on <see cref="RuniAudioSource.time"/>.<br/>
        /// <see cref="RuniAudioSource.time"/>을 기준으로 0박자부터의 시간을 초 단위로 가져옵니다.
        /// </summary>
        public double time => (source != null ? source.time : 0) - offset;

        /// <summary>
        /// Gets the beat at <see cref="time"/>.<br/>
        /// <see cref="time"/>의 박자를 가져옵니다.
        /// </summary>
        public double beat => bpmMap.TimeToBeat(time);

        /// <summary>
        /// Gets the time from beat <c>0</c> in seconds that is being output now, based on <see cref="RuniAudioSource.outputTime"/>.<br/>
        /// <see cref="RuniAudioSource.outputTime"/>을 기준으로 지금 출력되고 있는 0박자부터의 시간을 초 단위로 가져옵니다.
        /// </summary>
        public double outputTime => (source != null ? source.outputTime : 0) - offset;

        /// <summary>
        /// Gets the beat at <see cref="outputTime"/>.<br/>
        /// <see cref="outputTime"/>의 박자를 가져옵니다.
        /// </summary>
        public double outputBeat => bpmMap.TimeToBeat(outputTime);

        /// <summary>
        /// Initializes a clock that follows a source with a BPM map.<br/>
        /// BPM 맵으로 소스를 따라가는 시계를 초기화합니다.
        /// </summary>
        /// <param name="source">
        /// The source whose playback time the clock follows.<br/>
        /// 시계가 따라갈 재생 시간을 가진 소스입니다.
        /// </param>
        /// <param name="bpmMap">
        /// The map that converts the time to beats.<br/>
        /// 시간을 박자로 변환하는 맵입니다.
        /// </param>
        public RhythmClock(RuniAudioSource source, BPMMap bpmMap)
        {
            this.source = source;
            this.bpmMap = bpmMap;
        }
    }
}
