#nullable enable
using UnityEngine;
using UnityEngine.UIElements;

namespace RuniOS.UIElements
{
    /// <summary>
    /// A slider that selects a range between <see cref="lowLimit"/> and <see cref="highLimit"/>, laid out horizontally or vertically by <see cref="direction"/>.<br/>
    /// Dragging the middle moves the range, and dragging either thumb moves only that end. Pressing outside the range moves the nearer end there and keeps dragging it.
    /// <br/><br/>
    /// <see cref="lowLimit"/>와 <see cref="highLimit"/> 사이의 범위를 고르는 슬라이더이며, <see cref="direction"/>에 따라 가로나 세로로 배치됩니다.<br/>
    /// 가운데를 끌면 범위를 옮기고, 한쪽 썸을 끌면 그쪽 끝만 옮깁니다. 범위 밖을 누르면 가까운 끝을 그곳으로 옮기고 이어서 끕니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The values are not limited to <see cref="lowLimit"/> and <see cref="highLimit"/>; an end outside them is drawn at the nearer limit, and <see cref="outOfLowUssClassName"/> or <see cref="outOfHighUssClassName"/> is added so that USS can show it. Only dragging keeps the ends within the limits. To keep the values themselves from going past a bound, set <see cref="logicalLowLimit"/> or <see cref="logicalHighLimit"/>.<br/>
    /// The margins of the thumbs along the slider are kept, so the thumbs can be spaced from the middle with USS.<br/>
    /// The middle is kept at least as long as the <c>--runios-unclamped-min-max-slider-minimum-dragger-length</c> custom style property, in pixels. The track is shortened by that length and the high end is shown that much further, so the length of the middle still follows the length of the range linearly.<br/>
    /// While vertical, the low limit is at the top.
    /// </para>
    /// <br/><br/>
    /// <para>
    /// 값은 <see cref="lowLimit"/>와 <see cref="highLimit"/>로 제한되지 않습니다. 그 밖에 있는 끝은 가까운 한계에 그려지고, USS로 보여 줄 수 있도록 <see cref="outOfLowUssClassName"/>이나 <see cref="outOfHighUssClassName"/>이 추가됩니다. 끌 때만 끝을 한계 안으로 유지합니다. 값 자체가 어떤 경계를 넘지 않게 하려면 <see cref="logicalLowLimit"/>나 <see cref="logicalHighLimit"/>를 설정하세요.<br/>
    /// 슬라이더 방향의 썸 여백이 유지되므로, USS로 썸과 가운데 사이를 띄울 수 있습니다.<br/>
    /// 가운데의 길이를 <c>--runios-unclamped-min-max-slider-minimum-dragger-length</c> 사용자 정의 스타일 속성의 픽셀 값 이상으로 유지합니다. 트랙을 그 길이만큼 줄이고 높은 쪽 끝을 그만큼 더 뒤에 보여 주므로, 가운데의 길이는 여전히 범위의 길이를 선형으로 따릅니다.<br/>
    /// 세로일 때는 낮은 한계가 위쪽입니다.
    /// </para>
    /// </remarks>
    [UxmlElement(visibility = LibraryVisibility.Visible)]
    public partial class UnclampedMinMaxSlider : BaseField<Vector2>
    {
        /// <summary>
        /// The USS class name of min-max sliders.<br/>
        /// 최소·최대 슬라이더의 USS 클래스 이름입니다.
        /// </summary>
        public new const string ussClassName = "runios-unclamped-min-max-slider";

        /// <summary>
        /// The USS class name of the label.<br/>
        /// 라벨의 USS 클래스 이름입니다.
        /// </summary>
        public new const string labelUssClassName = ussClassName + "__label";

        /// <summary>
        /// The USS class name of the input element that holds the tracker and the dragger.<br/>
        /// 트래커와 드래거를 담는 입력 요소의 USS 클래스 이름입니다.
        /// </summary>
        public new const string inputUssClassName = ussClassName + "__input";

        /// <summary>
        /// The USS class name of the tracker that spans the whole slider.<br/>
        /// 슬라이더 전체에 걸친 트래커의 USS 클래스 이름입니다.
        /// </summary>
        public const string trackerUssClassName = ussClassName + "__tracker";

