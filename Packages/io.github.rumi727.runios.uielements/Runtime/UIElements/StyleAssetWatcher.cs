#nullable enable
using RuniOS.APIBridge.UnityEngine.UIElements;
using System.Runtime.CompilerServices;
using UnityEngine.UIElements;

namespace RuniOS.UIElements
{
    /// <summary>
    /// Watches panels so that every element reports its resolved custom styles to <see cref="StyleAssetBindings"/>.
    /// </summary>
    static class StyleAssetWatcher
    {
        // The table is weak, so a panel leaves it on its own once the panel is gone.
        static readonly ConditionalWeakTable<IPanel, object> watchedPanels = new();
        static readonly object watched = new();

        static readonly EventCallback<CustomStyleResolvedEvent> customStyleResolvedCallback = OnCustomStyleResolved;



        public static void EnsurePanel(IPanel panel)
        {
            if (watchedPanels.TryGetValue(panel, out _))
                return;

            watchedPanels.Add(panel, watched);
            BaseVisualElementPanelBridge.__GetInstanceFrom(panel).hierarchyChanged += OnHierarchyChanged;

            // Existing elements already resolved their styles, so they are read once here instead of waiting for the event.
            RegisterTree(panel.visualTree, true);
        }

        static void OnHierarchyChanged(VisualElement ve, HierarchyChangeTypeBridge changeType, IReadOnlyList<VisualElement>? additionalContext = null)
        {
            // Only the root of an added subtree is reported, and its styles are resolved later, which sends the event.
            if (changeType == HierarchyChangeTypeBridge.AddedToParent)
                RegisterTree(ve, false);
        }

        static void RegisterTree(VisualElement element, bool updateNow)
        {
            element.RegisterCallback(customStyleResolvedCallback);
            if (updateNow)
                StyleAssetBindings.Update(element, element.customStyle);

            VisualElement.Hierarchy hierarchy = element.hierarchy;
            for (int i = 0; i < hierarchy.childCount; i++)
                RegisterTree(hierarchy[i], updateNow);
        }

        static void OnCustomStyleResolved(CustomStyleResolvedEvent evt) => StyleAssetBindings.Update((VisualElement)evt.currentTarget, evt.customStyle);
    }
}
