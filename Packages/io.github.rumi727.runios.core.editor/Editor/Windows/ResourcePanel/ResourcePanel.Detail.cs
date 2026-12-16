#nullable enable
using RuniOS.Resource;
using RuniOS.UIElements;
using UnityEngine.UIElements;

namespace RuniOS.Editor.Windows
{
    public sealed partial class ResourcePanel
    {
        public const string detailNodeUssClassName = ussClassName + "__detail-node";
        public const string detailNodeLabelUssClassName = detailNodeUssClassName + "-label";
        public const string detailNodeInfoUssClassName = detailNodeUssClassName + "-info";
        public const string detailNodeCountUssClassName = detailNodeUssClassName + "-count";



        VisualElement? detailEmpty;
        VisualElement? detailContent;

        Label? detailTitle;
        Label? detailRetiredNote;
        Label? detailRegistry;
        Label? detailStatus;
        Label? detailSource;
        Label? detailShadowed;
        Label? detailScopes;
        Label? detailUnload;

        VisualElement? callSitesPane;
        VisualElement? historyPane;
        int detailTabIndex;

        TreeView? historyTree;
        readonly List<TreeViewItemData<DetailNode>> historyItems = [];

        // 상세에 보이는 핸들 행입니다. 레지스트리 행을 고르거나 아무것도 고르지 않으면 null입니다.
        HandleRow? detailRow;

        // 이력은 100ms마다 바뀌었는지만 보고, 바뀌었을 때만 다시 만듭니다.
        int detailHistoryCount = -1;
        AssetHandleEvent detailHistoryLast;



        void CreateDetail(VisualElement root)
        {
            Label emptyLabel = root.Q<Label>("detail-empty");
            emptyLabel.AddText("runios-editor:control_panel.resource.detail.empty", x => emptyLabel.text = x);
            detailEmpty = emptyLabel;

            detailContent = root.Q("detail-content");
            detailTitle = root.Q<Label>("detail-title");

            Label retiredNote = detailRetiredNote = root.Q<Label>("detail-retired-note");
            retiredNote.AddText("runios-editor:control_panel.resource.handles.retired.tooltip", x => retiredNote.text = retiredNote.tooltip = x);

            detailRegistry = CreateDetailRow(root, "registry", "runios-editor:control_panel.resource.detail.registry");
            detailStatus = CreateDetailRow(root, "status", "runios-editor:control_panel.resource.handles.status");
            detailSource = CreateDetailRow(root, "source", "runios-editor:control_panel.resource.handles.source");
            detailShadowed = CreateDetailRow(root, "shadowed", "runios-editor:control_panel.resource.detail.shadowed");
            detailScopes = CreateDetailRow(root, "scopes", "runios-editor:control_panel.resource.handles.scopes");
            detailUnload = CreateDetailRow(root, "unload", "runios-editor:control_panel.resource.handles.unload");

            callSitesPane = root.Q("call-sites-pane");
            historyPane = root.Q("history-pane");

            ToggleButtonGroup tabGroup = new ToggleButtonGroup(new ToggleButtonGroupState(1UL << detailTabIndex, 2)) { isMultipleSelection = false, allowEmptySelection = false };
            Button callSitesButton = new Button();
            callSitesButton.AddText("runios-editor:control_panel.resource.detail.call_sites", x => callSitesButton.text = x);
            tabGroup.Add(callSitesButton);

            Button historyButton = new Button();
            historyButton.AddText("runios-editor:control_panel.resource.detail.history", x => historyButton.text = x);
            tabGroup.Add(historyButton);

            // 생성자에 넘긴 상태는 버튼이 없을 때 들어가 버튼 모양에 반영되지 않고, 버튼을 추가할 때도 값이 같으면 다시 그리지 않으므로 버튼을 다 넣은 뒤 다시 넣습니다.
            tabGroup.SetValueWithoutNotify(new ToggleButtonGroupState(1UL << detailTabIndex, 2));

            tabGroup.RegisterValueChangedCallback(evt =>
            {
                detailTabIndex = evt.newValue[1] ? 1 : 0;
                UpdateDetailTab();
            });
            root.Q("detail-tab-bar").Add(tabGroup);

            CreateCallSites(root);

            Label historyNote = root.Q<Label>("history-note");
            historyNote.AddText("runios-editor:control_panel.resource.detail.history.note", x => historyNote.text = historyNote.tooltip = x);

            TreeView history = historyTree = root.Q<TreeView>("history-tree");
            history.makeItem = MakeDetailNodeCell;
            history.bindItem = (element, index) => BindDetailNodeCell(element, history.GetItemDataForIndex<DetailNode>(index));
            history.itemsChosen += OpenDetailNodeSource;

            UpdateDetailTab();
            SetDetailRow(null);
        }

