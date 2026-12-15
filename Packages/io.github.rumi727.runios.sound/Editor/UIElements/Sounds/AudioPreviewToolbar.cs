#nullable enable
using RuniOS.Sounds;
using RuniOS.UIElements;
using System.Diagnostics.CodeAnalysis;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace RuniOS.Editor.UIElements.Sounds
{
    public abstract class AudioPreviewToolbar : VisualElement
    {
        public const string ussClassName = "runios-audio-preview-toolbar";
        public const string buttonUssClassName = ussClassName + "__button";
        public const string iconUssClassName = ussClassName + "__icon";
        public const string volumeUssClassName = ussClassName + "__volume";

        static ThemeStyleSheet controlStyle
        {
            get
            {
                if (_controlStyle == null)
                    _controlStyle = Resources.Load<ThemeStyleSheet>("RuniOS/Editor/Sounds/UI Elements/ROS Control Style");

                return _controlStyle;
            }
        }
        static ThemeStyleSheet? _controlStyle;

        static ThemeStyleSheet editorTheme
        {
            get
            {
                if (_editorTheme == null)
                    _editorTheme = Resources.Load<ThemeStyleSheet>("RuniOS/Editor/Sounds/UI Elements/Editor/ROS Editor Theme");

                return _editorTheme;
            }
        }
        static ThemeStyleSheet? _editorTheme;

        public IAudioPlayer? player { get; set; }

        IPlayControl? playControl => player as IPlayControl;
        IStoppable? stoppable => player as IStoppable;
        ILoopable? loopable => player as ILoopable;

        public ToolbarToggle playElement { get; }
        public ToolbarToggle autoPlayElement { get; }
        public ToolbarToggle loopElement { get; }

        readonly Image followIcon;
        public ToolbarMenu followElement { get; }

        public Slider volumeSlider { get; }

        // ReSharper disable once ValueParameterNotUsed
        [DisallowNull]
        protected virtual bool? isAutoPlay
        {
            get => null;
            set { }
        }

        protected virtual bool? isFollowing => null;

        protected AudioPreviewToolbar()
        {
            this.AddManipulator(new DefaultStyleManipulator(UIElementsUtility.rosControlStyle, UIElementsUtility.rosEditorTheme));
            this.AddManipulator(new DefaultStyleManipulator(controlStyle, editorTheme));
            AddToClassList(ussClassName);

            playElement = CreateToggle("play", "Play");
            playElement.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue)
                    playControl?.Play();
                else
                    stoppable?.Stop();
            });

            autoPlayElement = CreateToggle("auto-play", "preAudioAutoPlayOff");
            autoPlayElement.RegisterValueChangedCallback(evt => isAutoPlay = evt.newValue);

            loopElement = CreateToggle("loop", "preAudioLoopOff");
            loopElement.RegisterValueChangedCallback(evt => loopable?.loop = evt.newValue);

            followElement = new ToolbarMenu { name = "follow" };
            followElement.AddToClassList(buttonUssClassName);
            followIcon = new Image { pickingMode = PickingMode.Ignore };
            followIcon.AddToClassList(iconUssClassName);
            followElement.Insert(0, followIcon);
            Add(followElement);

            volumeSlider = new Slider(0, 1) { name = "volume" };
            volumeSlider.AddToClassList(volumeUssClassName);
            volumeSlider.RegisterValueChangedCallback(evt => player?.volume = evt.newValue);
            Add(volumeSlider);

            playElement.AddText("runios-editor:gui.play", x => playElement.tooltip = x);
            autoPlayElement.AddText("runios-editor:gui.auto_play", x => autoPlayElement.tooltip = x);
            loopElement.AddText("runios-editor:gui.loop", x => loopElement.tooltip = x);
            followElement.AddText("runios-editor:gui.follow", x => followElement.tooltip = x);

            this.AddManipulator(new LocalizationManipulator(OnLanguageChanged));
            schedule.Execute(Update).Every(0);
        }

        ToolbarToggle CreateToggle(string name, string iconName)
        {
            ToolbarToggle toggle = new() { name = name };
            toggle.AddToClassList(buttonUssClassName);

            Image icon = new() { image = EditorGUIUtility.IconContent(iconName).image, pickingMode = PickingMode.Ignore };
            icon.AddToClassList(iconUssClassName);
            toggle.Add(icon);

            Add(toggle);
            return toggle;
        }

        protected abstract void CreateFollowMode(ToolbarMenu menu);

        void OnLanguageChanged()
        {
            followElement.menu.ClearItems();
            CreateFollowMode(followElement);
        }

        void Update()
        {
            if (player == null)
                return;

            playElement.SetValueWithoutNotify(player.isPlaying);
            playElement.enabledSelf = (!player.isPlaying && playControl != null) || (player.isPlaying && stoppable != null);

            autoPlayElement.style.display = isAutoPlay != null ? StyleKeyword.Null : DisplayStyle.None;
            if (isAutoPlay != null)
                autoPlayElement.SetValueWithoutNotify(isAutoPlay ?? false);

            loopElement.style.display = loopable != null ? StyleKeyword.Null : DisplayStyle.None;
            if (loopable != null)
                loopElement.SetValueWithoutNotify(loopable?.loop ?? false);

            followElement.style.display = isFollowing != null ? StyleKeyword.Null : DisplayStyle.None;
            if (isFollowing != null)
                followIcon.image = EditorGUIUtility.IconContent(isFollowing ?? false ? "Linked" : "Unlinked").image;

            volumeSlider.SetValueWithoutNotify(player.volume);

            int shown = (int)(player.volume * 100).Floor();
            if (!volumeSlider.value.Approximately(shown))
                volumeSlider.tooltip = $"{GetTextOrKey("runios-editor:gui.volume")}: {shown}";
        }
    }
}
