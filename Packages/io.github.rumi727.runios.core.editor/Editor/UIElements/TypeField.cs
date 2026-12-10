#nullable enable
using RuniOS.Editor.IMGUI;
using RuniOS.UIElements;
using Unity.Properties;
using UnityEngine.UIElements;

namespace RuniOS.Editor.UIElements
{
    [UxmlElement(visibility = LibraryVisibility.Visible)]
    public partial class TypeField : BaseField<SerializableType>
    {
        public new const string ussClassName = "runios-type-field";
        public new const string labelUssClassName = ussClassName + "__label";
        public new const string inputUssClassName = ussClassName + "__input";

        public const string textUssClassName = ussClassName + "__text";

        public const string buttonUssClassName = ussClassName + "__button";



        public override SerializableType value
        {
            get => base.value;
            set
            {
                if (base.value != value)
                {
                    if (value != null && (baseType == null || baseType.IsAssignableFrom(value)))
                        base.value = value;
                    else
                        base.value = null;
                }
            }
        }

#pragma warning disable UITKSG015
        [CreateProperty]
        [UxmlAttribute("base-type")]
        public Type? baseType
        {
            get => _baseType;
            set
            {
                _baseType = value;
                if (this.value != null && (_baseType != null && !_baseType.IsAssignableFrom(this.value)))
                    this.value = null;

                NotifyPropertyChanged(baseTypeProperty);
            }
        }
        Type? _baseType = null;
        static readonly BindingId baseTypeProperty = nameof(baseType);
#pragma warning restore UITKSG015

        [UxmlAttribute]
        [CreateProperty]
        public bool displayFullName
        {
            get => _displayFullName;
            set
            {
                if (_displayFullName != value)
                {
                    _displayFullName = value;

                    UpdateLabel();
                    NotifyPropertyChanged(displayFullNameProperty);
                }
            }
        }
        bool _displayFullName = true;
        static readonly BindingId displayFullNameProperty = nameof(displayFullName);



        public VisualElement visualInput { get; }
        
        public TextElement textElement { get; }
        public Button buttonElement { get; }



        public TypeField() : this(string.Empty) { }
        public TypeField(Type? baseType) : this(string.Empty, baseType) { }
        public TypeField(string label, Type? baseType = null) : base(label, new VisualElement())
        {
            this.AddManipulator(new DefaultStyleManipulator(UIElementsUtility.rosControlStyle, UIElementsUtility.rosEditorTheme));
            
            labelElement.AddToClassList(labelUssClassName);

            AddToClassList(ussClassName);
            visualInput = this.Q<VisualElement>(className: BaseField<SerializableType>.inputUssClassName);
            visualInput.AddToClassList(inputUssClassName);
            
            textElement = new TextElement { name = textUssClassName, pickingMode = PickingMode.Ignore };
            textElement.AddToClassList(textUssClassName);
            visualInput.Add(textElement);
            
            buttonElement = new Button(ShowSelector) { name = buttonUssClassName };
            buttonElement.AddToClassList(buttonUssClassName);
            visualInput.Add(buttonElement);
            
            this.baseType = baseType;
            
#if UNITY_EDITOR
            RegisterCallback<DetachFromPanelEvent>(_ => Localizations.EditorLocalization.onLanguageUpdate -= UpdateButtonText);
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (panel?.contextType == ContextType.Editor)
                    Localizations.EditorLocalization.onLanguageUpdate += UpdateButtonText;
                
                UpdateLabel();
                UpdateButtonText();
            });
#endif
        }

        //런타임 지원 예정
        public void ShowSelector()
        {
#if UNITY_EDITOR
            if (panel?.contextType == ContextType.Editor)
            {
                RuniFields.ShowTypePicker(x => value = x, baseType);
                return;
            }
#endif
        }

        public override void SetValueWithoutNotify(SerializableType newValue)
        {
            base.SetValueWithoutNotify(newValue);
            UpdateLabel();
        }

        protected override void UpdateMixedValueContent()
        {
            if (showMixedValue)
                ((INotifyValueChanged<string>)textElement).SetValueWithoutNotify(mixedValueString);
            else
                UpdateLabel();
        }

        void UpdateLabel()
        {
            if (value.value == null)
            {
#if UNITY_EDITOR
                if (panel?.contextType == ContextType.Editor)
                    ((INotifyValueChanged<string>)textElement).SetValueWithoutNotify(GetTextOrKey("runios-editor:gui.none"));
                else
#endif
                    ((INotifyValueChanged<string>)textElement).SetValueWithoutNotify("None");
                
                return;
            }
            
            if (displayFullName)
                ((INotifyValueChanged<string>)textElement).SetValueWithoutNotify(value.value.SerializeToString());
            else
                ((INotifyValueChanged<string>)textElement).SetValueWithoutNotify(value.value.GetTypeDisplayName());
        }

        void UpdateButtonText()
        {
#if UNITY_EDITOR
            if (panel?.contextType == ContextType.Editor)
                buttonElement.text = GetTextOrKey("runios-editor:gui.type_field.select_type");
            else
#endif
                buttonElement.text = "Select Type...";
        }
    }
}