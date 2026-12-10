#nullable enable
namespace RuniOS.UIElements.Grids
{
    /// <summary>
    /// A scale with evenly spaced lines in steps of <see cref="unit"/> times a power of <see cref="groupSize"/>.<br/>
    /// Every <see cref="groupSize"/> lines of one step make one line of the next step, so zooming out keeps the same weak-to-strong structure.
    /// <br/><br/>
    /// <see cref="unit"/>에 <see cref="groupSize"/>의 거듭제곱을 곱한 간격으로 같은 간격의 선을 두는 스케일입니다.<br/>
    /// 한 단위의 선 <see cref="groupSize"/>개가 다음 단위의 선 하나가 되므로, 축소해도 약한 선부터 강한 선까지의 구조가 유지됩니다.
    /// </summary>
    /// <remarks>
    /// The finest step whose lines are at least <see cref="minimumSpacing"/> apart is level 2, the next step is level 1, and the one after it is level 0.<br/>
    /// Example: with an axis in NBS ticks, <c>unit = 1</c> and <c>groupSize = 4</c> shows ticks, beats, and bars of four beats.
    /// <br/><br/>
    /// 선 사이가 <see cref="minimumSpacing"/> 이상인 가장 촘촘한 단위가 단계 2, 그다음 단위가 단계 1, 그다음 단위가 단계 0입니다.<br/>
    /// 예: 축 단위가 NBS 틱이면 <c>unit = 1</c>, <c>groupSize = 4</c>로 틱, 박, 네 박인 마디를 표시합니다.
    /// </remarks>
    public class LinearGridScale : GridScale
    {
        // Above this many lines in one call, the request is treated as broken input and nothing is drawn.
        const long maximumLineCount = 100_000;

        /// <summary>
        /// Gets or sets how many axis units one step of this scale is. Labels count in steps.<br/>
        /// 이 스케일의 한 칸이 축 단위 몇 개인지 가져오거나 설정합니다. 라벨은 칸 수를 셉니다.
        /// </summary>
        public double unit { get; set; } = 1;

        /// <summary>
        /// Gets or sets the axis position of step zero.<br/>
        /// 0번째 칸의 축 위치를 가져오거나 설정합니다.
        /// </summary>
        public double origin { get; set; }

        /// <summary>
        /// Gets or sets how many lines of one step make one line of the next step. Values below 2 are treated as 2.<br/>
        /// 한 단위의 선 몇 개가 다음 단위의 선 하나가 되는지 가져오거나 설정합니다. 2보다 작은 값은 2로 취급합니다.
        /// </summary>
        public int groupSize { get; set; } = 4;

        /// <summary>
        /// Gets or sets the smallest pixel distance between drawn lines.<br/>
        /// 그리는 선 사이의 최소 픽셀 거리를 가져오거나 설정합니다.
        /// </summary>
        public double minimumSpacing { get; set; } = 8;

        /// <summary>
        /// Gets or sets the smallest pixel distance between labels. When labels are wider than this, they are spaced further apart so that they do not overlap.<br/>
        /// 라벨 사이의 최소 픽셀 거리를 가져오거나 설정합니다. 라벨이 이보다 넓으면 겹치지 않도록 더 띄웁니다.
        /// </summary>
        public double minimumLabelSpacing { get; set; } = 55;

        /// <summary>
        /// Gets or sets a function that turns a step count into label text. When <see langword="null"/>, the count is written with up to three decimals.<br/>
        /// 칸 수를 라벨 글자로 바꾸는 함수를 가져오거나 설정합니다. <see langword="null"/>이면 소수 셋째 자리까지 씁니다.
        /// </summary>
        public Func<double, string>? labelFormatter { get; set; }

