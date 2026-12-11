#nullable enable
using RuniOS.Editor.NBS;
using RuniOS.Editor.UIElements.Sounds;
using RuniOS.UIElements.NBS;
using System.Diagnostics.CodeAnalysis;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace RuniOS.Editor.UIElements.NBS
{
    public class NBSPreviewToolbar : AudioPreviewToolbar
    {
        public new const string ussClassName = "runios-nbs-preview-toolbar";

        [DisallowNull]
        protected override bool? isAutoPlay
        {
            get => NBSPreview.autoPlay;
            set => NBSPreview.autoPlay = value.Value;
        }

        protected override bool? isFollowing => NBSNoteGridView.followMode != NBSFollowMode.none;

        public NBSPreviewToolbar() => AddToClassList(ussClassName);

        protected override void CreateFollowMode(ToolbarMenu followElement)
        {
            AddFollowItem(NBSFollowMode.none, "runios-editor:gui.follow.none");
            AddFollowItem(NBSFollowMode.tickByTick, "runios-editor:gui.follow.tick");
            AddFollowItem(NBSFollowMode.pageByPage, "runios-editor:gui.follow.page");
            AddFollowItem(NBSFollowMode.frameByFrame, "runios-editor:gui.follow.frame");

            void AddFollowItem(NBSFollowMode mode, string key) =>
                followElement.menu.AppendAction(GetTextOrKey(key), _ => NBSNoteGridView.followMode = mode, _ => NBSNoteGridView.followMode == mode ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
        }
    }
}