        static Label CreateDetailRow(VisualElement root, string name, string key)
        {
            Label keyLabel = root.Q<Label>("detail-" + name + "-key");
            keyLabel.AddText(key, x => keyLabel.text = x);

            return root.Q<Label>("detail-" + name);
        }

        void UpdateDetailTab()
        {
            if (callSitesPane == null || historyPane == null)
                return;

            callSitesPane.style.display = detailTabIndex == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            historyPane.style.display = detailTabIndex == 1 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // 트리를 다시 만든 뒤에도 불립니다. 리로드로 행이 바뀌었으면 같은 자리를 골라 두었어도 다른 핸들이므로 새로 보여 줍니다.
        void SetDetailRow(HandleRow? row)
        {
            if (row is { isRegistry: true })
                row = null;

            if (row == detailRow && row != null)
                return;

            detailRow = row;
            if (detailEmpty == null || detailContent == null)
                return;

            detailEmpty.style.display = row == null ? DisplayStyle.Flex : DisplayStyle.None;
            detailContent.style.display = row == null ? DisplayStyle.None : DisplayStyle.Flex;

            if (row != null)
            {
                detailTitle!.text = detailTitle.tooltip = row.text;
                detailRetiredNote!.style.display = row.isRetired ? DisplayStyle.Flex : DisplayStyle.None;
                detailRegistry!.text = row.registry?.registryId.ToString() ?? "—";
                detailSource!.text = detailSource.tooltip = row.sourceText ?? "—";
                detailShadowed!.text = detailShadowed.tooltip = GetShadowedPacksText(row);
                detailRegistry!.tooltip = detailRegistry.text;
            }

            RebuildCallSites();

            detailHistoryCount = -1;
            RefreshDetail();
        }

        // 이 에셋을 가지고 있었지만 출처 팩에 가려진 팩들입니다. 선택할 때 한 번만 만듭니다.
        static string GetShadowedPacksText(HandleRow row)
        {
            if (row.identifier is not { } identifier || row.registry is not IAssetRegistryDiagnostics diagnostics)
                return "—";

            string? text = null;
            IReadOnlyList<ShadowedAsset> shadowedAssets = diagnostics.shadowedAssets;
            for (int i = 0; i < shadowedAssets.Count; i++)
            {
                if (shadowedAssets[i].assetId != identifier)
                    continue;

                string name = GetPackDisplayName(shadowedAssets[i].resourcePack);
                text = text == null ? name : text + ", " + name;
            }

            return text ?? "—";
        }

        void RefreshDetail()
        {
            if (detailRow == null)
                return;

            IAssetHandleDiagnostics? diagnostics = detailRow.diagnostics;
            string? stateKey = GetHandleStateKey(GetHandleState(diagnostics));

            detailStatus!.text = stateKey != null ? detailStatus.GetTextOrKey(stateKey) : "—";
            detailScopes!.text = diagnostics != null ? detailRow.GetScopeCountText() : "—";

            string remainingFrames = detailRow.GetRemainingUnloadFramesText();
            detailUnload!.text = remainingFrames.Length > 0 ? remainingFrames : "—";

            IReadOnlyList<AssetHandleEvent> history = diagnostics != null ? diagnostics.history : Array.Empty<AssetHandleEvent>();
            AssetHandleEvent last = history.Count > 0 ? history[^1] : default;
            if (history.Count != detailHistoryCount || last != detailHistoryLast)
            {
                detailHistoryCount = history.Count;
                detailHistoryLast = last;

                RebuildHistory(history);
            }
        }

        // 최신 이벤트가 위에 오게 합니다. 로드 시작은 요청한 곳의 스택을 자식으로 가집니다.
        void RebuildHistory(IReadOnlyList<AssetHandleEvent> history)
        {
            if (historyTree == null)
                return;

            int id = 0;
            historyItems.Clear();
            for (int i = history.Count - 1; i >= 0; i--)
            {
                AssetHandleEvent item = history[i];
                DetailNode node = new DetailNode(item.time.ToString("F3") + "s  " + GetTextOrKey(GetHistoryKindKey(item.kind)), null, 0)
                {
                    info = "#" + item.frame
                };

                if (item.stackTrace != null)
                    AddStackFrameNodes(node, item.stackTrace);

                historyItems.Add(ToTreeViewItem(node, ref id));
            }

            historyTree.SetRootItems(historyItems);
            historyTree.Rebuild();
        }

        static string GetHistoryKindKey(AssetHandleEventKind kind) => kind switch
        {
            AssetHandleEventKind.loadStarted => "runios-editor:control_panel.resource.detail.history.load_started",
            AssetHandleEventKind.loadSucceeded => "runios-editor:control_panel.resource.detail.history.load_succeeded",
            AssetHandleEventKind.loadFailed => "runios-editor:control_panel.resource.detail.history.load_failed",
            AssetHandleEventKind.unloadScheduled => "runios-editor:control_panel.resource.detail.history.unload_scheduled",
            AssetHandleEventKind.unloadCanceled => "runios-editor:control_panel.resource.detail.history.unload_canceled",
            AssetHandleEventKind.unloaded => "runios-editor:control_panel.resource.detail.history.unloaded",
            _ => kind.ToString()
        };

        static VisualElement MakeDetailNodeCell()
        {
            VisualElement cell = new VisualElement();
            cell.AddToClassList(detailNodeUssClassName);

            Label label = new Label();
            label.AddToClassList(detailNodeLabelUssClassName);
            cell.Add(label);

            Label info = new Label();
            info.AddToClassList(detailNodeInfoUssClassName);
            cell.Add(info);

            Label count = new Label();
            count.AddToClassList(detailNodeCountUssClassName);
            cell.Add(count);

            return cell;
        }

        static void BindDetailNodeCell(VisualElement cell, DetailNode node)
        {
            Label label = (Label)cell[0];
            label.text = node.text;
            label.tooltip = node.file != null ? node.file + ":" + node.line : node.text;

            ((Label)cell[1]).text = node.info ?? string.Empty;
            ((Label)cell[2]).text = node.countText ?? string.Empty;
        }

        static TreeViewItemData<DetailNode> ToTreeViewItem(DetailNode node, ref int id)
        {
            int nodeId = id++;
            if (node.children == null)
                return new TreeViewItemData<DetailNode>(nodeId, node);

            List<TreeViewItemData<DetailNode>> children = new List<TreeViewItemData<DetailNode>>(node.children.Count);
            for (int i = 0; i < node.children.Count; i++)
                children.Add(ToTreeViewItem(node.children[i], ref id));

            return new TreeViewItemData<DetailNode>(nodeId, node, children);
        }



        // 호출 위치 트리와 이력 트리의 한 줄입니다. 트리를 다시 만들 때만 만들어지므로 표시할 글자를 미리 만들어 둡니다.
        sealed class DetailNode(string text, string? file, int line)
        {
            public string text { get; } = text;
            public string? info { get; set; }

            // 소스 위치가 없으면 null입니다. 더블클릭하면 이 위치를 엽니다.
            public string? file { get; } = file;
            public int line { get; } = line;

            // 호출 위치 트리에서 같은 프레임을 합칠 때 메서드와 줄로 비교합니다.
            public System.Reflection.MethodBase? method { get; init; }

            // 호출 위치 트리에서 이 경로를 지난 스코프 수입니다. 이력 트리에서는 쓰지 않습니다.
            public int count { get; set; }
            public string? countText { get; set; }

            public List<DetailNode>? children { get; set; }
        }
    }
}
