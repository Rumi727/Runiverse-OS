#nullable enable
using UnityEngine;
using UnityEngine.UIElements;

namespace RuniOS.UIElements.Grids
{
    public partial class GridView
    {
        /// <summary>
        /// The USS class name of <see cref="horizontalRangeSlider"/>.<br/>
        /// <see cref="horizontalRangeSlider"/>의 USS 클래스 이름입니다.
        /// </summary>
        public const string horizontalRangeSliderUssClassName = ussClassName + "__horizontal-range-slider";

        /// <summary>
        /// Gets the slider below the tracks that shows the visible range of <see cref="axis"/>. It is shown only while <see cref="GridAxis.scrollRange"/> is set.<br/>
        /// Dragging the middle pans the axis, and dragging either end moves only that end of the visible range, which zooms the axis while the other end stays.<br/>
        /// Its limits grow to hold the visible range, so the thumb stays at the edge while the view is past <see cref="GridAxis.scrollRange"/>.
        /// <br/><br/>
        /// 트랙 아래에서 <see cref="axis"/>의 보이는 범위를 보여 주는 슬라이더를 가져옵니다. <see cref="GridAxis.scrollRange"/>가 설정되어 있을 때만 표시됩니다.<br/>
        /// 가운데를 끌면 축을 이동하고, 한쪽 끝을 끌면 보이는 범위의 그쪽 끝만 옮기므로 반대쪽 끝을 고정한 채 축을 확대·축소합니다.<br/>
        /// 한계가 보이는 범위를 포함하도록 늘어나므로, 뷰가 <see cref="GridAxis.scrollRange"/>를 벗어나면 썸이 가장자리에 머뭅니다.
        /// <br/><br/>
        /// The middle is kept at least as wide as the <c>--runios-grid-view-range-slider-minimum-dragger-width</c> custom style property, in pixels, so that it can be dragged however far the axis is zoomed in.<br/>
        /// The slider's track is shortened by that width, and the high end of the visible range is shown that much further right, so the width of the middle still follows the zoom linearly.
        /// <br/><br/>
        /// 축을 얼마나 확대하든 가운데를 끌 수 있도록, 가운데의 폭을 <c>--runios-grid-view-range-slider-minimum-dragger-width</c> 사용자 정의 스타일 속성의 픽셀 값 이상으로 유지합니다.<br/>
        /// 슬라이더의 트랙을 그 폭만큼 줄이고 보이는 범위의 높은 쪽 끝을 그만큼 더 오른쪽에 보여 주므로, 가운데의 폭은 여전히 확대 배율을 선형으로 따릅니다.
        /// </summary>
        public MinMaxSlider horizontalRangeSlider { get; }

        static readonly CustomStyleProperty<float> rangeSliderMinimumDraggerWidthProperty = new("--runios-grid-view-range-slider-minimum-dragger-width");

        float rangeSliderMinimumDraggerWidth;

        MinMaxSlider CreateHorizontalRangeSlider()
        {
            MinMaxSlider slider = new() { name = "horizontal-range-slider" };
            slider.AddToClassList(horizontalRangeSliderUssClassName);
            slider.style.display = DisplayStyle.None;
            slider.RegisterValueChangedCallback(OnHorizontalRangeChanged);
            slider.RegisterCallback<CustomStyleResolvedEvent>(OnHorizontalRangeSliderStyleResolved);

            // The share of the limits taken by the minimum width of the middle depends on the width of the slider.
            slider.RegisterCallback<GeometryChangedEvent>(_ => UpdateHorizontalRangeSlider());
            return slider;
        }

        void OnHorizontalRangeSliderStyleResolved(CustomStyleResolvedEvent evt)
        {
            rangeSliderMinimumDraggerWidth = evt.customStyle.TryGetValue(rangeSliderMinimumDraggerWidthProperty, out float width) ? width : 0;
            UpdateHorizontalRangeSlider();
        }

        /// <summary>
        /// Returns the share of the slider's limits that is added to the length of the middle so that it is at least <see cref="rangeSliderMinimumDraggerWidth"/> wide. It is 0 while the slider is not wider than that.
        /// </summary>
        float GetHorizontalRangeSliderMinimumShare()
        {
            // The width is NaN before the first layout, which makes the comparison false.
            float width = horizontalRangeSlider.contentRect.width;
            return width > rangeSliderMinimumDraggerWidth ? rangeSliderMinimumDraggerWidth / width : 0;
        }

        void OnHorizontalRangeChanged(ChangeEvent<Vector2> evt)
        {
            Vector2 range = evt.newValue;
            Vector2 previous = evt.previousValue;

            // Undoes the mapping of UpdateHorizontalRangeSlider. Each end is mapped on its own, so dragging one end keeps the other.
            MinMaxSlider slider = horizontalRangeSlider;
            double low = slider.lowLimit;
            double share = GetHorizontalRangeSliderMinimumShare();
            double extra = (slider.highLimit - low) * share;
            double scale = 1 - share;
            double start = low + ((range.x - low) / scale);
            double end = low + ((range.y - low - extra) / scale);
            double length = end - start;

            // The zoom is limited by the axis. When only the low end was dragged, the offset is worked out from the limited zoom so that the high end stays.
            double pixelsPerUnit = (length > 0 ? axis.width / length : double.PositiveInfinity).Clamp(axis.minimumPixelsPerUnit, axis.maximumPixelsPerUnit);
            double offset = !range.x.Approximately(previous.x) && range.y.Approximately(previous.y) ? end - (axis.width / pixelsPerUnit) : start;
            axis.SetView(offset, pixelsPerUnit);
        }

        void UpdateHorizontalRangeSlider()
        {
            if (axis.scrollRange is not { } range)
            {
                horizontalRangeSlider.style.display = DisplayStyle.None;
                return;
            }

            horizontalRangeSlider.style.display = DisplayStyle.Flex;

            GridRange visible = axis.GetRange();
            float low = Min(range.start, visible.start).ClampToFloat();
            float high = Max(range.end, visible.end).ClampToFloat();

            // The track is shortened by the minimum length of the middle and the high end is shown that much further, so the middle never gets narrower than that length.
            // The length of the middle stays linear in the length of the visible range, so the zoom can still be read from it.
            double share = GetHorizontalRangeSliderMinimumShare();
            double extra = ((double)high - low) * share;
            double scale = 1 - share;
            float start = (low + ((visible.start - low) * scale)).ClampToFloat();
            float end = (low + extra + ((visible.end - low) * scale)).ClampToFloat();

            // Setting a limit clamps the value and reports it as changed, which would move the axis, and a low limit above the high limit throws.
            // The limits are widened first, then the value is set, then the limits are narrowed around it.
            MinMaxSlider slider = horizontalRangeSlider;
            slider.highLimit = Max(slider.highLimit, high);
            slider.lowLimit = Min(slider.lowLimit, low);
            slider.SetValueWithoutNotify(new Vector2(start, end));
            slider.lowLimit = low;
            slider.highLimit = high;
        }
    }
}