        /// <summary>
        /// Gets the axis distance between the finest lines drawn at <paramref name="pixelsPerUnit"/>, which is also the snapping distance.<br/>
        /// <paramref name="pixelsPerUnit"/>에서 그려지는 가장 촘촘한 선 사이의 축 거리를 가져옵니다. 맞춤 간격이기도 합니다.
        /// </summary>
        /// <param name="pixelsPerUnit">
        /// How many pixels one axis unit takes.<br/>
        /// 축 1단위가 차지하는 픽셀 수입니다.
        /// </param>
        /// <returns>
        /// <see cref="unit"/> multiplied by a power of <see cref="groupSize"/>.<br/>
        /// <see cref="unit"/>에 <see cref="groupSize"/>의 거듭제곱을 곱한 값을 반환합니다.
        /// </returns>
        public double GetStep(double pixelsPerUnit) => unit * Math.Pow(Math.Max(2, groupSize), GetExponent(minimumSpacing, pixelsPerUnit));

        // The smallest power of groupSize whose step is at least `spacing` pixels.
        double GetExponent(double spacing, double pixelsPerUnit) => Math.Ceiling(Math.Log(spacing / (unit * pixelsPerUnit), Math.Max(2, groupSize)));

        /// <inheritdoc/>
        public override void GetLines(GridRange range, double pixelsPerUnit, Func<string, float>? measureLabel, List<GridLine> lines)
        {
            int group = Math.Max(2, groupSize);
            double exponent = GetExponent(minimumSpacing, pixelsPerUnit);
            double labelExponent = GetExponent(minimumLabelSpacing, pixelsPerUnit);
            if (!double.IsFinite(exponent) || !double.IsFinite(labelExponent))
                return;

            double step = unit * Math.Pow(group, exponent);
            if (!double.IsFinite(step) || step <= 0)
                return;

            double first = Math.Ceiling((range.start - origin) / step);
            double last = Math.Floor((range.end - origin) / step);
            if (!(last - first < maximumLineCount))
                return;

            // Labels go on every `labelEvery`-th line, a power of groupSize.
            long labelEvery = 1;
            for (double e = exponent; e < labelExponent && labelEvery <= maximumLineCount; e++)
                labelEvery *= group;

            // Long labels need more room than minimumLabelSpacing. The widest labels are at the ends of the range, where the numbers are largest.
            while (measureLabel != null && labelEvery <= maximumLineCount)
            {
                double labelPixels = step * labelEvery * pixelsPerUnit;
                double firstLabel = origin + (Math.Ceiling(first / labelEvery) * labelEvery * step);
                double lastLabel = origin + (Math.Floor(last / labelEvery) * labelEvery * step);
                if (labelPixels >= measureLabel(GetLabel(firstLabel)) && labelPixels >= measureLabel(GetLabel(lastLabel)))
                    break;

                labelEvery *= group;
            }

            long regularEvery = group;
            long majorEvery = (long)group * group;
            for (long i = (long)first; i <= (long)last; i++)
            {
                double position = origin + (i * step);
                int level = i % majorEvery == 0 ? 0 : i % regularEvery == 0 ? 1 : 2;
                lines.Add(new GridLine(position, level, measureLabel != null && i % labelEvery == 0 ? GetLabel(position) : null));
            }
        }

        string GetLabel(double position)
        {
            double steps = (position - origin) / unit;
            return labelFormatter?.Invoke(steps) ?? steps.ToString("0.###");
        }

        /// <summary>
        /// Rounds <paramref name="position"/> to the nearest of the finest lines drawn at <paramref name="pixelsPerUnit"/>.<br/>
        /// <paramref name="position"/>을 <paramref name="pixelsPerUnit"/>에서 그려지는 가장 촘촘한 선 중 가장 가까운 선으로 반올림합니다.
        /// </summary>
        /// <inheritdoc/>
        public override double Snap(double position, double pixelsPerUnit)
        {
            double step = GetStep(pixelsPerUnit);
            if (!double.IsFinite(step) || step <= 0)
                return position;

            return origin + (Math.Round((position - origin) / step) * step);
        }
    }
}
