#nullable enable
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace RuniOS.UIElements.Grids
{
    /// <summary>
    /// A ruler at the top of a <see cref="GridView"/> that shows the lines and labels of one <see cref="GridScale"/>.<br/>
    /// Several rulers can show a main unit and sub units at the same time.
    /// <br/><br/>
    /// <see cref="GridView"/> 위쪽에서 <see cref="GridScale"/> 하나의 선과 라벨을 보여 주는 눈금자입니다.<br/>
    /// 눈금자를 여러 개 두면 메인 단위와 서브 단위를 함께 보여 줄 수 있습니다.
    /// </summary>
    /// <remarks>
    /// Level-0 lines go from top to bottom, level-1 lines cover half of the height, and level-2 lines cover a quarter.<br/>
    /// Labels are <see cref="TextElement"/>s with <see cref="labelUssClassName"/>, placed at the left edge of their line. Their horizontal padding is the room kept between neighboring labels.
    /// <br/><br/>
    /// 0단계 선은 위에서 아래까지, 1단계 선은 높이의 절반, 2단계 선은 4분의 1을 차지합니다.<br/>
    /// 라벨은 <see cref="labelUssClassName"/>이 붙은 <see cref="TextElement"/>이며, 자기 선 위치에 왼쪽 끝을 맞춥니다. 라벨의 가로 패딩이 이웃한 라벨 사이에 남기는 여백입니다.
    /// </remarks>
    public class GridRuler : VisualElement
    {
        /// <summary>
        /// The USS class name of rulers.<br/>
        /// 눈금자의 USS 클래스 이름입니다.
        /// </summary>
        public const string ussClassName = "runios-grid-ruler";

        /// <summary>
        /// The USS class name of the labels of rulers.<br/>
        /// 눈금자 라벨의 USS 클래스 이름입니다.
        /// </summary>
        public const string labelUssClassName = ussClassName + "__label";

        static readonly CustomStyleProperty<Color> lineColorProperty = new("--runios-grid-ruler-line-color");

        readonly List<GridLine> lines = [];
        readonly List<(Rect rect, Color color)> rects = [];

        // Label elements are reused across refreshes; the ones past the labels in use are hidden. There is always at least one, which also measures labels for the scale.
        readonly List<TextElement> labels = [];
        readonly Func<string, float> measureLabel;

        Color lineColor = new(0.5f, 0.5f, 0.5f, 0.8f);
        GridView? view;

        // The widest label room measured in the last refresh. A label sticks out right of its line, so lines this far left of the view are still asked for to keep their labels from vanishing while partly visible.
        float labelRoom;
        float measuredLabelRoom;

        /// <summary>
        /// Initializes a ruler that shows <paramref name="scale"/>.<br/>
        /// <paramref name="scale"/>을 보여 주는 눈금자를 초기화합니다.
        /// </summary>
        /// <param name="scale">
        /// The scale to show.<br/>
        /// 보여 줄 스케일입니다.
        /// </param>
        public GridRuler(GridScale scale)
        {
            this.scale = scale;
            AddToClassList(ussClassName);

            measureLabel = MeasureLabel;
            AddLabel();

            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                view = GetFirstAncestorOfType<GridView>();
                Refresh();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => view = null);
            RegisterCallback<CustomStyleResolvedEvent>(evt =>
            {
                if (evt.customStyle.TryGetValue(lineColorProperty, out Color color))
                    lineColor = color;

                // The font of the labels may have changed with the style, so the labels are measured and placed again.
                Refresh();
            });
        }

        /// <summary>
        /// Gets or sets the scale shown by the ruler.<br/>
        /// 눈금자가 보여 주는 스케일을 가져오거나 설정합니다.
        /// </summary>
        public GridScale scale
        {
            get;
            set
            {
                field = value;
                Refresh();
            }
        }

        /// <summary>
        /// Gets the lines and labels of <see cref="scale"/> for the current axis again and places the labels. <see cref="GridView"/> calls this whenever the whole grid is refreshed.<br/>
        /// 현재 축에 맞는 <see cref="scale"/>의 선과 라벨을 다시 가져와 라벨을 배치합니다. <see cref="GridView"/>가 그리드 전체를 갱신할 때마다 호출합니다.
        /// </summary>
        public void Refresh()
        {
            lines.Clear();
            MarkDirtyRepaint();

            if (view == null)
            {
                HideLabelsFrom(0);
                return;
            }

            GridAxis axis = view.axis;
            GridRange range = axis.GetRange();
            range = new GridRange(range.start - (labelRoom / axis.pixelsPerUnit), range.end);

            measuredLabelRoom = 0;
            scale.GetLines(range, axis.pixelsPerUnit, measureLabel, lines);
            labelRoom = measuredLabelRoom;

            int labelCount = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                GridLine line = lines[i];
                if (string.IsNullOrEmpty(line.label))
                    continue;

                TextElement label = labelCount < labels.Count ? labels[labelCount] : AddLabel();
                label.text = line.label;
                label.style.translate = new Translate(MathF.Round(axis.ToPixel(line.position)), 0);
                label.style.display = DisplayStyle.Flex;
                labelCount++;
            }

            HideLabelsFrom(labelCount);
        }

        TextElement AddLabel()
        {
            TextElement label = new() { pickingMode = PickingMode.Ignore };
            label.AddToClassList(labelUssClassName);
            labels.Add(label);
            Add(label);
            return label;
        }

        void HideLabelsFrom(int index)
        {
            for (int i = index; i < labels.Count; i++)
                labels[i].style.display = DisplayStyle.None;
        }

        // All labels share one class, so the first one measures for all of them.
        float MeasureLabel(string text)
        {
            TextElement label = labels[0];
            IResolvedStyle labelStyle = label.resolvedStyle;
            float room = labelStyle.paddingLeft + label.MeasureTextSize(text, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined).x + labelStyle.paddingRight;
            measuredLabelRoom = Max(measuredLabelRoom, room);
            return room;
        }

        void OnGenerateVisualContent(MeshGenerationContext context)
        {
            if (view == null)
                return;

            GridAxis axis = view.axis;
            float height = contentRect.height;

            rects.Clear();
            for (int i = 0; i < lines.Count; i++)
            {
                GridLine line = lines[i];
                float lineHeight = line.level switch
                {
                    <= 0 => height,
                    1 => height * 0.5f,
                    _ => height * 0.25f
                };

                float x = MathF.Round(axis.ToPixel(line.position));
                rects.Add((new Rect(x, height - lineHeight, 1, lineHeight), lineColor));
            }

            context.DrawRects(CollectionsMarshal.AsSpan(rects));
        }
    }
}
