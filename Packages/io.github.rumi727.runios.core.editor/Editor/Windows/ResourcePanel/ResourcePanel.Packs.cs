#nullable enable
using Cysharp.Threading.Tasks;
using RuniOS.IO;
using RuniOS.Resource;
using RuniOS.UIElements;
using UnityEngine.UIElements;

namespace RuniOS.Editor.Windows
{
    public sealed partial class ResourcePanel
    {
        public const string packNameUssClassName = ussClassName + "__pack-name";
        public const string packToggleUssClassName = ussClassName + "__pack-toggle";
        public const string packLabelUssClassName = ussClassName + "__pack-label";
        public const string invalidPackLabelUssClassName = packLabelUssClassName + "--invalid";
        public const string countUssClassName = ussClassName + "__count";
        public const string requiredUssClassName = ussClassName + "__required";



        MultiColumnTreeView? packTree;
        Button? removePackButton;

        // 행 id는 이 목록의 인덱스입니다. 다시 만들 때마다 비우고 채웁니다.
        readonly List<PackRow> packRows = [];
        readonly List<TreeViewItemData<PackRow>> packItems = [];
        int enabledPackCount;



        void CreatePacks(VisualElement root)
        {
            Foldout packsFoldout = root.Q<Foldout>("packs-foldout");
            packsFoldout.AddText("runios-editor:control_panel.resource.packs", x => packsFoldout.text = x);

            Label sessionNote = root.Q<Label>("packs-session-note");
            sessionNote.AddText("runios-editor:control_panel.resource.packs.session_only", x => sessionNote.text = x);

            Button addButton = root.Q<Button>("add-pack-button");
            addButton.AddText("runios-editor:control_panel.resource.packs.add", x => addButton.text = x);
            // 클릭 이벤트를 처리하는 도중에 모달 폴더 선택 창을 띄우면 UI Toolkit의 포커스 이벤트가 처리되지 못하고 남아
            // "FocusController has unprocessed focus events" 경고가 나므로, 이벤트 처리가 끝난 뒤에 띄웁니다.
            addButton.clicked += () => EditorApplication.delayCall += AddPack;

            Button removeButton = removePackButton = root.Q<Button>("remove-pack-button");
            removeButton.AddText("runios-editor:control_panel.resource.packs.remove", x => removeButton.text = x);
            removeButton.clicked += RemoveSelectedPack;

            MultiColumnTreeView tree = packTree = root.Q<MultiColumnTreeView>("pack-tree");
            Columns columns = tree.columns;

            Column nameColumn = columns["name"];
            nameColumn.makeCell = MakePackNameCell;
            nameColumn.bindCell = BindPackNameCell;
            tree.AddText("runios-editor:control_panel.resource.packs.name", x => nameColumn.title = x);

            Column providedColumn = columns["provided"];
            providedColumn.makeCell = MakeCountCell;
            providedColumn.bindCell = BindProvidedCell;
            tree.AddText("runios-editor:control_panel.resource.packs.provided", x => providedColumn.title = x);

            Column shadowedColumn = columns["shadowed"];
            shadowedColumn.makeCell = MakeCountCell;
            shadowedColumn.bindCell = BindShadowedCell;
            tree.AddText("runios-editor:control_panel.resource.packs.shadowed", x => shadowedColumn.title = x);

            Column requiredColumn = columns["required"];
            requiredColumn.makeCell = MakeRequiredCell;
            requiredColumn.bindCell = BindRequiredCell;
            tree.AddText("runios-editor:control_panel.resource.packs.required", x => requiredColumn.title = x);

            tree.selectionChanged += _ => UpdateRemovePackButton();
            tree.canStartDrag += CanStartPackDrag;
            tree.dragAndDropUpdate += OnPackDragUpdate;
            tree.handleDrop += OnPackDrop;

            // 패널이 붙어 있는 동안에만 구독해서, 닫힌 탭이 이벤트에 붙잡히지 않게 합니다.
            root.RegisterCallback<AttachToPanelEvent>(_ => ResourceManager.reloadCompletionEvent += RebuildPacks);
            root.RegisterCallback<DetachFromPanelEvent>(_ => ResourceManager.reloadCompletionEvent -= RebuildPacks);

            RebuildPacks();
        }

        void RebuildPacks()
        {
            if (packTree == null)
                return;

            packRows.Clear();
            packItems.Clear();

            // 켜진 팩은 우선순위 순서(0번이 가장 높음)대로, 그 뒤에 로드만 된 팩을 둡니다.
            IReadOnlyList<PackIdentifier> enabledIdentifiers = ResourcePack.enabledPackIdentifiers;
            for (int i = 0; i < enabledIdentifiers.Count; i++)
            {
                if (ResourcePack.GetLoadedPack(enabledIdentifiers[i]) is { } pack)
                    AddPackRow(pack, true);
            }

            enabledPackCount = packRows.Count;

            foreach (ResourcePack pack in ResourcePack.loadedResourcePacks.Values)
            {
                if (FindPackRow(pack) == null)
                    AddPackRow(pack, false);
            }

            CountPackAssets();

            packTree.SetRootItems(packItems);
            packTree.Rebuild();

            UpdateRemovePackButton();
        }

