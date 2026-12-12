#nullable enable
using UnityEngine.UIElements;

namespace RuniOS.UIElements.Grids
{
    public partial class GridView
    {
        /// <summary>
        /// Gets or sets how far the tracks are scrolled up, in pixels at a <see cref="verticalScale"/> of <c>1</c>. The tracks are moved up by <c>verticalOffset * verticalScale</c> pixels, so the value stays on the same content while the tracks zoom, as <see cref="GridAxis.offset"/> does horizontally.<br/>
        /// The value is kept between <c>0</c> and the height of <see cref="trackContainer"/> minus the height of <see cref="trackViewport"/>, both divided by <see cref="verticalScale"/>.
        /// <br/><br/>
        /// 트랙이 위로 스크롤된 거리를 <see cref="verticalScale"/>이 <c>1</c>일 때의 픽셀로 가져오거나 설정합니다. 트랙은 <c>verticalOffset * verticalScale</c> 픽셀만큼 위로 옮겨지므로, 가로의 <see cref="GridAxis.offset"/>처럼 트랙을 확대·축소해도 값이 같은 내용을 가리킵니다.<br/>
        /// 값은 <c>0</c>과, <see cref="trackContainer"/>의 높이에서 <see cref="trackViewport"/>의 높이를 빼고 <see cref="verticalScale"/>로 나눈 값 사이로 유지됩니다.
        /// </summary>
        public double verticalOffset
        {
            get => _verticalOffset;
            set => SetVerticalOffset(ClampVerticalOffset(value));
        }
        double _verticalOffset;

        /// <summary>
        /// Occurs when <see cref="verticalOffset"/> changes.<br/>
        /// <see cref="verticalOffset"/>이 바뀌면 발생합니다.
        /// </summary>
        public event Action? verticalOffsetChanged;

        /// <summary>
        /// Gets or sets the vertical zoom of the tracks. Layers that use it, such as <see cref="PlaneGridLayer"/> and <see cref="LaneGridLayer"/>, multiply their heights by it. The default is <c>1</c>.<br/>
        /// The value is kept between <see cref="minimumVerticalScale"/> and <see cref="maximumVerticalScale"/>. Setting it keeps <see cref="verticalOffset"/>, so the content at the top stays; use <see cref="ZoomVertical"/> to keep another point in place.
        /// <br/><br/>
        /// 트랙의 세로 배율을 가져오거나 설정합니다. <see cref="PlaneGridLayer"/>, <see cref="LaneGridLayer"/>처럼 이를 쓰는 레이어는 높이에 이 값을 곱합니다. 기본값은 <c>1</c>입니다.<br/>
        /// 값은 <see cref="minimumVerticalScale"/>과 <see cref="maximumVerticalScale"/> 사이로 유지됩니다. 설정해도 <see cref="verticalOffset"/>은 그대로이므로 맨 위의 내용이 유지되며, 다른 지점을 고정하려면 <see cref="ZoomVertical"/>을 쓰세요.
        /// </summary>
        public double verticalScale
        {
            get => _verticalScale;
            set
            {
                value = Math.Clamp(value, minimumVerticalScale, maximumVerticalScale);
                if (_verticalScale.Approximately(value))
                    return;

                _verticalScale = value;
                ApplyVerticalOffset();
                ScheduleRefresh();
                verticalScaleChanged?.Invoke();
            }
        }
        double _verticalScale = 1;

        /// <summary>
        /// Gets or sets the smallest allowed <see cref="verticalScale"/>, which limits zooming out vertically.<br/>
        /// 허용되는 가장 작은 <see cref="verticalScale"/>을 가져오거나 설정합니다. 세로 축소 한계를 정합니다.
        /// </summary>
        public double minimumVerticalScale { get; set; } = 1e-6;

        /// <summary>
        /// Gets or sets the largest allowed <see cref="verticalScale"/>, which limits zooming in vertically.<br/>
        /// 허용되는 가장 큰 <see cref="verticalScale"/>을 가져오거나 설정합니다. 세로 확대 한계를 정합니다.
        /// </summary>
        public double maximumVerticalScale { get; set; } = 1e6;

