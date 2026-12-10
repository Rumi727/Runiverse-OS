#nullable enable
using RuniOS.Editor.APIMarshal.UnityEngine.UIElements;
using RuniOS.IO;
using UnityEngine.UIElements;

namespace RuniOS.UIElements.IO
{
    [UxmlElement(visibility = LibraryVisibility.Visible)]
    public partial class FileExtensionField : TextInputBaseFieldMarshal<FileExtension>
    {
        public new const string ussClassName = "runios-file-extension-field";
        public new const string labelUssClassName = ussClassName + "__label";
        public new const string inputUssClassName = ussClassName + "__input";
        public const string extensionSeparatorUssClassName = ussClassName + "__extension-separator";

        protected TextInput textInput => (TextInput)textInputBase;
        
        public TextElement extensionSeparatorTextElement { get; }

        public FileExtensionField() : this(string.Empty) { }
        public FileExtensionField(string label) : base(label, -1, '*', new TextInput())
        {
            this.AddManipulator(new DefaultStyleManipulator(UIElementsUtility.rosControlStyle, UIElementsUtility.rosEditorTheme));
            
            AddToClassList(ussClassName);
            
            labelElement.AddToClassList(labelUssClassName);
            textInput.AddToClassList(inputUssClassName);
            
            extensionSeparatorTextElement = new TextElement { name = extensionSeparatorUssClassName };
            extensionSeparatorTextElement.AddToClassList(extensionSeparatorUssClassName);
            
            textInput.hierarchy.Insert(0, extensionSeparatorTextElement);
            
            textInput.RegisterCallback<FocusInEvent>(_ => UpdateExtensionSeparator(true));
        }
        
        void UpdateExtensionSeparator(bool isFocused)
        {
            if (value == FileExtension.empty && !isFocused)
                extensionSeparatorTextElement.SetValueWithoutNotify(string.Empty);
            else
                extensionSeparatorTextElement.SetValueWithoutNotify(FileExtension.extensionSeparatorChar.ToString());
        }

        public override void SetValueWithoutNotify(FileExtension newValue)
        {
            base.SetValueWithoutNotify(newValue);

            // 입력 중에는 텍스트를 사용자 소유로 두고, 포커스가 빠질 때 정리합니다.
            bool isFocused = focusController?.focusedElement == this;
            if (!isFocused)
                text = ValueToString(rawValue);

            UpdateExtensionSeparator(isFocused);
        }

        [EventInterest(typeof(FocusOutEvent))]
        protected override void HandleEventBubbleUp(EventBase evt)
        {
            base.HandleEventBubbleUp(evt);
            if (evt.eventTypeId != FocusOutEvent.TypeId())
                return;

            if (!showMixedValue || !string.IsNullOrEmpty(text))
            {
                value = StringToValue(text);
                text = ValueToString(rawValue);
            }

            // 지연 입력이면 위에서 값이 확정된 뒤에 판단해야 하므로, 포커스 아웃 처리를 여기서 합니다.
            UpdateExtensionSeparator(false);
        }

        protected override string ValueToString(FileExtension value) => value.value.TrimStart(FileExtension.extensionSeparatorChar);
        protected override FileExtension StringToValue(string str)
        {
            FileExtension value = FileExtension.From(FileExtension.extensionSeparatorChar + str);
            if (value.value.Length <= 1)
                value = FileExtension.empty;

            return value;
        }

        protected class TextInput : TextInputBaseMarshal;
    }
}