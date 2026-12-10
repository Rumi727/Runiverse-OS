#nullable enable
using UnityEngine;
using UnityEngine.UIElements;

namespace RuniOS.UIElements
{
    [UxmlElement(visibility = LibraryVisibility.Visible)]
    [Icon("UIToolkit/Icons/VisualElement.png")]
    public sealed partial class FlexibleSpace : VisualElement
    {
        public const string ussClassName = "runios-flexible-space";

        public FlexibleSpace()
        {
            this.AddManipulator(new DefaultStyleManipulator(UIElementsUtility.rosControlStyle, UIElementsUtility.rosEditorTheme));
            AddToClassList(ussClassName);
        }
    }
}