---
name: uss-theme
description: Mandatory project rules for splitting UI Toolkit styles between base and theme USS, and for USS selector pitfalls. Use before writing, editing, or reviewing any .uss or .tss file, or styling a UI Toolkit control.
---

# USS Theme Separation

- Styles belong to the package that owns the control. Each package keeps its own theme pair under its `Resources/RuniOS/<area>/UI Elements/` folder (for editor-only styles in a package that also has runtime code, the `Resources` folder goes under `Editor/`; an editor-only package such as `io.github.rumi727.runios.core.editor` uses its root `Resources`): `ROS Control Style.tss` and `Editor/ROS Editor Theme.tss`, which import only that package's USS. Never import another package's USS from a TSS.
- Each control's styles are split into a base USS imported by its package's control style TSS and theme USS files imported by its package's theme TSS (for example `Editor/... Style.uss` imported by `Editor/ROS Editor Theme.tss`).
- A control outside `io.github.rumi727.runios.uielements` keeps the uielements pair (`UIElementsUtility.rosControlStyle`, `UIElementsUtility.rosEditorTheme`) for the shared controls it contains, and attaches its own package's pair with a second `DefaultStyleManipulator`, loaded lazily with `Resources.Load<ThemeStyleSheet>` and cached (follow `EditorUIElementsUtility.rosControlStyle`).
- The base control USS may contain only rules the control cannot work without and whose values every theme is guaranteed to share: structural layout such as `flex-direction`, `flex-grow`/`flex-shrink`, `align-items`, `position` and overlay insets, `display`/`visibility` toggles that implement a state, `overflow`, `white-space`, and text alignment.
- Everything that is a design decision belongs in the theme USS, even when it affects layout: colors, backgrounds, borders, border radius, opacity, images and icons, and sizes, padding, and margins whose values a theme may choose differently.
- When unsure, put the rule in the theme USS. Follow existing base USS files such as `Toolbar Style.uss` and `IO Browser Place Style.uss` as references.
- The control theme file `ROS Control Style.tss` itself contains legacy rules that do not follow this separation. Ignore those rules and do not use them as a reference.
- USS combinators (`>` and descendant) match against the logical parent (`VisualElement.parent`), not the hierarchy parent, while the ancestor filter used before matching is built from the hierarchy. Children added through a custom `contentContainer` have the control itself as their logical parent, and elements moved elsewhere in the hierarchy (such as a popup moved into an overlay) lose their logical ancestors from the hierarchy. Do not select such children with ancestor selectors; have the control add a class to them instead (for example `RuniMenu.childUssClassName`).

## Windows

- A window or panel layout (an `EditorWindow`, or a control panel tab) keeps its UXML and a single USS together in the owning package's `Resources/RuniOS/Editor/<window>/` folder (under `Editor/` if the package also has runtime code). Load them with `Resources.Load` and add the USS directly to the window root's `styleSheets`; windows use no TSS and no base/theme split.
- Use Unity editor color variables (for example `--unity-colors-window-background`) instead of hard-coded colors, so both the light and dark editor skins work.
- Controls a window uses keep their own styles. Do not restyle a control's internals from the window USS; give the control a class or variant instead.
