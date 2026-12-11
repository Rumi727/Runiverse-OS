#nullable enable
using UnityEngine.UIElements;

namespace RuniOS.UIElements
{
    /// <summary>
    /// Editor-only. It performs no function at runtime.
    /// </summary>
    public class EditorThemeAwareManipulator : Manipulator
    {
        public EditorThemeAwareManipulator() { }
        public EditorThemeAwareManipulator(Action<EditorTheme>? onThemeChanged) => this.onThemeChanged = onThemeChanged;

        public event Action<EditorTheme>? onThemeChanged;

#if UNITY_EDITOR
        // Editor panels, including the UI Builder canvas sub-panel, put one of these common theme style sheets on an ancestor.
        const string editorDarkStyleSheetNamePrefix = "DefaultCommonDark";
        const string editorLightStyleSheetNamePrefix = "DefaultCommonLight";

        VisualElement? watchedRoot;
        EditorTheme? lastTheme;
#endif

        protected override void RegisterCallbacksOnTarget()
        {
#if UNITY_EDITOR
            target.RegisterCallback<AttachToPanelEvent>(OnAttachedToPanel);
            target.RegisterCallback<DetachFromPanelEvent>(OnDetachedFromPanel);

            if (target.panel != null)
                Attach(target.panel);
#endif
        }

        protected override void UnregisterCallbacksFromTarget()
        {
#if UNITY_EDITOR
            target.UnregisterCallback<AttachToPanelEvent>(OnAttachedToPanel);
            target.UnregisterCallback<DetachFromPanelEvent>(OnDetachedFromPanel);

            Detach();
#endif
        }

#if UNITY_EDITOR
        void OnAttachedToPanel(AttachToPanelEvent evt) => Attach(evt.destinationPanel);

        void OnDetachedFromPanel(DetachFromPanelEvent evt) => Detach();

        void Attach(IPanel panel)
        {
            // A theme swap (such as the UI Builder canvas theme) restyles the panel root, whose :root variables send this event.
            watchedRoot = panel.visualTree;
            watchedRoot.RegisterCallback<CustomStyleResolvedEvent>(OnRootStyleResolved);

            UpdateTheme();
        }

        void Detach()
        {
            watchedRoot?.UnregisterCallback<CustomStyleResolvedEvent>(OnRootStyleResolved);
            watchedRoot = null;
            lastTheme = null;
        }

        void OnRootStyleResolved(CustomStyleResolvedEvent evt) => UpdateTheme();

        void UpdateTheme()
        {
            EditorTheme editorTheme = EditorTheme.none;
            if (target.panel?.contextType == ContextType.Editor)
                editorTheme = FindStyleSheetTheme() ?? (UnityEditor.EditorGUIUtility.isProSkin ? EditorTheme.dark : EditorTheme.light);

            if (lastTheme == editorTheme)
                return;

            lastTheme = editorTheme;
            OnThemeChanged(editorTheme);
        }

        EditorTheme? FindStyleSheetTheme()
        {
            for (VisualElement? element = target; element != null; element = element.hierarchy.parent)
            {
                VisualElementStyleSheetSet styleSheets = element.styleSheets;
                for (int i = 0; i < styleSheets.count; i++)
                {
                    string name = styleSheets[i].name;
                    if (name.StartsWith(editorDarkStyleSheetNamePrefix, StringComparison.Ordinal))
                        return EditorTheme.dark;
                    if (name.StartsWith(editorLightStyleSheetNamePrefix, StringComparison.Ordinal))
                        return EditorTheme.light;
                }
            }

            return null;
        }
#endif

        protected virtual void OnThemeChanged(EditorTheme editorTheme) => onThemeChanged?.Invoke(editorTheme);
    }
}