        /// <summary>
        /// The USS class name of the dragger, the middle that shows the range.<br/>
        /// 범위를 보여 주는 가운데 부분인 드래거의 USS 클래스 이름입니다.
        /// </summary>
        public const string draggerUssClassName = ussClassName + "__dragger";

        /// <summary>
        /// The USS class name of the thumb at the low end.<br/>
        /// 낮은 쪽 끝 썸의 USS 클래스 이름입니다.
        /// </summary>
        public const string minThumbUssClassName = ussClassName + "__min-thumb";

        /// <summary>
        /// The USS class name of the thumb at the high end.<br/>
        /// 높은 쪽 끝 썸의 USS 클래스 이름입니다.
        /// </summary>
        public const string maxThumbUssClassName = ussClassName + "__max-thumb";

        /// <summary>
        /// The USS class name added to the slider while <see cref="direction"/> is <see cref="SliderDirection.Horizontal"/>.<br/>
        /// <see cref="direction"/>이 <see cref="SliderDirection.Horizontal"/>인 동안 슬라이더에 추가되는 USS 클래스 이름입니다.
        /// </summary>
        public const string horizontalUssClassName = ussClassName + "--horizontal";

        /// <summary>
        /// The USS class name added to the slider while <see cref="direction"/> is <see cref="SliderDirection.Vertical"/>.<br/>
        /// <see cref="direction"/>이 <see cref="SliderDirection.Vertical"/>인 동안 슬라이더에 추가되는 USS 클래스 이름입니다.
        /// </summary>
        public const string verticalUssClassName = ussClassName + "--vertical";

        /// <summary>
        /// The USS class name added to the parts being dragged: a thumb while its end is dragged, and both thumbs and the dragger while the middle is dragged.<br/>
        /// 끌리고 있는 부분에 추가되는 USS 클래스 이름입니다. 한쪽 끝을 끌면 그 썸에, 가운데를 끌면 두 썸과 드래거에 추가됩니다.
        /// </summary>
        public const string activeUssClassName = ussClassName + "--active";

        /// <summary>
        /// The USS class name added to the slider while either end of the range is outside the limits.<br/>
        /// 범위의 어느 한쪽 끝이라도 한계 밖에 있는 동안 슬라이더에 추가되는 USS 클래스 이름입니다.
        /// </summary>
        public const string outOfRangeUssClassName = ussClassName + "--out-of-range";

        /// <summary>
        /// The USS class name added to the slider while <see cref="minValue"/> is less than <see cref="lowLimit"/>.<br/>
        /// <see cref="minValue"/>가 <see cref="lowLimit"/>보다 작은 동안 슬라이더에 추가되는 USS 클래스 이름입니다.
        /// </summary>
        public const string outOfLowUssClassName = ussClassName + "--out-of-low";

        /// <summary>
        /// The USS class name added to the slider while <see cref="maxValue"/> is greater than <see cref="highLimit"/>.<br/>
        /// <see cref="maxValue"/>가 <see cref="highLimit"/>보다 큰 동안 슬라이더에 추가되는 USS 클래스 이름입니다.
        /// </summary>
        public const string outOfHighUssClassName = ussClassName + "--out-of-high";

        const float defaultHighValue = 10;

        static readonly CustomStyleProperty<float> minimumDraggerLengthProperty = new("--runios-unclamped-min-max-slider-minimum-dragger-length");

        const int dragNone = 0;
        const int dragMin = 1;
        const int dragMax = 2;
        const int dragMiddle = 3;

        readonly VisualElement input;
        readonly VisualElement dragger;
        readonly VisualElement minThumb;
        readonly VisualElement maxThumb;

        float minimumDraggerLength;

        int dragTarget = dragNone;
        int pointerId = -1;
        float dragStartPosition;
        Vector2 dragStartValue;

        /// <summary>
        /// Initializes a horizontal slider without a label.<br/>
        /// 라벨이 없는 가로 슬라이더를 초기화합니다.
        /// </summary>
        public UnclampedMinMaxSlider() : this(null) { }

