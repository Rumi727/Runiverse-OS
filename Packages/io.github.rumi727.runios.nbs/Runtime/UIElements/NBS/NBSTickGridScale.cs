#nullable enable
using RuniOS.UIElements.Grids;

namespace RuniOS.UIElements.NBS
{
    /// <summary>
    /// Places grid lines on whole NBS ticks like Note Block Studio: every tick, every beat of four ticks, and every bar of <see cref="timeSignature"/> beats.<br/>
    /// Zoomed out further, every <see cref="timeSignature"/> bars make a group, and every <see cref="timeSignature"/> of those groups make a larger one.
    /// <br/><br/>
    /// Note Block Studio처럼 NBS의 정수 틱 위치에 격자선을 배치합니다. 틱마다, 네 틱인 박마다, <see cref="timeSignature"/> 박인 마디마다 선을 둡니다.<br/>
    /// 더 축소하면 <see cref="timeSignature"/> 마디가 한 묶음이 되고, 그 묶음 <see cref="timeSignature"/>개가 다시 더 큰 묶음이 됩니다.
    /// </summary>
    /// <remarks>
    /// The finest step whose lines are at least <see cref="minimumSpacing"/> apart is level 2, the next step is level 1, and the one after it is level 0.<br/>
    /// Labels show the tick on the finest step of a bar or larger whose lines are at least <see cref="minimumLabelSpacing"/> apart.
    /// <br/><br/>
    /// 선 사이가 <see cref="minimumSpacing"/> 이상인 가장 촘촘한 단위가 단계 2, 그다음 단위가 단계 1, 그다음 단위가 단계 0입니다.<br/>
    /// 라벨은 마디 이상의 단위 중 선 사이가 <see cref="minimumLabelSpacing"/> 이상인 가장 촘촘한 단위에 틱 번호를 표시합니다.
    /// </remarks>
    public sealed class NBSTickGridScale : GridScale
    {
        const int ticksPerBeat = 4;

        // Above this many lines in one call, the request is treated as broken input and nothing is drawn.
        const long maximumLineCount = 100_000;

        /// <summary>
        /// Gets or sets the number of beats in a bar, which is also how many lines of one step make the next step past bars. Values below 2 are treated as 2.<br/>
        /// 한 마디의 박 수를 가져오거나 설정합니다. 마디보다 큰 단위에서 한 단위를 이루는 아래 단위의 개수이기도 합니다. 2보다 작은 값은 2로 취급합니다.
        /// </summary>
        public int timeSignature { get; set; } = 4;

        /// <summary>
        /// Gets or sets the smallest pixel distance between drawn lines.<br/>
        /// 그리는 선 사이의 최소 픽셀 거리를 가져오거나 설정합니다.
        /// </summary>
        public double minimumSpacing { get; set; } = 6;

        /// <summary>
        /// Gets or sets the smallest pixel distance between labels. When labels are wider than this, they are spaced further apart so that they do not overlap.<br/>
        /// 라벨 사이의 최소 픽셀 거리를 가져오거나 설정합니다. 라벨이 이보다 넓으면 겹치지 않도록 더 띄웁니다.
        /// </summary>
        public double minimumLabelSpacing { get; set; } = 60;

        /// <inheritdoc/>
        public override void GetLines(GridRange range, double pixelsPerUnit, Func<string, float>? measureLabel, List<GridLine> lines)
        {
            if (!(pixelsPerUnit > 0))
                return;

            int group = Math.Max(2, timeSignature);

            long lineStep = 1;
            while (lineStep * pixelsPerUnit < minimumSpacing)
                lineStep = GetNextStep(lineStep, group);

            long regularStep = GetNextStep(lineStep, group);
            long majorStep = GetNextStep(regularStep, group);

            long labelStep = Math.Max(lineStep, (long)group * ticksPerBeat);
            // The widest label is the last one, which has the largest tick.
            while (labelStep * pixelsPerUnit < minimumLabelSpacing
                || (measureLabel != null && labelStep * pixelsPerUnit < measureLabel(((long)Math.Floor(range.end / labelStep) * labelStep).ToString())))
                labelStep = GetNextStep(labelStep, group);

            double first = Math.Ceiling(Math.Max(0, range.start) / lineStep);
            double last = Math.Floor(range.end / lineStep);
            if (!(last - first < maximumLineCount))
                return;

            for (long i = (long)first; i <= (long)last; i++)
            {
                long tick = i * lineStep;
                int level = tick % majorStep == 0 ? 0 : tick % regularStep == 0 ? 1 : 2;
                lines.Add(new GridLine(tick, level, measureLabel != null && tick % labelStep == 0 ? tick.ToString() : null));
            }
        }

        // Steps go tick, beat, bar, then groups of `group` of the previous step.
        static long GetNextStep(long step, int group) => step < ticksPerBeat ? ticksPerBeat : step * group;

        /// <inheritdoc/>
        public override double Snap(double position, double pixelsPerUnit) => Math.Round(position);
    }
}
