#nullable enable
namespace RuniOS.Rhythm
{
    /// <summary>
    /// Stores a constant-BPM segment that begins at <paramref name="beat"/>.<br/>
    /// <paramref name="beat"/>에서 시작하는 일정한 BPM 구간을 저장합니다.
    /// </summary>
    /// <param name="beat">
    /// The beat at which the BPM takes effect.<br/>
    /// BPM이 적용되기 시작하는 박자입니다.
    /// </param>
    /// <param name="bpm">
    /// The BPM of the segment.<br/>
    /// 구간의 BPM입니다.
    /// </param>
    /// <param name="time">
    /// The time of <paramref name="beat"/> in seconds, where beat <c>0</c> is <c>0</c> seconds.<br/>
    /// 0박자를 0초로 한 <paramref name="beat"/>의 시간(초)입니다.
    /// </param>
    public readonly record struct BPMSegment(double beat, double bpm, double time);
}
