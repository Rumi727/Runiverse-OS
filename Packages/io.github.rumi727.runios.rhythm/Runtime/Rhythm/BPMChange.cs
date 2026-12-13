#nullable enable
namespace RuniOS.Rhythm
{
    /// <summary>
    /// Stores a change of BPM and time signature at <paramref name="beat"/>.<br/>
    /// <paramref name="beat"/>에서 일어나는 BPM과 박자표 변화를 저장합니다.
    /// </summary>
    /// <param name="beat">
    /// The beat at which the change takes effect, which may be negative.<br/>
    /// 변화가 적용되기 시작하는 박자이며, 음수일 수 있습니다.
    /// </param>
    /// <param name="bpm">
    /// The BPM that applies from <paramref name="beat"/>.<br/>
    /// <paramref name="beat"/>부터 적용되는 BPM입니다.
    /// </param>
    /// <param name="beatsPerMeasure">
    /// The number of beats in a measure from <paramref name="beat"/>, which may be fractional, such as <c>3.5</c> for 7/8.<br/>
    /// A value begins a new measure at <paramref name="beat"/> even when it is the same as before. <see langword="null"/> changes only the BPM and continues the current measure.
    /// <br/><br/>
    /// <paramref name="beat"/>부터 한 마디에 들어가는 박자 수이며, 7/8박자의 <c>3.5</c>처럼 소수일 수 있습니다.<br/>
    /// 값이 있으면 앞과 같은 값이어도 <paramref name="beat"/>에서 마디를 새로 시작합니다. <see langword="null"/>이면 BPM만 바꾸고 현재 마디를 이어갑니다.
    /// </param>
    public record struct BPMChange(double beat, double bpm, double? beatsPerMeasure);
}
