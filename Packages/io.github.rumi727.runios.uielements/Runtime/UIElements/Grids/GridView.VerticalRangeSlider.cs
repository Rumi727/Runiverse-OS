#nullable enable
using UnityEngine;
using UnityEngine.UIElements;

namespace RuniOS.UIElements.Grids
{
    public partial class GridView
    {
        /// <summary>
        /// The USS class name of <see cref="verticalRangeSlider"/>.<br/>
        /// <see cref="verticalRangeSlider"/>의 USS 클래스 이름입니다.
        /// </summary>
        public const string verticalRangeSliderUssClassName = ussClassName + "__vertical-range-slider";

        /// <summary>
        /// Gets the slider right of the tracks that shows which part of the tracks is visible. <see cref="verticalRangeSliderVisibility"/> decides when it is shown.<br/>
        /// Dragging the middle scrolls the tracks, and dragging either end moves only that end of the visible part, which zooms the tracks vertically with <see cref="ZoomVertical"/> while the other end stays.<br/>
        /// Its values are in the unit of <see cref="verticalOffset"/>, so they stay put while the tracks zoom. Its high limit grows to hold the visible part, so the thumb stays at the edge while the tracks are shorter than <see cref="trackViewport"/>.
        /// <br/><br/>
        /// 트랙 오른쪽에서 트랙의 어느 부분이 보이는지 보여 주는 슬라이더를 가져옵니다. 표시 여부는 <see cref="verticalRangeSliderVisibility"/>가 정합니다.<br/>
        /// 가운데를 끌면 트랙을 스크롤하고, 한쪽 끝을 끌면 보이는 부분의 그쪽 끝만 옮기므로 반대쪽 끝을 고정한 채 <see cref="ZoomVertical"/>로 트랙을 세로 확대·축소합니다.<br/>
        /// 값은 <see cref="verticalOffset"/>과 같은 단위이므로 트랙을 확대·축소해도 그대로 있습니다. 높은 한계가 보이는 부분을 포함하도록 늘어나므로, 트랙이 <see cref="trackViewport"/>보다 짧으면 썸이 가장자리에 머뭅니다.
        /// </summary>
        public UnclampedMinMaxSlider verticalRangeSlider { get; }

        /// <summary>
        /// Gets or sets when <see cref="verticalRangeSlider"/> is shown. The default is <see cref="ScrollerVisibility.AlwaysVisible"/>; <see cref="ScrollerVisibility.Auto"/> shows it only while the tracks are taller than <see cref="trackViewport"/>.<br/>
        /// <see cref="verticalRangeSlider"/>를 언제 표시할지 가져오거나 설정합니다. 기본값은 <see cref="ScrollerVisibility.AlwaysVisible"/>이며, <see cref="ScrollerVisibility.Auto"/>는 트랙이 <see cref="trackViewport"/>보다 높을 때만 표시합니다.
        /// </summary>
        [UxmlAttribute]
        public ScrollerVisibility verticalRangeSliderVisibility
        {
            get => _verticalRangeSliderVisibility;
            set
            {
                _verticalRangeSliderVisibility = value;
                UpdateVerticalRangeSlider();
            }
        }
        ScrollerVisibility _verticalRangeSliderVisibility = ScrollerVisibility.AlwaysVisible;

        UnclampedMinMaxSlider CreateVerticalRangeSlider()
        {
            UnclampedMinMaxSlider slider = new(null, direction: SliderDirection.Vertical) { name = "vertical-range-slider" };
            slider.AddToClassList(verticalRangeSliderUssClassName);
            slider.style.display = DisplayStyle.None;
            slider.RegisterValueChangedCallback(OnVerticalRangeChanged);

            // Showing or hiding it changes the width left for the horizontal range slider.
            slider.RegisterCallback<GeometryChangedEvent>(_ => UpdateLayout());
            return slider;
        }

        void OnVerticalRangeChanged(ChangeEvent<Vector2> evt)
        {
            Vector2 range = evt.newValue;
            Vector2 previous = evt.previousValue;
            bool lowMoved = !range.x.Approximately(previous.x);
            bool highMoved = !range.y.Approximately(previous.y);

            // Dragging the middle only scrolls. The zoom is not worked out from the length, which the float values would change a little on every move.
            if (lowMoved && highMoved)
            {
                verticalOffset = range.x;
                return;
            }

            // The zoom is limited by the grid. When only the low end was dragged, the offset is worked out from the limited zoom so that the high end stays.
            float viewportHeight = trackViewport.layout.height;
            double length = range.y - range.x;
            double scale = (length > 0 ? viewportHeight / length : double.PositiveInfinity).Clamp(minimumVerticalScale, maximumVerticalScale);
            double offset = lowMoved ? range.y - (viewportHeight / scale) : range.x;
            SetVerticalView(offset, scale);
        }

        void UpdateVerticalRangeSlider()
        {
            // Everything is compared in the unit of verticalOffset, with the length of the tracks from the last layout, so a scale that the tracks have not been laid out with yet does not move the limits.
            // The lengths are NaN before the first layout, which makes the comparison false.
            double viewportLength = trackViewport.layout.height / _verticalScale;
            ScrollerVisibility visibility = _verticalRangeSliderVisibility;
            bool visible = visibility == ScrollerVisibility.AlwaysVisible || (visibility == ScrollerVisibility.Auto && contentLength > viewportLength);

            verticalRangeSlider.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible || double.IsNaN(contentLength) || double.IsNaN(viewportLength))
                return;

            // The values are in the unit of verticalOffset, so they stay put while the tracks zoom, as the axis units do for the horizontal slider.
            double start = _verticalOffset;
            double end = start + viewportLength;
            float high = Max(contentLength, end).ClampToFloat();
            SetRangeSliderWithoutNotify(verticalRangeSlider, 0, high, new Vector2(start.ClampToFloat(), end.ClampToFloat()));
        }
    }
}
