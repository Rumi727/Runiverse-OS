#nullable enable
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace RuniOS.UIElements
{
    /// <summary>
    /// A slider like <see cref="Slider"/> whose value is not limited to <see cref="lowValue"/> and <see cref="highValue"/>.<br/>
    /// It has the same structure and USS classes as <see cref="Slider"/>, so the themes of <see cref="Slider"/> apply to it, but it has no page size: pressing the slider always moves the dragger to the pointer.
    /// <br/><br/>
    /// 값이 <see cref="lowValue"/>와 <see cref="highValue"/>로 제한되지 않는 <see cref="Slider"/> 같은 슬라이더입니다.<br/>
    /// <see cref="Slider"/>와 구조와 USS 클래스가 같아서 <see cref="Slider"/>의 테마가 그대로 적용되지만, 페이지 크기는 없어서 슬라이더를 누르면 항상 드래거를 포인터 위치로 옮깁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A value outside <see cref="lowValue"/> and <see cref="highValue"/> is drawn at the nearer end, and <see cref="outOfRangeUssClassName"/>, <see cref="outOfLowUssClassName"/>, or <see cref="outOfHighUssClassName"/> is added so that USS can show it. Only dragging and pressing the slider keep the value within them. To keep the value itself from going past a bound, set <see cref="logicalLowValue"/> or <see cref="logicalHighValue"/>.<br/>
    /// Unlike <see cref="Slider"/>, the margins of the dragger along the slider are kept in both directions, and the fill is laid out in the content box of the tracker, so the padding of the tracker can line it up with the dragger.
    /// </para>
    /// <br/><br/>
    /// <para>
    /// <see cref="lowValue"/>와 <see cref="highValue"/> 밖의 값은 가까운 끝에 그려지고, USS로 보여 줄 수 있도록 <see cref="outOfRangeUssClassName"/>, <see cref="outOfLowUssClassName"/>, <see cref="outOfHighUssClassName"/>이 추가됩니다. 끌거나 슬라이더를 누를 때만 값을 그 안으로 유지합니다. 값 자체가 어떤 경계를 넘지 않게 하려면 <see cref="logicalLowValue"/>나 <see cref="logicalHighValue"/>를 설정하세요.<br/>
    /// <see cref="Slider"/>와 달리 슬라이더 방향의 드래거 여백이 두 방향 모두에서 유지되고, 채우기는 트래커의 콘텐츠 영역 안에 배치되므로 트래커의 안쪽 여백으로 드래거와 맞출 수 있습니다.
    /// </para>
    /// </remarks>
    [UxmlElement(visibility = LibraryVisibility.Visible)]
    public partial class UnclampedSlider : BaseField<float>, IValueField<float>
    {
        /// <summary>
        /// The USS class name of unclamped sliders. They also have the USS classes of <see cref="Slider"/>.<br/>
        /// 제한 없는 슬라이더의 USS 클래스 이름입니다. <see cref="Slider"/>의 USS 클래스도 함께 가집니다.
        /// </summary>
        public new const string ussClassName = "runios-unclamped-slider";

        /// <summary>
        /// The USS class name added to the slider while the value is outside <see cref="lowValue"/> and <see cref="highValue"/>.<br/>
        /// 값이 <see cref="lowValue"/>와 <see cref="highValue"/> 밖에 있는 동안 슬라이더에 추가되는 USS 클래스 이름입니다.
        /// </summary>
        public const string outOfRangeUssClassName = ussClassName + "--out-of-range";

        /// <summary>
        /// The USS class name added to the slider while the value is less than <see cref="lowValue"/>.<br/>
        /// 값이 <see cref="lowValue"/>보다 작은 동안 슬라이더에 추가되는 USS 클래스 이름입니다.
        /// </summary>
        public const string outOfLowUssClassName = ussClassName + "--out-of-low";

        /// <summary>
        /// The USS class name added to the slider while the value is greater than <see cref="highValue"/>.<br/>
        /// 값이 <see cref="highValue"/>보다 큰 동안 슬라이더에 추가되는 USS 클래스 이름입니다.
        /// </summary>
        public const string outOfHighUssClassName = ussClassName + "--out-of-high";

        const float defaultHighValue = 10;



        /// <summary>
        /// Gets or sets the value drawn at the low end of the slider. Setting it does not change the value.<br/>
        /// 슬라이더의 낮은 쪽 끝에 그려지는 값을 가져오거나 설정합니다. 설정해도 값은 바뀌지 않습니다.
        /// </summary>
        [UxmlAttribute, Delayed]
        public float lowValue
        {
            get => _lowValue;
            set
            {
                if (_lowValue.Approximately(value))
                    return;

                _lowValue = value;
                UpdateDragElementPosition();
            }
        }
        float _lowValue;

        /// <summary>
        /// Gets or sets the value drawn at the high end of the slider. Setting it does not change the value.<br/>
        /// 슬라이더의 높은 쪽 끝에 그려지는 값을 가져오거나 설정합니다. 설정해도 값은 바뀌지 않습니다.
        /// </summary>
        [UxmlAttribute, Delayed]
        public float highValue
        {
            get => _highValue;
            set
            {
                if (_highValue.Approximately(value))
                    return;

                _highValue = value;
                UpdateDragElementPosition();
            }
        }
        float _highValue;

        // Like BaseSlider, the value is exposed to UXML through this, because BaseField.value is not a UXML attribute.
        [UxmlAttribute("value"), Delayed]
        float valueOverride
        {
            get => value;
            set => SetValueWithoutNotify(value);
        }

        /// <summary>
        /// Gets the distance between <see cref="lowValue"/> and <see cref="highValue"/>.<br/>
        /// <see cref="lowValue"/>와 <see cref="highValue"/> 사이의 거리를 가져옵니다.
        /// </summary>
        public float range => (highValue - lowValue).Abs();

        /// <summary>
        /// Gets or sets the value that the value cannot go below, or no value for no such bound. Unlike <see cref="lowValue"/>, it limits the value itself, for when lower values mean nothing, such as below <c>0</c>.<br/>
        /// Setting it does not change the current value; the bound applies from the next time the value is set.
        /// <br/><br/>
        /// 값이 그 아래로 내려갈 수 없는 값을 가져오거나 설정하며, 값이 없으면 그런 경계가 없습니다. <see cref="lowValue"/>와 달리 값 자체를 제한하므로, <c>0</c> 미만처럼 더 낮은 값이 의미가 없을 때 씁니다.<br/>
        /// 설정해도 현재 값은 바뀌지 않으며, 다음에 값을 설정할 때부터 적용됩니다.
        /// </summary>
        [UxmlAttribute]
        public SerializableNullable<float> logicalLowValue { get; set; }

        /// <summary>
        /// Gets or sets the value that the value cannot go above, or no value for no such bound. Unlike <see cref="highValue"/>, it limits the value itself, for when higher values mean nothing.<br/>
        /// Setting it does not change the current value; the bound applies from the next time the value is set.
        /// <br/><br/>
        /// 값이 그 위로 올라갈 수 없는 값을 가져오거나 설정하며, 값이 없으면 그런 경계가 없습니다. <see cref="highValue"/>와 달리 값 자체를 제한하므로, 더 높은 값이 의미가 없을 때 씁니다.<br/>
        /// 설정해도 현재 값은 바뀌지 않으며, 다음에 값을 설정할 때부터 적용됩니다.
        /// </summary>
        [UxmlAttribute]
        public SerializableNullable<float> logicalHighValue { get; set; }

        /// <summary>
        /// Gets whether the value is outside <see cref="lowValue"/> and <see cref="highValue"/>.<br/>
        /// 값이 <see cref="lowValue"/>와 <see cref="highValue"/> 밖에 있는지 가져옵니다.
        /// </summary>
        public bool isOutOfRange => isOutOfLow || isOutOfHigh;

        /// <summary>
        /// Gets whether the value is less than <see cref="lowValue"/>.<br/>
        /// 값이 <see cref="lowValue"/>보다 작은지 가져옵니다.
        /// </summary>
        public bool isOutOfLow => value < lowValue;

        /// <summary>
        /// Gets whether the value is greater than <see cref="highValue"/>.<br/>
        /// 값이 <see cref="highValue"/>보다 큰지 가져옵니다.
        /// </summary>
        public bool isOutOfHigh => value > highValue;

        /// <summary>
        /// Gets or sets whether a fill is drawn on the tracker from the low end to the value.<br/>
        /// 트래커에 낮은 쪽 끝부터 값까지 채우기를 그릴지 가져오거나 설정합니다.
        /// </summary>
        [UxmlAttribute]
        public bool fill
        {
            get => _fill;
            set
            {
                if (_fill == value)
                    return;

                _fill = value;
                if (value)
                    UpdateDragElementPosition();
                else if (fillElement != null)
                {
                    fillElement.RemoveFromHierarchy();
                    fillElement = null;
                }
            }
        }
        bool _fill;

        /// <summary>
        /// Gets or sets whether a text field that edits the value is shown next to the slider. The text field does not keep the value within <see cref="lowValue"/> and <see cref="highValue"/>.<br/>
        /// 값을 편집하는 텍스트 필드를 슬라이더 옆에 보일지 가져오거나 설정합니다. 텍스트 필드는 값을 <see cref="lowValue"/>와 <see cref="highValue"/> 안으로 유지하지 않습니다.
        /// </summary>
        [UxmlAttribute]
        public bool showInputField
        {
            get => _showInputField;
            set
            {
                if (_showInputField == value)
                    return;

                _showInputField = value;
                UpdateTextFieldVisibility();
            }
        }
        bool _showInputField;

        /// <summary>
        /// Gets or sets whether the slider is laid out horizontally or vertically. While vertical, <see cref="lowValue"/> is at the bottom.<br/>
        /// 슬라이더를 가로로 배치할지 세로로 배치할지 가져오거나 설정합니다. 세로일 때는 <see cref="lowValue"/>가 아래쪽입니다.
        /// </summary>
        [UxmlAttribute]
        public SliderDirection direction
        {
            get;
            set
            {
                field = value;
                EnableInClassList(BaseSlider<float>.horizontalVariantUssClassName, value == SliderDirection.Horizontal);
                EnableInClassList(BaseSlider<float>.verticalVariantUssClassName, value == SliderDirection.Vertical);
            }
        }

        /// <summary>
        /// Gets or sets whether the slider is inverted. An inverted horizontal slider has <see cref="highValue"/> on the left, and an inverted vertical slider has it at the bottom.<br/>
        /// 슬라이더를 뒤집을지 가져오거나 설정합니다. 뒤집힌 가로 슬라이더는 <see cref="highValue"/>가 왼쪽에, 뒤집힌 세로 슬라이더는 아래쪽에 있습니다.
        /// </summary>
        [UxmlAttribute]
        public bool inverted
        {
            get => _inverted;
            set
            {
                if (_inverted == value)
                    return;

                _inverted = value;
                UpdateDragElementPosition();
            }
        }
        bool _inverted;



        readonly VisualElement dragContainer;
        readonly VisualElement dragElement;
        readonly VisualElement trackElement;
        readonly VisualElement dragBorderElement;
        readonly UnclampedSliderDragger dragger;

        TextField? inputTextField;
        VisualElement? fillElement;

        float dragElementStartPosition;
        bool isEditingTextField;



        /// <summary>
        /// Initializes a horizontal slider from <c>0</c> to <c>10</c> without a label.<br/>
        /// <c>0</c>부터 <c>10</c>까지인, 라벨이 없는 가로 슬라이더를 초기화합니다.
        /// </summary>
        public UnclampedSlider() : this(null) { }

        /// <summary>
        /// Initializes a slider without a label.<br/>
        /// 라벨이 없는 슬라이더를 초기화합니다.
        /// </summary>
        /// <param name="start">
        /// The value drawn at the low end of the slider.<br/>
        /// 슬라이더의 낮은 쪽 끝에 그려지는 값입니다.
        /// </param>
        /// <param name="end">
        /// The value drawn at the high end of the slider.<br/>
        /// 슬라이더의 높은 쪽 끝에 그려지는 값입니다.
        /// </param>
        /// <param name="direction">
        /// The direction of the slider.<br/>
        /// 슬라이더의 방향입니다.
        /// </param>
        public UnclampedSlider(float start, float end, SliderDirection direction = SliderDirection.Horizontal) : this(null, start, end, direction) { }

        /// <summary>
        /// Initializes a slider.<br/>
        /// 슬라이더를 초기화합니다.
        /// </summary>
        /// <param name="label">
        /// The label, or <see langword="null"/> for none.<br/>
        /// 라벨이며, 없으면 <see langword="null"/>입니다.
        /// </param>
        /// <param name="start">
        /// The value drawn at the low end of the slider.<br/>
        /// 슬라이더의 낮은 쪽 끝에 그려지는 값입니다.
        /// </param>
        /// <param name="end">
        /// The value drawn at the high end of the slider.<br/>
        /// 슬라이더의 높은 쪽 끝에 그려지는 값입니다.
        /// </param>
        /// <param name="direction">
        /// The direction of the slider.<br/>
        /// 슬라이더의 방향입니다.
        /// </param>
        public UnclampedSlider(string? label, float start = 0, float end = defaultHighValue, SliderDirection direction = SliderDirection.Horizontal) : this(label, new VisualElement())
        {
            this.direction = direction;
            lowValue = start;
            highValue = end;
        }

        // BaseField does not expose the input it was given, so it is made by the public constructor and filled here.
        UnclampedSlider(string? label, VisualElement input) : base(label, input)
        {
            this.AddManipulator(new DefaultStyleManipulator(UIElementsUtility.rosControlStyle, UIElementsUtility.rosEditorTheme));
            AddToClassList(BaseSlider<float>.ussClassName);
            AddToClassList(Slider.ussClassName);
            AddToClassList(ussClassName);
            labelElement.AddToClassList(BaseSlider<float>.labelUssClassName);
            labelElement.AddToClassList(Slider.labelUssClassName);
            input.AddToClassList(BaseSlider<float>.inputUssClassName);
            input.AddToClassList(Slider.inputUssClassName);
            pickingMode = PickingMode.Ignore;

            dragContainer = new VisualElement { name = "unity-drag-container" };
            dragContainer.AddToClassList(BaseSlider<float>.dragContainerUssClassName);
            dragContainer.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            input.Add(dragContainer);

            trackElement = new VisualElement { name = "unity-tracker", usageHints = UsageHints.DynamicColor };
            trackElement.AddToClassList(BaseSlider<float>.trackerUssClassName);
            dragContainer.Add(trackElement);

            dragBorderElement = new VisualElement { name = "unity-dragger-border" };
            dragBorderElement.AddToClassList(BaseSlider<float>.draggerBorderUssClassName);
            dragContainer.Add(dragBorderElement);

            dragElement = new VisualElement { name = "unity-dragger", usageHints = UsageHints.DynamicTransform };
            dragElement.AddToClassList(BaseSlider<float>.draggerUssClassName);
            dragElement.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            dragContainer.Add(dragElement);

            dragger = new UnclampedSliderDragger(SetSliderValueFromClick, SetSliderValueFromDrag);
            dragContainer.pickingMode = PickingMode.Position;
            dragContainer.AddManipulator(dragger);

            RegisterCallback<KeyDownEvent>(OnKeyDown);
            RegisterCallback<FocusInEvent>(OnFocusIn);
            RegisterCallback<FocusOutEvent>(OnFocusOut);
            RegisterCallback<NavigationSubmitEvent>(OnNavigationSubmit);
            RegisterCallback<NavigationMoveEvent>(OnNavigationMove);

            FieldMouseDragger<float> mouseDragger = new(this);
            mouseDragger.SetDragZone(labelElement);
            labelElement.AddToClassList(labelDraggerVariantUssClassName);
        }



        /// <inheritdoc/>
        public override void SetValueWithoutNotify(float newValue)
        {
            base.SetValueWithoutNotify(GetLogicalValue(newValue));
            UpdateDragElementPosition();
            UpdateTextFieldValue();
        }

        float GetLogicalValue(float value)
        {
            if (logicalLowValue.HasValue)
                value = Max(value, logicalLowValue.Value);
            if (logicalHighValue.HasValue)
                value = Min(value, logicalHighValue.Value);

            return value;
        }

        /// <summary>
        /// Changes the value while the label is dragged. Like <see cref="Slider.ApplyInputDeviceDelta"/>, it moves the value by a step that follows <see cref="range"/>, and does not keep the value within <see cref="lowValue"/> and <see cref="highValue"/>.<br/>
        /// 라벨을 끄는 동안 값을 바꿉니다. <see cref="Slider.ApplyInputDeviceDelta"/>처럼 <see cref="range"/>에 따른 간격으로 값을 옮기며, 값을 <see cref="lowValue"/>와 <see cref="highValue"/> 안으로 유지하지 않습니다.
        /// </summary>
        /// <param name="delta">
        /// How far the pointer moved.<br/>
        /// 포인터가 움직인 거리입니다.
        /// </param>
        /// <param name="speed">
        /// The speed of the drag.<br/>
        /// 끄는 속도입니다.
        /// </param>
        /// <param name="startValue">
        /// The value when the drag started.<br/>
        /// 끌기를 시작했을 때의 값입니다.
        /// </param>
        public void ApplyInputDeviceDelta(Vector3 delta, DeltaSpeed speed, float startValue)
        {
            float sensitivity = NumericFieldDragUtility.CalculateRangeSensitivity(lowValue, highValue);
            value += NumericFieldDragUtility.GetSignedDelta(delta, speed) * sensitivity;
        }

        void IValueField<float>.StartDragging() { }
        void IValueField<float>.StopDragging() { }



        // Same as Slider: the value is rounded to the precision that one pixel of the slider can choose.
        float SliderLerpUnclamped(float a, float b, float interpolant)
        {
            float newValue = a.LerpUnclamped(b, interpolant);

            float minDifference = ((highValue - lowValue) / (dragContainer.resolvedStyle.width - dragElement.resolvedStyle.width)).Abs();
            int digits = minDifference == 0
                ? ((int)(5.0 - minDifference.Abs().Log10())).Clamp(0, 15)
                : (-(int)minDifference.Abs().Log10().Floor()).Clamp(0, 15);

            return newValue.Round(digits, MidpointRounding.AwayFromZero);
        }

        // Same as Slider: without a range, every value is drawn at the high end instead of dividing by zero.
        float SliderNormalizeValue(float currentValue)
        {
            float span = highValue - lowValue;
            return span.Approximately(0) ? 1 : (currentValue - lowValue) / span;
        }

        // Converts a normalized position of the dragger, which grows from the top, to a value.
        float SliderLerpDirectionalUnclamped(float positionInterpolant)
        {
            // While vertical, the low value is at the bottom, but the position grows from the top.
            float directionalInterpolant = direction == SliderDirection.Vertical ? 1 - positionInterpolant : positionInterpolant;
            return inverted ? SliderLerpUnclamped(highValue, lowValue, directionalInterpolant) : SliderLerpUnclamped(lowValue, highValue, directionalInterpolant);
        }

        // How far the dragger can move. Unlike Slider, which keeps the margins only while horizontal, the margins of the dragger are kept in both directions.
        float GetDragRange()
        {
            IResolvedStyle style = dragElement.resolvedStyle;
            return direction == SliderDirection.Vertical
                ? dragContainer.resolvedStyle.height - style.height - style.marginTop - style.marginBottom
                : dragContainer.resolvedStyle.width - style.width - style.marginLeft - style.marginRight;
        }

        void SetSliderValueFromDrag()
        {
            if (!dragger.isFree)
                return;

            Vector2 delta = dragger.delta;
            ComputeValueFromDrag(dragElementStartPosition + (direction == SliderDirection.Vertical ? delta.y : delta.x));
        }

        void ComputeValueFromDrag(float dragElementPosition)
        {
            float totalRange = GetDragRange();
            if (totalRange.Approximately(0))
                return;

            // Like dragging Slider, this keeps the value within the low and high values.
            float normalizedPosition = dragElementPosition.Clamp(0, totalRange) / totalRange;

            float oldValue = value;
            value = SliderLerpDirectionalUnclamped(normalizedPosition);

            // Even when the value stays the same, the dragger is moved back to a valid position.
            if (value.Approximately(oldValue))
                UpdateDragElementPosition();
        }

        // The pointer was pressed. Without a page size, the dragger always jumps to the pointer and is then dragged freely.
        void SetSliderValueFromClick()
        {
            if (dragger.isFree)
                return;

            IResolvedStyle style = dragElement.resolvedStyle;
            float totalRange = GetDragRange();
            float position;
            if (direction == SliderDirection.Vertical)
            {
                position = (dragger.startMousePosition.y - style.marginTop - (style.height / 2)).Clamp(0, Max(totalRange, 0));
                dragElement.style.translate = new Translate(style.translate.x, position);
            }
            else
            {
                position = (dragger.startMousePosition.x - style.marginLeft - (style.width / 2)).Clamp(0, Max(totalRange, 0));
                dragElement.style.translate = new Translate(position, style.translate.y);
            }

            dragBorderElement.style.translate = dragElement.style.translate;
            dragElementStartPosition = position;

            dragger.isFree = true;
            ComputeValueFromDrag(position);
        }

        void OnKeyDown(KeyDownEvent evt)
        {
            bool isHorizontal = direction == SliderDirection.Horizontal;
            if ((isHorizontal && evt.keyCode == KeyCode.Home) || (!isHorizontal && evt.keyCode == KeyCode.End))
                value = inverted ? highValue : lowValue;
            else if ((isHorizontal && evt.keyCode == KeyCode.End) || (!isHorizontal && evt.keyCode == KeyCode.Home))
                value = inverted ? lowValue : highValue;
            else
                return;

            evt.StopPropagation();
        }

        void OnNavigationMove(NavigationMoveEvent evt)
        {
            if (!dragElement.ClassListContains(BaseSlider<float>.movableUssClassName))
                return;

            bool isHorizontal = direction == SliderDirection.Horizontal;
            bool lower;
            if (evt.direction == (isHorizontal ? NavigationMoveEvent.Direction.Left : NavigationMoveEvent.Direction.Down))
                lower = !inverted;
            else if (evt.direction == (isHorizontal ? NavigationMoveEvent.Direction.Right : NavigationMoveEvent.Direction.Up))
                lower = inverted;
            else
                return;

            // The value is not consumed when it did not change, so that focus can move past the slider.
            float oldValue = value;
            ComputeValueFromKey(lower, evt.shiftKey);
            if (value.Approximately(oldValue))
                return;

            evt.StopPropagation();
            focusController?.IgnoreEvent(evt);
        }

        // Same as Slider: the value moves by about 1/100 of the range, or 1/10 with shift, rounded to a power of ten and then to a multiple of that step.
        void ComputeValueFromKey(bool lower, bool isShift)
        {
            float delta = GetClosestPowerOfTen(((highValue - lowValue) * 0.01f).Abs());
            if (isShift)
                delta *= 10;
            if (lower)
                delta = -delta;

            value = RoundToMultipleOf(value + (delta * 0.5001f), delta.Abs());
        }

        static float GetClosestPowerOfTen(float positiveNumber) => positiveNumber <= 0 ? 1 : 10f.Pow(positiveNumber.Log10().Round());

        static float RoundToMultipleOf(float value, float roundingValue) => roundingValue == 0 ? value : (value / roundingValue).Round() * roundingValue;

        void OnNavigationSubmit(NavigationSubmitEvent evt)
        {
            if (isEditingTextField)
                return;

            dragElement.EnableInClassList(BaseSlider<float>.movableUssClassName, !dragElement.ClassListContains(BaseSlider<float>.movableUssClassName));
        }

        void OnFocusIn(FocusInEvent evt) => dragElement.AddToClassList(BaseSlider<float>.movableUssClassName);
        void OnFocusOut(FocusOutEvent evt) => dragElement.RemoveFromClassList(BaseSlider<float>.movableUssClassName);



        void OnGeometryChanged(GeometryChangedEvent evt)
        {
            // Only sizes move the dragger.
            if (evt.oldRect.size != evt.newRect.size)
                UpdateDragElementPosition();
        }

        void UpdateDragElementPosition()
        {
            EnableInClassList(outOfRangeUssClassName, isOutOfRange);
            EnableInClassList(outOfLowUssClassName, isOutOfLow);
            EnableInClassList(outOfHighUssClassName, isOutOfHigh);

            if (panel == null)
                return;

            // A value outside the low and high values is drawn at the nearer end.
            float normalizedPosition = SliderNormalizeValue(value).Clamp01();
            float directionalNormalizedPosition = inverted ? 1 - normalizedPosition : normalizedPosition;
            float totalRange = GetDragRange();

            Translate translate;
            if (direction == SliderDirection.Vertical)
            {
                // The position grows from the top, but the low value is at the bottom.
                float newTop = (1 - directionalNormalizedPosition) * totalRange;
                if (float.IsNaN(newTop))
                    return;

                translate = new Translate(0, newTop);
            }
            else
            {
                float newLeft = directionalNormalizedPosition * totalRange;
                if (float.IsNaN(newLeft))
                    return;

                translate = new Translate(newLeft, 0);
            }

            dragElement.style.translate = translate;
            dragBorderElement.style.translate = translate;

            UpdateFill(normalizedPosition);
        }

        // Unlike Slider, which lays the fill out in percentages of the whole tracker, the fill is laid out in the content box of the tracker so that its padding can line the fill up with the dragger.
        // Like the dragger, the margins of the fill along the slider shorten how far its end moves, so they are kept at both ends.
        void UpdateFill(float normalizedValue)
        {
            if (!fill)
                return;

            if (fillElement == null)
            {
                fillElement = new VisualElement { name = "unity-fill", usageHints = UsageHints.DynamicColor };
                fillElement.AddToClassList(BaseSlider<float>.fillUssClassName);

                // The margins of the fill are resolved only after its first layout.
                fillElement.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
                trackElement.Add(fillElement);
            }

            float inverseNormalizedValue = 1 - normalizedValue;
            Rect content = trackElement.contentRect;
            IResolvedStyle trackStyle = trackElement.resolvedStyle;
            IResolvedStyle fillStyle = fillElement.resolvedStyle;
            if (direction == SliderDirection.Vertical)
            {
                float length = ((content.height - fillStyle.marginTop - fillStyle.marginBottom) * inverseNormalizedValue) + (inverted ? trackStyle.paddingBottom : trackStyle.paddingTop);
                fillElement.style.right = 0;
                fillElement.style.left = 0;
                fillElement.style.bottom = inverted ? length : 0;
                fillElement.style.top = inverted ? 0 : length;
            }
            else
            {
                float length = ((content.width - fillStyle.marginLeft - fillStyle.marginRight) * inverseNormalizedValue) + (inverted ? trackStyle.paddingLeft : trackStyle.paddingRight);
                fillElement.style.top = 0;
                fillElement.style.bottom = 0;
                fillElement.style.left = inverted ? length : 0;
                fillElement.style.right = inverted ? 0 : length;
            }
        }



        void UpdateTextFieldVisibility()
        {
            if (showInputField)
            {
                if (inputTextField != null)
                    return;

                inputTextField = new TextField { name = "unity-text-field" };
                inputTextField.AddToClassList(BaseSlider<float>.textFieldClassName);
                inputTextField.RegisterCallback<FocusInEvent>(OnTextFieldFocusIn);
                inputTextField.RegisterCallback<FocusOutEvent>(OnTextFieldFocusOut);
                inputTextField.RegisterValueChangedCallback(OnTextFieldValueChange);
                dragContainer.parent.Add(inputTextField);
                UpdateTextFieldValue();
            }
            else if (inputTextField != null)
            {
                inputTextField.RemoveFromHierarchy();
                inputTextField = null;
            }
        }

        void UpdateTextFieldValue()
        {
            if (inputTextField == null || isEditingTextField)
                return;

            inputTextField.SetValueWithoutNotify(value.ToString("g7", CultureInfo.InvariantCulture));
        }

        void OnTextFieldFocusIn(FocusInEvent evt) => isEditingTextField = true;

        void OnTextFieldFocusOut(FocusOutEvent evt)
        {
            isEditingTextField = false;
            UpdateTextFieldValue();
        }

        // Unlike Slider, the typed value is not kept within the low and high values.
        void OnTextFieldValueChange(ChangeEvent<string> evt)
        {
            float newValue = ExpressionEvaluator.Evaluate(evt.newValue, out float result) ? result : 0;
            if (newValue.Approximately(value))
                return;

            value = newValue;
            evt.StopPropagation();
        }



        /// <inheritdoc/>
        protected override void UpdateMixedValueContent()
        {
            if (showMixedValue)
            {
                dragElement.RemoveFromHierarchy();
                if (inputTextField != null)
                    inputTextField.showMixedValue = true;
            }
            else
            {
                dragContainer.Add(dragElement);
                if (inputTextField != null)
                    inputTextField.showMixedValue = false;
            }
        }
    }
}