        /// <summary>
        /// Initializes a slider.<br/>
        /// 슬라이더를 초기화합니다.
        /// </summary>
        /// <param name="label">
        /// The label, or <see langword="null"/> for none.<br/>
        /// 라벨이며, 없으면 <see langword="null"/>입니다.
        /// </param>
        /// <param name="minValue">
        /// The low end of the range.<br/>
        /// 범위의 낮은 쪽 끝입니다.
        /// </param>
        /// <param name="maxValue">
        /// The high end of the range.<br/>
        /// 범위의 높은 쪽 끝입니다.
        /// </param>
        /// <param name="lowLimit">
        /// The lowest value the range can reach.<br/>
        /// 범위가 닿을 수 있는 가장 낮은 값입니다.
        /// </param>
        /// <param name="highLimit">
        /// The highest value the range can reach.<br/>
        /// 범위가 닿을 수 있는 가장 높은 값입니다.
        /// </param>
        /// <param name="direction">
        /// The direction of the slider.<br/>
        /// 슬라이더의 방향입니다.
        /// </param>
        public UnclampedMinMaxSlider(string? label, float minValue = 0, float maxValue = defaultHighValue, float lowLimit = 0, float highLimit = defaultHighValue, SliderDirection direction = SliderDirection.Horizontal) : this(label, new VisualElement())
        {
            _lowLimit = lowLimit;
            _highLimit = highLimit;
            rawValue = new Vector2(minValue, maxValue);

            // Setting the direction draws the parts.
            this.direction = direction;
        }

        // BaseField does not expose the input it was given, so it is made by the public constructor and kept here.
        UnclampedMinMaxSlider(string? label, VisualElement input) : base(label, input)
        {
            this.AddManipulator(new DefaultStyleManipulator(UIElementsUtility.rosControlStyle, UIElementsUtility.rosEditorTheme));
            AddToClassList(ussClassName);
            labelElement.AddToClassList(labelUssClassName);

            this.input = input;
            input.AddToClassList(inputUssClassName);

            VisualElement tracker = new() { name = "tracker" };
            tracker.AddToClassList(trackerUssClassName);
            input.Add(tracker);

            dragger = new VisualElement { name = "dragger" };
            dragger.AddToClassList(draggerUssClassName);
            input.Add(dragger);

            minThumb = new VisualElement { name = "min-thumb" };
            minThumb.AddToClassList(minThumbUssClassName);
            dragger.Add(minThumb);

            maxThumb = new VisualElement { name = "max-thumb" };
            maxThumb.AddToClassList(maxThumbUssClassName);
            dragger.Add(maxThumb);

            // The positions depend on the length of the input and the sizes of the thumbs.
            input.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            minThumb.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            maxThumb.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyleResolved);

            input.RegisterCallback<PointerDownEvent>(OnPointerDown);
            input.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            input.RegisterCallback<PointerUpEvent>(OnPointerUp);
            input.RegisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
        }

        /// <summary>
        /// Gets or sets the low end of the range.<br/>
        /// 범위의 낮은 쪽 끝을 가져오거나 설정합니다.
        /// </summary>
        public float minValue
        {
            get => value.x;
            set => this.value = new Vector2(value, rawValue.y);
        }

        /// <summary>
        /// Gets or sets the high end of the range.<br/>
        /// 범위의 높은 쪽 끝을 가져오거나 설정합니다.
        /// </summary>
        public float maxValue
        {
            get => value.y;
            set => this.value = new Vector2(rawValue.x, value);
        }

        /// <inheritdoc/>
        public override void SetValueWithoutNotify(Vector2 newValue)
        {
            base.SetValueWithoutNotify(GetLogicalValue(newValue));
            UpdateDragElementPosition();
        }

        /// <summary>
        /// Gets or sets the value that neither end of the range can go below, or no value for no such bound. Unlike <see cref="lowLimit"/>, it limits the values themselves, for when lower values mean nothing, such as below <c>0</c>.<br/>
        /// Setting it does not change the current <see cref="value"/>; the bound applies from the next time the value is set.
        /// <br/><br/>
        /// 범위의 어느 쪽 끝도 그 아래로 내려갈 수 없는 값을 가져오거나 설정하며, 값이 없으면 그런 경계가 없습니다. <see cref="lowLimit"/>와 달리 값 자체를 제한하므로, <c>0</c> 미만처럼 더 낮은 값이 의미가 없을 때 씁니다.<br/>
        /// 설정해도 현재 <see cref="value"/>는 바뀌지 않으며, 다음에 값을 설정할 때부터 적용됩니다.
        /// </summary>
        [UxmlAttribute]
        public SerializableNullable<float> logicalLowLimit { get; set; }

