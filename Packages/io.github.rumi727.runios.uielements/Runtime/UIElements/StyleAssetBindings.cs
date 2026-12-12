#nullable enable
using RuniOS.Resource;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.UIElements.Cursor;

namespace RuniOS.UIElements
{
    /// <summary>
    /// Binds the <c>--ros-*</c> custom USS properties of one element to <see cref="AssetScopeManipulator{TAsset}"/>s.
    /// </summary>
    sealed class StyleAssetBindings
    {
        static readonly CustomStyleProperty<string> backgroundImageProperty = new("--ros-background-image");
        static readonly CustomStyleProperty<string> editorBackgroundImageProperty = new("--ros-editor-background-image");
        static readonly CustomStyleProperty<string> editorDarkBackgroundImageProperty = new("--ros-editor-dark-background-image");

        static readonly CustomStyleProperty<string> cursorProperty = new("--ros-cursor");
        static readonly CustomStyleProperty<string> editorCursorProperty = new("--ros-editor-cursor");
        static readonly CustomStyleProperty<string> editorDarkCursorProperty = new("--ros-editor-dark-cursor");

        static readonly CustomStyleProperty<string> imageProperty = new("--ros-image");
        static readonly CustomStyleProperty<string> editorImageProperty = new("--ros-editor-image");
        static readonly CustomStyleProperty<string> editorDarkImageProperty = new("--ros-editor-dark-image");

        static readonly CustomStyleProperty<string> iconImageProperty = new("--ros-icon-image");
        static readonly CustomStyleProperty<string> editorIconImageProperty = new("--ros-editor-icon-image");
        static readonly CustomStyleProperty<string> editorDarkIconImageProperty = new("--ros-editor-dark-icon-image");

        static readonly ConditionalWeakTable<VisualElement, StyleAssetBindings> bindingsByElement = new();



        readonly VisualElement target;

        // A slot may resolve to either asset type, so both are bound and only the one the registry knows loads.
        AssetScopeManipulator<Texture2D>? backgroundTexture;
        AssetScopeManipulator<VectorImage>? backgroundVector;

        AssetScopeManipulator<Texture2D>? cursorTexture;

        AssetScopeManipulator<Texture2D>? imageTexture;
        AssetScopeManipulator<VectorImage>? imageVector;

        AssetScopeManipulator<Texture2D>? iconTexture;
        AssetScopeManipulator<VectorImage>? iconVector;



        StyleAssetBindings(VisualElement target) => this.target = target;



        public static void Update(VisualElement element, ICustomStyle customStyle)
        {
            Refs background = Refs.Read(customStyle, backgroundImageProperty, editorBackgroundImageProperty, editorDarkBackgroundImageProperty);
            Refs cursor = Refs.Read(customStyle, cursorProperty, editorCursorProperty, editorDarkCursorProperty);
            Refs image = element is Image ? Refs.Read(customStyle, imageProperty, editorImageProperty, editorDarkImageProperty) : default;
            Refs icon = element is Button or Tab ? Refs.Read(customStyle, iconImageProperty, editorIconImageProperty, editorDarkIconImageProperty) : default;

            if (!bindingsByElement.TryGetValue(element, out StyleAssetBindings? bindings))
            {
                if (background.isEmpty && cursor.isEmpty && image.isEmpty && icon.isEmpty)
                    return;

                bindings = new StyleAssetBindings(element);
                bindingsByElement.Add(element, bindings);
            }

            bindings.UpdateBackground(background);
            bindings.UpdateCursor(cursor);
            bindings.UpdateImage(image);
            bindings.UpdateIcon(icon);
        }



        void UpdateBackground(in Refs refs)
        {
            if (refs.isEmpty)
            {
                Remove(ref backgroundTexture);
                Remove(ref backgroundVector);

                return;
            }

            if (backgroundTexture == null)
            {
                backgroundTexture = Add(new AssetScopeManipulator<Texture2D>
                {
                    applyAsset = x => target.style.backgroundImage = Background.FromTexture2D(x),
                    clearAsset = () =>
                    {
                        if (backgroundVector?.currentAssetScope == null)
                            target.style.backgroundImage = StyleKeyword.Null;
                    }
                }, refs);
            }
            else
                SetRefs(backgroundTexture, refs);

            if (backgroundVector == null)
            {
                backgroundVector = Add(new AssetScopeManipulator<VectorImage>
                {
                    applyAsset = x => target.style.backgroundImage = Background.FromVectorImage(x),
                    clearAsset = () =>
                    {
                        if (backgroundTexture?.currentAssetScope == null)
                            target.style.backgroundImage = StyleKeyword.Null;
                    }
                }, refs);
            }
            else
                SetRefs(backgroundVector, refs);
        }

