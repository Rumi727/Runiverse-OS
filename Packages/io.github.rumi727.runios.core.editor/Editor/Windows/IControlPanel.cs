#nullable enable
using UnityEngine.UIElements;

namespace RuniOS.Editor.Windows
{
    public interface IControlPanel
    {
        string label { get; }
        
        int sort { get; }

        bool allowUpdate { get; }
        bool allowUpdateInEditor { get; }

        VisualElement CreateGUI();
    }
}