        /// <summary>
        /// Gets or sets the value that neither end of the range can go above, or no value for no such bound. Unlike <see cref="highLimit"/>, it limits the values themselves, for when higher values mean nothing.<br/>
        /// Setting it does not change the current <see cref="value"/>; the bound applies from the next time the value is set.
        /// <br/><br/>
        /// 범위의 어느 쪽 끝도 그 위로 올라갈 수 없는 값을 가져오거나 설정하며, 값이 없으면 그런 경계가 없습니다. <see cref="highLimit"/>와 달리 값 자체를 제한하므로, 더 높은 값이 의미가 없을 때 씁니다.<br/>
        /// 설정해도 현재 <see cref="value"/>는 바뀌지 않으며, 다음에 값을 설정할 때부터 적용됩니다.
        /// </summary>
        [UxmlAttribute]
        public SerializableNullable<float> logicalHighLimit { get; set; }

        Vector2 GetLogicalValue(Vector2 value)
        {
            float x = value.x;
            float y = value.y;
            if (logicalLowLimit.HasValue)
            {
                float min = logicalLowLimit.Value;
                x = Max(x, min);
                y = Max(y, min);
            }

            if (logicalHighLimit.HasValue)
            {
                float max = logicalHighLimit.Value;
                x = Min(x, max);
                y = Min(y, max);
            }

            return new Vector2(x, y);
        }

        /// <summary>
        /// Gets the distance between <see cref="lowLimit"/> and <see cref="highLimit"/>.<br/>
        /// <see cref="lowLimit"/>와 <see cref="highLimit"/> 사이의 거리를 가져옵니다.
        /// </summary>
        public float range => (highLimit - lowLimit).Abs();

        /// <summary>
        /// Gets or sets the value drawn at the low end of the slider. Setting it does not change <see cref="value"/>.<br/>
        /// 슬라이더의 낮은 쪽 끝에 그려지는 값을 가져오거나 설정합니다. 설정해도 <see cref="value"/>는 바뀌지 않습니다.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// The value is greater than <see cref="highLimit"/>.<br/>
        /// 값이 <see cref="highLimit"/>보다 큽니다.
        /// </exception>
        [UxmlAttribute]
        public float lowLimit
        {
            get => _lowLimit;
            set
            {
                if (_lowLimit.Approximately(value))
                    return;
                if (value > _highLimit)
                    throw new ArgumentException("lowLimit is greater than highLimit");

                _lowLimit = value;
                UpdateDragElementPosition();
            }
        }
        float _lowLimit;

        /// <summary>
        /// Gets or sets the value drawn at the high end of the slider. Setting it does not change <see cref="value"/>.<br/>
        /// 슬라이더의 높은 쪽 끝에 그려지는 값을 가져오거나 설정합니다. 설정해도 <see cref="value"/>는 바뀌지 않습니다.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// The value is less than <see cref="lowLimit"/>.<br/>
        /// 값이 <see cref="lowLimit"/>보다 작습니다.
        /// </exception>
        [UxmlAttribute]
        public float highLimit
        {
            get => _highLimit;
            set
            {
                if (_highLimit.Approximately(value))
                    return;
                if (value < _lowLimit)
                    throw new ArgumentException("highLimit is smaller than lowLimit");

                _highLimit = value;
                UpdateDragElementPosition();
            }
        }
        float _highLimit = defaultHighValue;

        /// <summary>
        /// Gets or sets whether the slider is laid out horizontally or vertically.<br/>
        /// 슬라이더를 가로로 배치할지 세로로 배치할지 가져오거나 설정합니다.
        /// </summary>
        [UxmlAttribute]
        public SliderDirection direction
        {
            get;
            set
            {
                field = value;
                EnableInClassList(horizontalUssClassName, value == SliderDirection.Horizontal);
                EnableInClassList(verticalUssClassName, value == SliderDirection.Vertical);

                // The positions of the previous direction were set inline, so they are cleared for the USS of the new one to apply.
                dragger.style.left = StyleKeyword.Null;
                dragger.style.top = StyleKeyword.Null;
                dragger.style.width = StyleKeyword.Null;
                dragger.style.height = StyleKeyword.Null;
                minThumb.style.left = StyleKeyword.Null;
                minThumb.style.top = StyleKeyword.Null;
                maxThumb.style.right = StyleKeyword.Null;
                maxThumb.style.bottom = StyleKeyword.Null;
                UpdateDragElementPosition();
            }
        }