        void UpdateCursor(in Refs refs)
        {
            if (refs.isEmpty)
            {
                Remove(ref cursorTexture);
                return;
            }

            if (cursorTexture == null)
            {
                cursorTexture = Add(new AssetScopeManipulator<Texture2D>
                {
                    applyAsset = x => target.style.cursor = new Cursor { texture = x },
                    clearAsset = () => target.style.cursor = StyleKeyword.Null
                }, refs);
            }
            else
                SetRefs(cursorTexture, refs);
        }

        void UpdateImage(in Refs refs)
        {
            if (refs.isEmpty)
            {
                Remove(ref imageTexture);
                Remove(ref imageVector);

                return;
            }

            if (imageTexture == null)
            {
                imageTexture = Add(new AssetScopeManipulator<Texture2D>
                {
                    applyAsset = x => ((Image)target).image = x,
                    clearAsset = () =>
                    {
                        if (imageVector?.currentAssetScope == null)
                            ((Image)target).image = null;
                    }
                }, refs);
            }
            else
                SetRefs(imageTexture, refs);

            if (imageVector == null)
            {
                imageVector = Add(new AssetScopeManipulator<VectorImage>
                {
                    applyAsset = x => ((Image)target).vectorImage = x,
                    clearAsset = () =>
                    {
                        if (imageTexture?.currentAssetScope == null)
                            ((Image)target).vectorImage = null;
                    }
                }, refs);
            }
            else
                SetRefs(imageVector, refs);
        }

        void UpdateIcon(in Refs refs)
        {
            if (refs.isEmpty)
            {
                Remove(ref iconTexture);
                Remove(ref iconVector);

                return;
            }

            if (iconTexture == null)
            {
                iconTexture = Add(new AssetScopeManipulator<Texture2D>
                {
                    applyAsset = x => SetIconImage(Background.FromTexture2D(x)),
                    clearAsset = () =>
                    {
                        if (iconVector?.currentAssetScope == null)
                            SetIconImage(default);
                    }
                }, refs);
            }
            else
                SetRefs(iconTexture, refs);

            if (iconVector == null)
            {
                iconVector = Add(new AssetScopeManipulator<VectorImage>
                {
                    applyAsset = x => SetIconImage(Background.FromVectorImage(x)),
                    clearAsset = () =>
                    {
                        if (iconTexture?.currentAssetScope == null)
                            SetIconImage(default);
                    }
                }, refs);
            }
            else
                SetRefs(iconVector, refs);
        }

        void SetIconImage(Background value)
        {
            if (target is Button button)
                button.iconImage = value;
            else if (target is Tab tab)
                tab.iconImage = value;
        }



        AssetScopeManipulator<TAsset> Add<TAsset>(AssetScopeManipulator<TAsset> manipulator, in Refs refs) where TAsset : notnull
        {
            SetRefs(manipulator, refs);
            target.AddManipulator(manipulator);

            return manipulator;
        }

        void Remove<TAsset>(ref AssetScopeManipulator<TAsset>? manipulator) where TAsset : notnull
        {
            if (manipulator == null)
                return;

            target.RemoveManipulator(manipulator);
            manipulator = null;
        }

        static void SetRefs<TAsset>(AssetScopeManipulator<TAsset> manipulator, in Refs refs) where TAsset : notnull
        {
            manipulator.assetRef = refs.asset != null ? new AssetRef<TAsset>(Identifier.Parse(refs.asset)) : default;
            manipulator.editorAssetRef = refs.editor != null ? new AssetRef<TAsset>(Identifier.Parse(refs.editor)) : (AssetRef<TAsset>?)null;
            manipulator.editorDarkAssetRef = refs.editorDark != null ? new AssetRef<TAsset>(Identifier.Parse(refs.editorDark)) : (AssetRef<TAsset>?)null;
        }



        readonly record struct Refs(string? asset, string? editor, string? editorDark)
        {
            public bool isEmpty => asset == null && editor == null && editorDark == null;

            public static Refs Read(ICustomStyle customStyle, CustomStyleProperty<string> assetProperty, CustomStyleProperty<string> editorProperty, CustomStyleProperty<string> editorDarkProperty)
            {
                // TryGetValue gives an empty string, not null, for a missing property, so the result decides instead.
                string? asset = customStyle.TryGetValue(assetProperty, out string assetValue) ? assetValue : null;
                string? editor = customStyle.TryGetValue(editorProperty, out string editorValue) ? editorValue : null;
                string? editorDark = customStyle.TryGetValue(editorDarkProperty, out string editorDarkValue) ? editorDarkValue : null;

                return new Refs(asset, editor, editorDark);
            }
        }
    }
}
