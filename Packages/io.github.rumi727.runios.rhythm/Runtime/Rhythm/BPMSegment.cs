#nullable enable
namespace RuniOS.Rhythm
{
    /// <summary>
    /// Stores a segment of constant BPM and time signature that begins at <paramref name="beat"/>.<br/>
    /// <paramref name="beat"/>에서 시작하는 BPM과 박자표가 일정한 구간을 저장합니다.
    /// </summary>
    /// <param name="beat">
    /// The beat at which the segment begins.<br/>
    /// 구간이 시작하는 박자입니다.
    /// </param>
    /// <param name="bpm">
    /// The BPM of the segment.<br/>
    /// 구간의 BPM입니다.
    /// </param>
    /// <param name="beatsPerMeasure">
    /// The number of beats in a measure.<br/>
    /// 한 마디에 들어가는 박자 수입니다.
    /// </param>
    /// <param name="time">
    /// The time of <paramref name="beat"/> in seconds, where beat <c>0</c> is <c>0</c> seconds.<br/>
    /// 0박자를 0초로 한 <paramref name="beat"/>의 시간(초)입니다.
    /// </param>
    /// <param name="measureBeat">
    /// A beat at which a measure begins, from which the measures of the segment are counted. It may be outside the segment.<br/>
    /// 마디가 시작하는 박자이며, 구간의 마디를 세는 기준입니다. 구간 밖일 수 있습니다.
    /// </param>
    public readonly record struct BPMSegment(double beat, double bpm, double beatsPerMeasure, double time, double measureBeat);
}