        bool vertical => direction == SliderDirection.Vertical;

        void OnGeometryChanged(GeometryChangedEvent evt)
        {
            // Only sizes move the parts. Their positions are set here, so reacting to those would only repeat the work.
            if (evt.oldRect.size != evt.newRect.size)
                UpdateDragElementPosition();
        }

        void OnCustomStyleResolved(CustomStyleResolvedEvent evt)
        {
            minimumDraggerLength = evt.customStyle.TryGetValue(minimumDraggerLengthProperty, out float length) ? length : 0;
            UpdateDragElementPosition();
        }

        /// <summary>
        /// Gets where the limits are drawn along the input.<br/>
        /// <paramref name="start"/> is where <see cref="lowLimit"/> is drawn, <paramref name="length"/> is how many pixels the whole limits take, and <paramref name="extra"/> is how much further the high end is drawn to keep the minimum length of the middle.
        /// </summary>
        void GetTrack(out float start, out float length, out float extra)
        {
            // The margins of the thumbs along the slider are kept, unlike MinMaxSlider which ignores them.
            IResolvedStyle draggerStyle = dragger.resolvedStyle;
            IResolvedStyle minStyle = minThumb.resolvedStyle;
            IResolvedStyle maxStyle = maxThumb.resolvedStyle;
            bool isVertical = vertical;

            float minThumbMargin = isVertical ? minStyle.marginTop + minStyle.marginBottom : minStyle.marginLeft + minStyle.marginRight;
            float maxThumbMargin = isVertical ? maxStyle.marginTop + maxStyle.marginBottom : maxStyle.marginLeft + maxStyle.marginRight;
            float startOffset = (isVertical ? draggerStyle.borderTopWidth + draggerStyle.marginTop : draggerStyle.borderLeftWidth + draggerStyle.marginLeft) + minThumbMargin;
            float endOffset = (isVertical ? draggerStyle.borderBottomWidth + draggerStyle.marginBottom : draggerStyle.borderRightWidth + draggerStyle.marginRight) + maxThumbMargin;
            float inputLength = isVertical ? input.layout.height : input.layout.width;

            start = (isVertical ? minStyle.height : minStyle.width) + minThumbMargin;
            float end = (inputLength - startOffset - endOffset - (isVertical ? maxStyle.height : maxStyle.width)) + minThumbMargin;
            float full = end - start;

            // The minimum length is dropped while the track is not longer than it. The length is NaN before the first layout, which also drops it.
            extra = full > minimumDraggerLength ? minimumDraggerLength : 0;
            length = full - extra;
        }

        // Without limits to span, every value is drawn at the low end instead of dividing by zero.
        float Normalize(float value)
        {
            float span = _highLimit - _lowLimit;
            return span != 0 ? (value - _lowLimit) / span : 0;
        }

        void UpdateDragElementPosition()
        {
            Vector2 range = rawValue;
            bool outOfLow = range.x < _lowLimit;
            bool outOfHigh = range.y > _highLimit;
            EnableInClassList(outOfRangeUssClassName, outOfLow || outOfHigh);
            EnableInClassList(outOfLowUssClassName, outOfLow);
            EnableInClassList(outOfHighUssClassName, outOfHigh);

            // Nothing is laid out without a panel. The geometry callbacks run once it is.
            if (panel == null)
                return;

            // An end outside the limits is drawn at the nearer limit.
            GetTrack(out float start, out float length, out float extra);
            float position = start + (Normalize(range.x).Clamp01() * length);
            float end = start + extra + (Normalize(range.y).Clamp01() * length);

            IResolvedStyle draggerStyle = dragger.resolvedStyle;
            IResolvedStyle minStyle = minThumb.resolvedStyle;
            IResolvedStyle maxStyle = maxThumb.resolvedStyle;
            if (vertical)
            {
                float startOffset = draggerStyle.borderTopWidth + draggerStyle.marginTop + minStyle.marginTop + minStyle.marginBottom;
                float endOffset = draggerStyle.borderBottomWidth + draggerStyle.marginBottom + maxStyle.marginTop + maxStyle.marginBottom;
                dragger.style.top = position;
                dragger.style.height = end - position;
                minThumb.style.top = -minStyle.height - startOffset;
                maxThumb.style.bottom = -maxStyle.height - endOffset;
            }
            else
            {
                float startOffset = draggerStyle.borderLeftWidth + draggerStyle.marginLeft + minStyle.marginLeft + minStyle.marginRight;
                float endOffset = draggerStyle.borderRightWidth + draggerStyle.marginRight + maxStyle.marginLeft + maxStyle.marginRight;
                dragger.style.left = position;
                dragger.style.width = end - position;
                minThumb.style.left = -minStyle.width - startOffset;
                maxThumb.style.right = -maxStyle.width - endOffset;
            }
        }