        void AddPackRow(ResourcePack pack, bool enabled)
        {
            PackRow row = new PackRow(pack, enabled);
            packItems.Add(new TreeViewItemData<PackRow>(packRows.Count, row));
            packRows.Add(row);
        }

        PackRow? FindPackRow(ResourcePack pack)
        {
            for (int i = 0; i < packRows.Count; i++)
            {
                if (packRows[i].pack == pack)
                    return packRows[i];
            }

            return null;
        }

        void CountPackAssets()
        {
            // 레지스트리가 다시 불러오는 중이면 핸들 목록이 바뀌고 있으므로 세지 않고, 리로드가 끝난 뒤 다시 셉니다.
            // reloadCompletionEvent는 ResourceManager.isLoading이 아직 true일 때 발생하므로 레지스트리 상태로 판단합니다.
            foreach (IAssetRegistry registry in AssetRegistryManager.GetAll())
            {
                if (registry.isLoading)
                    return;
            }

            for (int i = 0; i < packRows.Count; i++)
            {
                packRows[i].providedCount = 0;
                packRows[i].shadowedCount = 0;
            }

            foreach (IAssetRegistry registry in AssetRegistryManager.GetAll())
            {
                // 파일 하나에서 로드하는 핸들만 출처 팩을 알 수 있습니다. 팩 루트와 같은 프로바이더를 쓰는 팩이 출처입니다.
                foreach (IAssetHandle handle in registry.handles)
                {
                    if (handle is IFileAssetHandle fileHandle && FindPackRowByProvider(fileHandle.node.provider) is { } row)
                        row.providedCount++;
                }

                if (registry is IAssetRegistryDiagnostics diagnostics)
                {
                    IReadOnlyList<ShadowedAsset> shadowedAssets = diagnostics.shadowedAssets;
                    for (int i = 0; i < shadowedAssets.Count; i++)
                    {
                        if (FindPackRow(shadowedAssets[i].resourcePack) is { } row)
                            row.shadowedCount++;
                    }
                }
            }
        }

        PackRow? FindPackRowByProvider(IIOProvider provider)
        {
            for (int i = 0; i < packRows.Count; i++)
            {
                if (packRows[i].pack.rootFolder.provider == provider)
                    return packRows[i];
            }

            return null;
        }

        static string GetPackDisplayName(ResourcePack pack) => string.IsNullOrEmpty(pack.metaData.name) ? pack.identifier.ToString() : pack.metaData.name;

        PackRow? GetPackRow(int index) => packTree != null ? packRows[packTree.GetIdForIndex(index)] : null;

        VisualElement MakePackNameCell()
        {
            VisualElement cell = new VisualElement();
            cell.AddToClassList(packNameUssClassName);

            Toggle toggle = new Toggle();
            toggle.AddToClassList(packToggleUssClassName);
            toggle.RegisterValueChangedCallback(OnPackToggleChanged);
            cell.Add(toggle);

            Label label = new Label();
            label.AddToClassList(packLabelUssClassName);
            cell.Add(label);

            return cell;
        }

        void BindPackNameCell(VisualElement cell, int index)
        {
            if (GetPackRow(index) is not { } row)
                return;

            Toggle toggle = (Toggle)cell[0];
            toggle.userData = row;
            toggle.SetValueWithoutNotify(row.enabled);
            toggle.SetEnabled(!row.isRequired);

            Label label = (Label)cell[1];
            label.text = row.displayName;
            label.tooltip = row.pack.identifier.ToString();
            label.EnableInClassList(invalidPackLabelUssClassName, !row.pack.isValid);
        }

        static VisualElement MakeCountCell()
        {
            Label label = new Label();
            label.AddToClassList(countUssClassName);

            return label;
        }

        void BindProvidedCell(VisualElement cell, int index) => ((Label)cell).text = GetPackRow(index)?.providedCount?.ToString() ?? "—";

        void BindShadowedCell(VisualElement cell, int index) => ((Label)cell).text = GetPackRow(index)?.shadowedCount?.ToString() ?? "—";

        static VisualElement MakeRequiredCell()
        {
            Label label = new Label();
            label.AddToClassList(requiredUssClassName);

            return label;
        }

