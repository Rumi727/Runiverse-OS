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
        /// Gets the slider below the tracks that shows the visible range of <see cref="axis"/> within <see cref="GridAxis.scrollRange"/>, or within the range of the items of the tracks while it is <see langword="null"/>, as a scroll view fits its content. It is hidden while neither is there.<br/>
        /// Dragging the middle pans the axis, and dragging either end moves only that end of the visible range, which zooms the axis while the other end stays.<br/>
        /// Its limits are that range and do not grow with the view, so while the view is past it, that end is drawn at the edge and the slider shows it as out of range.
        /// <br/><br/>
        /// 트랙 아래에서 <see cref="GridAxis.scrollRange"/> 안에서의 <see cref="axis"/>의 보이는 범위를 보여 주는 슬라이더를 가져옵니다. <see cref="GridAxis.scrollRange"/>가 <see langword="null"/>이면 스크롤 뷰가 내용에 맞추듯 트랙 아이템의 범위를 씁니다. 둘 다 없으면 숨겨집니다.<br/>
        /// 가운데를 끌면 축을 이동하고, 한쪽 끝을 끌면 보이는 범위의 그쪽 끝만 옮기므로 반대쪽 끝을 고정한 채 축을 확대·축소합니다.<br/>
        /// 한계는 그 범위 그대로이고 뷰를 따라 늘어나지 않으므로, 뷰가 그 범위를 벗어나면 그쪽 끝이 가장자리에 그려지고 슬라이더가 범위 밖임을 표시합니다.
        /// </summary>
        public UnclampedMinMaxSlider horizontalRangeSlider { get; }

        UnclampedMinMaxSlider CreateHorizontalRangeSlider()
        {
            UnclampedMinMaxSlider slider = new() { name = "horizontal-range-slider" };
            slider.AddToClassList(horizontalRangeSliderUssClassName);
            slider.style.display = DisplayStyle.None;
            slider.RegisterValueChangedCallback(OnHorizontalRangeChanged);
            return slider;
        }

        void OnHorizontalRangeChanged(ChangeEvent<Vector2> evt)
        {
            Vector2 range = evt.newValue;
            Vector2 previous = evt.previousValue;
            double length = range.y - range.x;

            // The zoom is limited by the axis. When only the low end was dragged, the offset is worked out from the limited zoom so that the high end stays.
            double pixelsPerUnit = (length > 0 ? axis.width / length : double.PositiveInfinity).Clamp(axis.minimumPixelsPerUnit, axis.maximumPixelsPerUnit);
            double offset = !range.x.Approximately(previous.x) && range.y.Approximately(previous.y) ? range.y - (axis.width / pixelsPerUnit) : range.x;
            axis.SetView(offset, pixelsPerUnit);
        }

        // The ranges of the items come from the last refresh of the layers, so this runs after they are refreshed.
        void UpdateHorizontalRangeSlider()
        {
            if ((axis.scrollRange ?? GetItemRange()) is not { } range)
            {
                horizontalRangeSlider.style.display = DisplayStyle.None;
                return;
            }

            horizontalRangeSlider.style.display = DisplayStyle.Flex;

            // The view can go past the range, which the slider shows as out of range instead of growing its limits.
            GridRange visible = axis.GetRange();
            SetRangeSliderWithoutNotify(horizontalRangeSlider, range.start.ClampToFloat(), range.end.ClampToFloat(), new Vector2((float)visible.start, (float)visible.end));
        }

        // The union of the item ranges of the tracks, or null while they have no items. This runs on every refresh, so the tracks are walked by index.
        GridRange? GetItemRange()
        {
            GridRange? result = null;
            for (int i = 0; i < trackContainer.childCount; i++)
            {
                if (trackContainer[i] is not GridTrack track || track.layer.itemRange is not { } range)
                    continue;

                result = result is { } union ? new GridRange(Min(union.start, range.start), Max(union.end, range.end)) : range;
            }

            return result;
        }

        static void SetRangeSliderWithoutNotify(UnclampedMinMaxSlider slider, float low, float high, Vector2 value)
        {
            // A low limit above the high limit throws, so the limit that moves away from the other one is set first.
            if (low > slider.highLimit)
            {
                slider.highLimit = high;
                slider.lowLimit = low;
            }
            else
            {
                slider.lowLimit = low;
                slider.highLimit = high;
            }

            slider.SetValueWithoutNotify(value);
        }
    }
}