        float GetPosition(Vector2 panelPosition)
        {
            Vector2 local = input.WorldToLocal(panelPosition);
            return vertical ? local.y : local.x;
        }

        // Converts a position along the input to a value. The high end is drawn further by the minimum length, so that length is taken off for it.
        float ToValue(float position, bool highEnd)
        {
            GetTrack(out float start, out float length, out float extra);
            if (highEnd)
                position -= extra;

            return length > 0 ? _lowLimit + (((position - start) / length) * (_highLimit - _lowLimit)) : _lowLimit;
        }

        void SetActive(int target)
        {
            minThumb.EnableInClassList(activeUssClassName, target is dragMin or dragMiddle);
            maxThumb.EnableInClassList(activeUssClassName, target is dragMax or dragMiddle);
            dragger.EnableInClassList(activeUssClassName, target == dragMiddle);
        }

        void OnPointerDown(PointerDownEvent evt)
        {
            if (pointerId >= 0 || evt.button != (int)MouseButton.LeftMouse)
                return;

            Vector2 panelPosition = evt.position;
            float position = GetPosition(panelPosition);
            if (minThumb.worldBound.Contains(panelPosition))
                dragTarget = dragMin;
            else if (maxThumb.worldBound.Contains(panelPosition))
                dragTarget = dragMax;
            else
            {
                Rect rect = dragger.layout;
                float draggerStart = vertical ? rect.yMin : rect.xMin;
                float draggerEnd = vertical ? rect.yMax : rect.xMax;
                if (position > draggerStart && position < draggerEnd)
                    dragTarget = dragMiddle;
                else if (position <= draggerStart)
                {
                    // Outside the range, the nearer end jumps to the pointer and is then dragged. Like dragging, this keeps the end within the limits.
                    dragTarget = dragMin;
                    minValue = ToValue(position, false).Clamp(_lowLimit, maxValue);
                }
                else
                {
                    dragTarget = dragMax;
                    maxValue = ToValue(position, true).Clamp(minValue, _highLimit);
                }
            }

            pointerId = evt.pointerId;
            dragStartPosition = position;
            dragStartValue = value;
            SetActive(dragTarget);
            input.CapturePointer(pointerId);
            evt.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != pointerId)
                return;

            GetTrack(out _, out float length, out _);
            float delta = length > 0 ? ((GetPosition(evt.position) - dragStartPosition) / length) * (_highLimit - _lowLimit) : 0;

            Vector2 start = dragStartValue;
            switch (dragTarget)
            {
                case dragMiddle:
                {
                    // The range keeps its length and stops at the limits.
                    float rangeLength = start.y - start.x;
                    float low = start.x + delta;
                    if (low < _lowLimit)
                        low = _lowLimit;
                    else if (low + rangeLength > _highLimit)
                        low = _highLimit - rangeLength;

                    value = new Vector2(low, low + rangeLength);
                    break;
                }
                case dragMin:
                    value = new Vector2((start.x + delta).Clamp(_lowLimit, maxValue), maxValue);
                    break;
                case dragMax:
                    value = new Vector2(minValue, (start.y + delta).Clamp(minValue, _highLimit));
                    break;
            }

            evt.StopPropagation();
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != pointerId)
                return;

            EndDrag();
            evt.StopPropagation();
        }

        void OnPointerCaptureOut(PointerCaptureOutEvent evt) => EndDrag();

        void EndDrag()
        {
            if (pointerId < 0)
                return;

            int id = pointerId;
            pointerId = -1;
            dragTarget = dragNone;
            SetActive(dragNone);
            if (input.HasPointerCapture(id))
                input.ReleasePointer(id);
        }

        /// <inheritdoc/>
        protected override void UpdateMixedValueContent() { }
    }
}
