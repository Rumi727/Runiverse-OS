#nullable enable
namespace RuniOS.Editor.IMGUI.Sounds
{
    sealed class PlaybackStartTimePopup : PopupWindowContent
    {
        const float padding = 4;

        public PlaybackStartTimePopup(PlaybackController controller) => this.controller = controller;

        readonly PlaybackController controller;

        public override Vector2 GetWindowSize() => new Vector2(200, EditorGUIUtility.singleLineHeight + (padding * 2));

        public override void OnGUI(Rect rect)
        {
            rect = new Rect(rect.x + padding, rect.y + padding, rect.width - (padding * 2), EditorGUIUtility.singleLineHeight);

            BeginLabelWidth(100);
            EditorGUI.BeginChangeCheck();

            controller.startTime = EditorGUI.DoubleField(rect, TempContent(GetTextOrKey("runios-editor:inspector.runi_audio_source.transport.start_time")), controller.startTime);

            // The play button in the inspector shows whether a start time is set.
            if (EditorGUI.EndChangeCheck())
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();

            EndLabelWidth();
        }
    }
}