        void BindRequiredCell(VisualElement cell, int index)
        {
            Label label = (Label)cell;
            bool isRequired = GetPackRow(index)?.isRequired ?? false;

            label.text = isRequired ? label.GetTextOrKey("runios-editor:control_panel.resource.packs.required.badge") : string.Empty;
            label.tooltip = isRequired ? label.GetTextOrKey("runios-editor:control_panel.resource.packs.required.tooltip") : string.Empty;
        }

        void OnPackToggleChanged(ChangeEvent<bool> evt)
        {
            if (evt.target is not Toggle { userData: PackRow row })
                return;

            if (evt.newValue)
                ResourcePack.EnablePack(row.pack.identifier, 0);
            else
                ResourcePack.DisablePack(row.pack.identifier);

            ApplyPackChanges();
        }

        void AddPack()
        {
            string path = EditorUtility.OpenFolderPanel(GetTextOrKey("runios-editor:control_panel.resource.packs.add.title"), string.Empty, string.Empty);
            if (string.IsNullOrEmpty(path))
                return;

            PhysicalPath physicalPath = PhysicalPath.From(path);
            PackIdentifier identifier = PackIdentifier.CreateByPath(physicalPath);

            // 이미 로드된 폴더를 다시 고르면 새로 만들지 않고 켜기만 합니다.
            if (ResourcePack.GetLoadedPack(identifier) == null)
                ResourcePack.Create(physicalPath);

            ResourcePack.EnablePack(identifier, 0);
            ApplyPackChanges();
        }

        void RemoveSelectedPack()
        {
            if (packTree?.selectedItem is not PackRow { isRequired: false } row)
                return;

            row.pack.Dispose();
            ApplyPackChanges();
        }

        void UpdateRemovePackButton() => removePackButton?.SetEnabled(packTree?.selectedItem is PackRow { isRequired: false });

        // 순서와 활성 상태는 바로 보여 주고, 에셋 수는 리로드가 끝나면 reloadCompletionEvent에서 다시 셉니다.
        void ApplyPackChanges()
        {
            RebuildPacks();
            ResourceManager.Reload().Forget();
        }

        // 켜진 팩만 순서를 바꿀 수 있습니다. 필수 팩은 리로드 때 자리를 다시 잡으므로 옮기지 않습니다.
        bool CanStartPackDrag(CanStartDragArgs args) => args.id >= 0 && args.id < packRows.Count && packRows[args.id] is { enabled: true, isRequired: false };

        DragVisualMode OnPackDragUpdate(HandleDragAndDropArgs args) => GetPackDropIndex(args) >= 0 ? DragVisualMode.Move : DragVisualMode.Rejected;

        DragVisualMode OnPackDrop(HandleDragAndDropArgs args)
        {
            int index = GetPackDropIndex(args);
            if (index < 0 || packTree?.selectedItem is not PackRow row)
                return DragVisualMode.Rejected;

            // 빼낸 뒤 넣으므로 아래로 옮길 때는 자기 자리만큼 한 칸 당깁니다.
            int oldIndex = packRows.IndexOf(row);
            if (oldIndex < index)
                index--;

            if (oldIndex != index)
            {
                ResourcePack.DisablePack(row.pack.identifier);
                ResourcePack.EnablePack(row.pack.identifier, index);

                ApplyPackChanges();
            }

            return DragVisualMode.Move;
        }

        // 이 트리에서 시작한 드래그를 켜진 팩 사이에 놓을 때만 위치를 돌려주고, 아니면 -1을 돌려줍니다.
        // 다른 팩 위에 놓아 자식으로 만드는 것은 아직 종속 팩이 없으므로 막습니다.
        int GetPackDropIndex(HandleDragAndDropArgs args)
        {
            if (packTree == null || args.dragAndDropData.source != packTree)
                return -1;

            if (args.dropPosition == DragAndDropPosition.OverItem || args.parentId != -1)
                return -1;

            // 지금은 팩이 모두 최상위라 줄 번호(insertAtIndex)가 곧 순서입니다.
            // childIndex는 마지막 줄 아래처럼 다음 항목이 없는 위치에서 형제 계산 결과에 따라 -1이 될 수 있어 쓰지 않습니다.
            int index = args.insertAtIndex;

            // 목록 아래 빈 곳에 놓으면 켜진 팩의 맨 끝으로 옮깁니다.
            if (args.dropPosition == DragAndDropPosition.OutsideItems)
                index = index > 0 ? enabledPackCount : 0;

            return index >= 0 && index <= enabledPackCount ? index : -1;
        }



        sealed class PackRow(ResourcePack pack, bool enabled)
        {
            public ResourcePack pack { get; } = pack;

            public bool enabled { get; } = enabled;
            public bool isRequired => pack.requiredSort != RequiredPackSort.NotRequired;

            public string displayName => GetPackDisplayName(pack);

            // 아직 세지 않았으면 null입니다.
            public int? providedCount { get; set; }
            public int? shadowedCount { get; set; }
        }
    }
}
