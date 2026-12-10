#nullable enable
using RuniOS.Editor.APIMarshal.UnityEngine.UIElements;
using RuniOS.IO;
using UnityEngine.UIElements;

namespace RuniOS.UIElements.IO
{
    [UxmlElement(visibility = LibraryVisibility.Visible)]
    public partial class PhysicalPathField : TextInputBaseFieldMarshal<PhysicalPath>
    {
        public new const string ussClassName = "runios-file-path-field";
        public new const string labelUssClassName = ussClassName + "__label";
        public new const string inputUssClassName = ussClassName + "__input";

        protected TextInput textInput => (TextInput)textInputBase;

        public PhysicalPathField() : this(string.Empty) { }
        public PhysicalPathField(string label) : base(label, -1, '*', new TextInput())
        {
            this.AddManipulator(new DefaultStyleManipulator(UIElementsUtility.rosControlStyle, UIElementsUtility.rosEditorTheme));
            
            AddToClassList(ussClassName);
            labelElement.AddToClassList(labelUssClassName);
            
            textInput.AddToClassList(inputUssClassName);

            // ReSharper disable once VirtualMemberCallInConstructor
            text = ValueToString(rawValue);
        }



        public override void SetValueWithoutNotify(PhysicalPath newValue)
        {
            base.SetValueWithoutNotify(newValue);

            // 입력 중에는 텍스트를 사용자 소유로 두고, 포커스가 빠질 때 정리합니다.
            if (focusController?.focusedElement != this)
                text = ValueToString(rawValue);
        }

        [EventInterest(typeof(FocusOutEvent))]
        protected override void HandleEventBubbleUp(EventBase evt)
        {
            base.HandleEventBubbleUp(evt);
            if (evt.eventTypeId != FocusOutEvent.TypeId() || (showMixedValue && string.IsNullOrEmpty(text)))
                return;
            
            value = StringToValue(text);
            text = ValueToString(rawValue);
        }

        protected override string ValueToString(PhysicalPath value) => value.value;
        protected override PhysicalPath StringToValue(string str) => (PhysicalPath)str;

        protected class TextInput : TextInputBaseMarshal { }
    }
}