        /// <summary>
        /// Occurs when <see cref="verticalScale"/> changes. Use it to resize elements that take their height from the scale, because the grid never sets element heights.<br/>
        /// <see cref="verticalScale"/>이 바뀌면 발생합니다. 그리드는 요소 높이를 정하지 않으므로, 배율에 따라 높이가 정해지는 요소의 크기를 바꿀 때 쓰세요.
        /// </summary>
        public event Action? verticalScaleChanged;

        /// <summary>
        /// Scrolls the tracks by <paramref name="pixels"/> screen pixels. Positive values move the content down, as dragging it down does.<br/>
        /// 트랙을 화면 픽셀 <paramref name="pixels"/>만큼 스크롤합니다. 양수면 내용을 아래로 끄는 것처럼 내용이 아래로 움직입니다.
        /// </summary>
        /// <param name="pixels">
        /// The distance in screen pixels.<br/>
        /// 화면 픽셀 단위의 거리입니다.
        /// </param>
        public void PanVertical(float pixels) => verticalOffset = _verticalOffset - (pixels / _verticalScale);

        /// <summary>
        /// Multiplies <see cref="verticalScale"/> by <paramref name="factor"/> while keeping the content under <paramref name="anchorY"/> in place.<br/>
        /// The tracks get their new heights only on the next layout, so <see cref="verticalOffset"/> is kept within them once they have.
        /// <br/><br/>
        /// <paramref name="anchorY"/> 아래의 내용을 고정한 채 <see cref="verticalScale"/>에 <paramref name="factor"/>를 곱합니다.<br/>
        /// 트랙은 다음 레이아웃에서야 새 높이를 가지므로, <see cref="verticalOffset"/>은 그 뒤에 그 높이 안으로 제한됩니다.
        /// </summary>
        /// <param name="factor">
        /// The zoom factor. Values above <c>1</c> zoom in.<br/>
        /// 확대 배율입니다. <c>1</c>보다 크면 확대합니다.
        /// </param>
        /// <param name="anchorY">
        /// The vertical pixel in <see cref="trackViewport"/> that stays on the same content, usually the pointer.<br/>
        /// <see cref="trackViewport"/> 안에서 같은 내용에 머무는 세로 픽셀이며, 보통 포인터 위치입니다.
        /// </param>
        public void ZoomVertical(double factor, float anchorY)
        {
            double newScale = Math.Clamp(_verticalScale * factor, minimumVerticalScale, maximumVerticalScale);
            double anchor = _verticalOffset + (anchorY / _verticalScale);
            SetVerticalView(anchor - (anchorY / newScale), newScale);
        }

        // Sets the scale, then the offset without limiting it by the current height, which is the height before the zoom.
        // OnTrackGeometryChanged limits it once the tracks have their new heights. Zooming again before that starts from this offset, so an anchor does not drift.
        void SetVerticalView(double offset, double scale)
        {
            verticalScale = scale;
            SetVerticalOffset(Max(0d, offset));
        }

        // The height of the tracks in the unit of verticalOffset, as of the last layout.
        // The layers take their heights from a new scale only on the next refresh and layout, so the pixel height divided by the current scale would be wrong until then.
        // It is NaN before the first layout.
        double contentLength = double.NaN;

        double ClampVerticalOffset(double value)
        {
            // The lengths are NaN before the first layout, which makes the comparison false, so only the low end is kept then.
            double maximum = contentLength - (trackViewport.layout.height / _verticalScale);
            return value > maximum ? Max(0d, maximum) : Max(0d, value);
        }

        void SetVerticalOffset(double value)
        {
            if (_verticalOffset.Approximately(value))
                return;

            _verticalOffset = value;
            ApplyVerticalOffset();

            // Scrolling moves the tracks without changing their geometry, so the layers do not notice it by themselves.
            ScheduleTrackLayersRefresh();
            verticalOffsetChanged?.Invoke();
        }

        void ApplyVerticalOffset() => trackContainer.style.translate = new Translate(0, -(_verticalOffset * _verticalScale).ClampToFloat());

        // The tracks or the space for them changed size, so the offset is limited again and the vertical slider follows.
        void OnTrackGeometryChanged(GeometryChangedEvent evt)
        {
            contentLength = trackContainer.layout.height / _verticalScale;
            if (fitsToContent)
                FitVertically();

            SetVerticalOffset(ClampVerticalOffset(_verticalOffset));
            UpdateVerticalRangeSlider();
        }
    }
}
