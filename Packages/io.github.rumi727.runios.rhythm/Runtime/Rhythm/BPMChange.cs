#nullable enable
namespace RuniOS.Rhythm
{
    /// <summary>
    /// Stores a change of BPM at <paramref name="beat"/>.<br/>
    /// <paramref name="beat"/>에서 일어나는 BPM 변화를 저장합니다.
    /// </summary>
    /// <param name="beat">
    /// The beat at which the BPM takes effect, which may be negative.<br/>
    /// BPM이 적용되기 시작하는 박자이며, 음수일 수 있습니다.
    /// </param>
    /// <param name="bpm">
    /// The BPM that applies from <paramref name="beat"/>.<br/>
    /// <paramref name="beat"/>부터 적용되는 BPM입니다.
    /// </param>
    public record struct BPMChange(double beat, double bpm);
}
