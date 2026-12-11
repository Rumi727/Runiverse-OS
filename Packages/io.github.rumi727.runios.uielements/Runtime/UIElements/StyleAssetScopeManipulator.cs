#nullable enable
using UnityEngine.UIElements;

namespace RuniOS.UIElements
{
    /// <summary>
    /// Enables the <c>--ros-*</c> custom USS asset properties on the whole panel the target is attached to.
    /// </summary>
    public sealed class StyleAssetScopeManipulator : Manipulator
    {
        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<AttachToPanelEvent>(OnAttach);

            if (target.panel != null)
                StyleAssetWatcher.EnsurePanel(target.panel);
        }

        protected override void UnregisterCallbacksFromTarget() => target.UnregisterCallback<AttachToPanelEvent>(OnAttach);

        static void OnAttach(AttachToPanelEvent evt) => StyleAssetWatcher.EnsurePanel(evt.destinationPanel);
    }
}
