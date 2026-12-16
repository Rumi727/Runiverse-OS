#nullable enable
using RuniOS.Resource;
using RuniOS.UIElements;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace RuniOS.Editor.Windows
{
    public sealed partial class ResourcePanel
    {
        public const string handleNameUssClassName = ussClassName + "__handle-name";
        public const string handleLabelUssClassName = ussClassName + "__handle-label";
        public const string registryLabelUssClassName = handleLabelUssClassName + "--registry";
        public const string retiredLabelUssClassName = handleLabelUssClassName + "--retired";
        public const string registryPriorityUssClassName = ussClassName + "__registry-priority";
        public const string statusUssClassName = ussClassName + "__status";
        public const string statusDotUssClassName = ussClassName + "__status-dot";
        public const string statusLabelUssClassName = ussClassName + "__status-label";
        public const string unloadedStatusUssClassName = statusUssClassName + "--unloaded";
        public const string loadingStatusUssClassName = statusUssClassName + "--loading";
        public const string loadedStatusUssClassName = statusUssClassName + "--loaded";
        public const string failedStatusUssClassName = statusUssClassName + "--failed";
        public const string unloadingStatusUssClassName = statusUssClassName + "--unloading";
        public const string unloadBarUssClassName = ussClassName + "__unload-bar";
        public const string unloadBarFillUssClassName = unloadBarUssClassName + "-fill";
        public const string unloadBarLabelUssClassName = unloadBarUssClassName + "-label";



        // 같은 줄의 칩끼리는 하나라도 맞으면 되고, 두 줄은 모두 맞아야 합니다. 아무것도 고르지 않은 줄은 거르지 않습니다.
        // 매 행 비교에 쓰이므로 EditorPrefs에서 CreateGUI 때 한 번 읽어 둡니다.
        HandleStates handleStateFilter;
        HandleOrigins handleOriginFilter;
        [SerializeField] string handleSearch = string.Empty;

        MultiColumnTreeView? handleTree;

        // 행 id는 이 목록의 인덱스입니다. 레지스트리 행 바로 뒤에 그 레지스트리의 핸들 행이 이어집니다.
        // 리로드가 끝날 때만 다시 만들고, 필터는 이 중 어느 행을 트리에 넣을지만 바꿉니다.
        readonly List<HandleRow> handleRows = [];
        readonly List<TreeViewItemData<HandleRow>> handleItems = [];
        readonly List<IAssetRegistry> sortedRegistries = [];

        // 레지스트리 밖 핸들을 고르려고 레지스트리에 있는 핸들을 모아 둡니다. 다시 만들 때만 쓰고 비워서 재사용합니다.
        readonly HashSet<IAssetHandle> registryHandles = [];
        // 마지막으로 다시 만들 때 본 등록 수입니다. 달라지면 레지스트리 밖에서 새 핸들이 등록되었을 수 있습니다.
        long seenRegisteredHandleCount;

        // 정렬할 때마다 트리의 정렬 열을 여기로 옮겨, 비교마다 열거하지 않게 합니다.
        readonly List<SortColumnDescription> handleSortColumns = [];
        Comparison<TreeViewItemData<HandleRow>>? handleComparison;



        void CreateHandles(VisualElement root)
        {
            VisualElement chips = root.Q("status-chips");

            // 버튼 순서가 곧 플래그의 비트 순서입니다.
            ToggleButtonGroup stateGroup = CreateFilterGroup((ulong)handleStateFilter,
                "runios-editor:control_panel.resource.handles.filter.unloaded",
                "runios-editor:control_panel.resource.handles.filter.loading",
                "runios-editor:control_panel.resource.handles.filter.loaded",
                "runios-editor:control_panel.resource.handles.filter.unloading",
                "runios-editor:control_panel.resource.handles.filter.failed");
            stateGroup.RegisterValueChangedCallback(evt =>
            {
                handleStateFilter = (HandleStates)ToFlags(evt.newValue);
                EditorPrefs.SetInt(handleStateFilterPrefsKey, (int)handleStateFilter);
                ApplyHandleFilter();
            });
            chips.Add(stateGroup);

            ToggleButtonGroup originGroup = CreateFilterGroup((ulong)handleOriginFilter,
                "runios-editor:control_panel.resource.handles.filter.current",
                "runios-editor:control_panel.resource.handles.filter.retired",
                "runios-editor:control_panel.resource.handles.filter.standalone");
            originGroup.RegisterValueChangedCallback(evt =>
            {
                handleOriginFilter = (HandleOrigins)ToFlags(evt.newValue);
                EditorPrefs.SetInt(handleOriginFilterPrefsKey, (int)handleOriginFilter);
                ApplyHandleFilter();
            });
            chips.Add(originGroup);

            ToolbarSearchField searchField = root.Q<ToolbarSearchField>("search-field");
            searchField.SetValueWithoutNotify(handleSearch);
            searchField.RegisterValueChangedCallback(evt =>
            {
                handleSearch = evt.newValue;
                ApplyHandleFilter();
            });

            MultiColumnTreeView tree = handleTree = root.Q<MultiColumnTreeView>("handle-tree");
            Columns columns = tree.columns;

            // 기본 정렬은 원본 인덱스로 비교하는데 트리에서 그 의미가 분명하지 않으므로, 레지스트리 안의 핸들만 직접 정렬합니다.
            tree.sortingMode = ColumnSortingMode.Custom;
            tree.columnSortingChanged += ApplyHandleFilter;

            tree.selectionChanged += _ => SetDetailRow(tree.selectedItem as HandleRow);

            Column identifierColumn = columns["identifier"];
            identifierColumn.makeCell = MakeHandleNameCell;
            identifierColumn.bindCell = BindHandleNameCell;
            tree.AddText("runios-editor:control_panel.resource.handles.identifier", x => identifierColumn.title = x);

            Column sourceColumn = columns["source"];
            sourceColumn.makeCell = MakeHandleLabelCell;
            sourceColumn.bindCell = BindHandleSourceCell;
            tree.AddText("runios-editor:control_panel.resource.handles.source", x => sourceColumn.title = x);

            Column statusColumn = columns["status"];
            statusColumn.makeCell = MakeStatusCell;
            statusColumn.bindCell = BindStatusCell;
            tree.AddText("runios-editor:control_panel.resource.handles.status", x => statusColumn.title = x);

            Column scopesColumn = columns["scopes"];
            scopesColumn.makeCell = MakeCountCell;
            scopesColumn.bindCell = BindScopesCell;
            tree.AddText("runios-editor:control_panel.resource.handles.scopes", x => scopesColumn.title = x);

            Column unloadColumn = columns["unload"];
            unloadColumn.makeCell = MakeUnloadCell;
            unloadColumn.bindCell = BindUnloadCell;
            tree.AddText("runios-editor:control_panel.resource.handles.unload", x => unloadColumn.title = x);

            // 패널이 붙어 있는 동안에만 구독해서, 닫힌 탭이 이벤트에 붙잡히지 않게 합니다.
            root.RegisterCallback<AttachToPanelEvent>(_ => ResourceManager.reloadCompletionEvent += RebuildHandles);
            root.RegisterCallback<DetachFromPanelEvent>(_ => ResourceManager.reloadCompletionEvent -= RebuildHandles);

            RebuildHandles();
        }

        static ToggleButtonGroup CreateFilterGroup(ulong flags, params string[] keys)
        {
            ToggleButtonGroup group = new ToggleButtonGroup(new ToggleButtonGroupState(flags, keys.Length)) { isMultipleSelection = true, allowEmptySelection = true };
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                Button button = new Button();
                button.AddText(key, x => button.text = x);
                group.Add(button);
            }

            // 생성자에 넘긴 상태는 버튼이 없을 때 들어가 버튼 모양에 반영되지 않고, 버튼을 추가할 때도 값이 같으면 다시 그리지 않으므로 버튼을 다 넣은 뒤 다시 넣습니다.
            group.SetValueWithoutNotify(new ToggleButtonGroupState(flags, keys.Length));

            return group;
        }

        static ulong ToFlags(ToggleButtonGroupState state)
        {
            ulong flags = 0;
            for (int i = 0; i < state.length; i++)
            {
                if (state[i])
                    flags |= 1UL << i;
            }

            return flags;
        }

        void RebuildHandles()
        {
            // 목록보다 먼저 읽어야, 읽은 뒤에 등록된 핸들이 다음 갱신에서 빠지지 않습니다.
            seenRegisteredHandleCount = ResourceDiagnostics.registeredHandleCount;

            handleRows.Clear();
            registryHandles.Clear();

            sortedRegistries.Clear();
            foreach (IAssetRegistry registry in AssetRegistryManager.GetAll())
                sortedRegistries.Add(registry);

            // 같은 에셋 타입에서는 우선순위가 높은 레지스트리를 먼저 찾으므로 그 순서로 보여 줍니다.
            sortedRegistries.Sort(static (x, y) => y.priority.CompareTo(x.priority));

            for (int i = 0; i < sortedRegistries.Count; i++)
            {
                IAssetRegistry registry = sortedRegistries[i];

                HandleRow registryRow = new HandleRow(registry);
                handleRows.Add(registryRow);

                foreach (KeyValuePair<Identifier, IAssetHandle> pair in registry)
                {
                    handleRows.Add(new HandleRow(registry, pair.Key, pair.Value, HandleOrigins.current, FindSourcePack(pair.Value)));
                    registryRow.handleCount++;

                    registryHandles.Add(pair.Value);
                }

                // 리로드로 빠졌지만 아직 정리되지 않은 핸들은 지금 핸들 뒤에 이어 붙입니다. 누수를 여기서 확인합니다.
                if (registry is IAssetRegistryDiagnostics registryDiagnostics)
                {
                    IReadOnlyList<RetiredAssetHandle> retiredHandles = registryDiagnostics.retiredHandles;
                    for (int j = 0; j < retiredHandles.Count; j++)
                    {
                        if (retiredHandles[j].handle is not { } handle)
                            continue;

                        handleRows.Add(new HandleRow(registry, retiredHandles[j].assetId, handle, HandleOrigins.retired, FindSourcePack(handle)));
                        registryRow.handleCount++;

                        registryHandles.Add(handle);
                    }
                }
            }

            // 레지스트리에도 이전 핸들 목록에도 없는 핸들은 레지스트리 밖에서 직접 만든 핸들입니다.
            HandleRow standaloneRow = new HandleRow(GetTextOrKey("runios-editor:control_panel.resource.handles.standalone"));
            handleRows.Add(standaloneRow);

            IReadOnlyList<IAssetHandle> handles = ResourceDiagnostics.GetHandles();
            for (int i = 0; i < handles.Count; i++)
            {
                IAssetHandle handle = handles[i];
                if (registryHandles.Contains(handle) || handle is not IAssetHandleDiagnostics diagnostics)
                    continue;

                handleRows.Add(new HandleRow(diagnostics, FindSourcePack(handle)));
                standaloneRow.handleCount++;
            }

            registryHandles.Clear();
            ApplyHandleFilter();
        }

        // 파일 하나에서 로드하는 핸들만 출처 팩을 알 수 있습니다. 팩 루트와 같은 프로바이더를 쓰는 팩이 출처입니다.
        static ResourcePack? FindSourcePack(IAssetHandle handle)
        {
            if (handle is not IFileAssetHandle fileHandle)
                return null;

            foreach (ResourcePack pack in ResourcePack.loadedResourcePacks.Values)
            {
                if (pack.rootFolder.provider == fileHandle.node.provider)
                    return pack;
            }

            return null;
        }

        void ApplyHandleFilter()
        {
            if (handleTree == null)
                return;

            bool isFiltering = handleStateFilter != 0 || handleOriginFilter != 0 || !string.IsNullOrEmpty(handleSearch);

            handleSortColumns.Clear();
            foreach (SortColumnDescription description in handleTree.sortedColumns)
                handleSortColumns.Add(description);

            handleItems.Clear();
            for (int i = 0; i < handleRows.Count; i += handleRows[i].handleCount + 1)
            {
                HandleRow registryRow = handleRows[i];
                List<TreeViewItemData<HandleRow>> children = registryRow.children!;
                children.Clear();

                for (int j = i + 1; j <= i + registryRow.handleCount; j++)
                {
                    HandleRow row = handleRows[j];
                    row.isIncluded = MatchesHandleFilter(row);

                    if (row.isIncluded)
                        children.Add(new TreeViewItemData<HandleRow>(j, row));
                }

                // 레지스트리끼리는 우선순위 순서를 유지하고, 레지스트리 안의 핸들만 정렬합니다.
                // 상태처럼 계속 바뀌는 열도 정렬한 시점의 값으로 한 번만 정렬합니다.
                if (handleSortColumns.Count > 0)
                    children.Sort(handleComparison ??= CompareHandleItems);

                // 필터 중에는 맞는 핸들이 없는 레지스트리를 숨깁니다. 레지스트리 밖 핸들 묶음은 비어 있으면 늘 숨깁니다.
                if ((!isFiltering && registryRow.registry != null) || children.Count > 0)
                    handleItems.Add(new TreeViewItemData<HandleRow>(i, registryRow, children));
            }

            handleTree.SetRootItems(handleItems);
            handleTree.Rebuild();

            SetDetailRow(handleTree.selectedItem as HandleRow);
        }

        bool MatchesHandleFilter(HandleRow row)
        {
            if (!string.IsNullOrEmpty(handleSearch) && !row.text.Contains(handleSearch, StringComparison.OrdinalIgnoreCase))
                return false;

            if (handleOriginFilter != 0 && (handleOriginFilter & row.origin) == 0)
                return false;

            return handleStateFilter == 0 || (handleStateFilter & GetHandleState(row.diagnostics)) != 0;
        }

        // 언로드 대기는 로드됨 중에서 언로드가 예약된 것입니다. 진단 정보가 없으면 어느 상태에도 속하지 않습니다.
        static HandleStates GetHandleState(IAssetHandleDiagnostics? diagnostics)
        {
            if (diagnostics == null)
                return 0;
            if (diagnostics.remainingUnloadFrames != null)
                return HandleStates.unloading;

            return diagnostics.state switch
            {
                AssetHandleState.unloaded => HandleStates.unloaded,
                AssetHandleState.loading => HandleStates.loading,
                AssetHandleState.loaded => HandleStates.loaded,
                AssetHandleState.failed => HandleStates.failed,
                _ => 0
            };
        }

        static string? GetHandleStateKey(HandleStates state) => state switch
        {
            HandleStates.unloaded => "runios-editor:control_panel.resource.handles.state.unloaded",
            HandleStates.loading => "runios-editor:control_panel.resource.handles.state.loading",
            HandleStates.loaded => "runios-editor:control_panel.resource.handles.state.loaded",
            HandleStates.unloading => "runios-editor:control_panel.resource.handles.state.unloading",
            HandleStates.failed => "runios-editor:control_panel.resource.handles.state.failed",
            _ => null
        };

        int CompareHandleItems(TreeViewItemData<HandleRow> x, TreeViewItemData<HandleRow> y)
        {
            for (int i = 0; i < handleSortColumns.Count; i++)
            {
                SortColumnDescription description = handleSortColumns[i];
                int result = CompareHandleRows(description.column != null ? description.column.name : description.columnName, x.data, y.data);

                if (result != 0)
                    return description.direction == SortDirection.Descending ? -result : result;
            }

            return 0;
        }

        // 값이 없는 행(진단 정보가 없거나 언로드가 예약되지 않은 행)은 오름차순에서 뒤로 갑니다.
        static int CompareHandleRows(string columnName, HandleRow x, HandleRow y) => columnName switch
        {
            "identifier" => string.Compare(x.text, y.text, StringComparison.OrdinalIgnoreCase),
            "source" => CompareNullsLast(x.sourceText, y.sourceText),
            "status" => ((int)GetHandleState(x.diagnostics)).CompareTo((int)GetHandleState(y.diagnostics)),
            "scopes" => (x.diagnostics?.scopeCount ?? -1).CompareTo(y.diagnostics?.scopeCount ?? -1),
            "unload" => (x.diagnostics?.remainingUnloadFrames ?? int.MaxValue).CompareTo(y.diagnostics?.remainingUnloadFrames ?? int.MaxValue),
            _ => 0
        };

        static int CompareNullsLast(string? x, string? y)
        {
            if (x == null)
                return y == null ? 0 : 1;
            if (y == null)
                return -1;

            return string.Compare(x, y, StringComparison.OrdinalIgnoreCase);
        }

        // 상태 필터는 핸들 상태가 바뀌면 결과도 바뀌므로, 트리에 넣은 행이 달라졌을 때만 다시 만듭니다.
        bool HasHandleFilterResultChanged()
        {
            for (int i = 0; i < handleRows.Count; i++)
            {
                HandleRow row = handleRows[i];
                if (!row.isRegistry && MatchesHandleFilter(row) != row.isIncluded)
                    return true;
            }

            return false;
        }

        void RefreshHandles()
        {
            if (handleTree == null)
                return;

            // 새 핸들이 등록되었으면 다시 만듭니다. 리로드 중에는 레지스트리가 핸들을 만들고 있으므로 끝난 뒤에 다시 만듭니다.
            if (ResourceDiagnostics.registeredHandleCount != seenRegisteredHandleCount && !ResourceManager.isLoading)
                RebuildHandles();
            else if (handleStateFilter != 0 && HasHandleFilterResultChanged())
                ApplyHandleFilter();
            else
                handleTree.RefreshItems();
        }

        void SetHandleTreeNarrow(bool narrow)
        {
            if (handleTree != null)
                handleTree.columns["source"].visible = !narrow;
        }

        HandleRow? GetHandleRow(int index) => handleTree != null ? handleRows[handleTree.GetIdForIndex(index)] : null;

        static VisualElement MakeHandleLabelCell()
        {
            Label label = new Label();
            label.AddToClassList(handleLabelUssClassName);

            return label;
        }

        // 트리 열의 셀은 들여쓰기·펼침 영역과 같은 줄에 놓이므로, 팩 이름 칸처럼 남는 너비만 쓰는 컨테이너에 라벨을 넣습니다.
        static VisualElement MakeHandleNameCell()
        {
            VisualElement cell = new VisualElement();
            cell.AddToClassList(handleNameUssClassName);
            cell.Add(MakeHandleLabelCell());

            // 레지스트리 줄에만 "우선순위 N"을 붙입니다. 글자는 번역 문자열을, 숫자는 미리 만든 문자열을 그대로 써서 갱신마다 만들지 않습니다.
            Label priorityKey = new Label();
            priorityKey.AddToClassList(registryPriorityUssClassName);
            cell.Add(priorityKey);

            Label priorityValue = new Label();
            priorityValue.AddToClassList(registryPriorityUssClassName);
            cell.Add(priorityValue);

            return cell;
        }

        void BindHandleNameCell(VisualElement cell, int index)
        {
            if (GetHandleRow(index) is not { } row)
                return;

            Label label = (Label)cell[0];
            label.text = row.text;
            label.tooltip = row.isRetired ? label.GetTextOrKey("runios-editor:control_panel.resource.handles.retired.tooltip") : row.tooltip;
            label.EnableInClassList(registryLabelUssClassName, row.isRegistry);
            label.EnableInClassList(retiredLabelUssClassName, row.isRetired);

            Label priorityKey = (Label)cell[1];
            Label priorityValue = (Label)cell[2];
            bool hasPriority = row.priorityText != null;
            priorityKey.style.display = hasPriority ? DisplayStyle.Flex : DisplayStyle.None;
            priorityValue.style.display = hasPriority ? DisplayStyle.Flex : DisplayStyle.None;

            if (hasPriority)
            {
                priorityKey.text = priorityKey.GetTextOrKey("runios-editor:control_panel.resource.handles.priority");
                priorityValue.text = row.priorityText;
            }
        }

        void BindHandleSourceCell(VisualElement cell, int index)
        {
            Label label = (Label)cell;
            HandleRow? row = GetHandleRow(index);

            label.text = row?.sourceText ?? string.Empty;
            label.tooltip = row?.sourceTooltip ?? string.Empty;
        }

        static VisualElement MakeStatusCell()
        {
            VisualElement cell = new VisualElement();
            cell.AddToClassList(statusUssClassName);

            VisualElement dot = new VisualElement();
            dot.AddToClassList(statusDotUssClassName);
            cell.Add(dot);

            Label label = new Label();
            label.AddToClassList(statusLabelUssClassName);
            cell.Add(label);

            return cell;
        }

        void BindStatusCell(VisualElement cell, int index)
        {
            HandleStates state = GetHandleState(GetHandleRow(index)?.diagnostics);

            cell.EnableInClassList(unloadedStatusUssClassName, state == HandleStates.unloaded);
            cell.EnableInClassList(loadingStatusUssClassName, state == HandleStates.loading);
            cell.EnableInClassList(loadedStatusUssClassName, state == HandleStates.loaded);
            cell.EnableInClassList(unloadingStatusUssClassName, state == HandleStates.unloading);
            cell.EnableInClassList(failedStatusUssClassName, state == HandleStates.failed);

            string? key = GetHandleStateKey(state);

            Label label = (Label)cell[1];
            label.text = key != null ? label.GetTextOrKey(key) : string.Empty;
            // 좁은 폭에서는 글자를 숨기고 점만 보이므로 툴팁으로 상태를 알려 줍니다.
            cell.tooltip = label.text;
        }

        void BindScopesCell(VisualElement cell, int index) => ((Label)cell).text = GetHandleRow(index)?.GetScopeCountText() ?? string.Empty;

        static VisualElement MakeUnloadCell()
        {
            VisualElement bar = new VisualElement();
            bar.AddToClassList(unloadBarUssClassName);

            VisualElement fill = new VisualElement();
            fill.AddToClassList(unloadBarFillUssClassName);
            bar.Add(fill);

            Label label = new Label();
            label.AddToClassList(unloadBarLabelUssClassName);
            bar.Add(label);

            return bar;
        }

        void BindUnloadCell(VisualElement cell, int index)
        {
            HandleRow? row = GetHandleRow(index);
            IAssetHandleDiagnostics? diagnostics = row?.diagnostics;
            int? remaining = diagnostics?.remainingUnloadFrames;

            // 언로드가 예약되지 않은 핸들은 막대를 숨깁니다.
            cell.style.visibility = remaining != null ? Visibility.Visible : Visibility.Hidden;
            if (remaining == null || diagnostics == null)
                return;

            // 남은 비율만큼 채웁니다. 지연이 0이면 곧 언로드되므로 빈 막대로 둡니다.
            float ratio = diagnostics.unloadDelayFrame > 0 ? (float)remaining.Value / diagnostics.unloadDelayFrame : 0;
            cell[0].style.width = Length.Percent(ratio * 100);

            Label label = (Label)cell[1];
            label.text = row!.GetRemainingUnloadFramesText();
            cell.tooltip = label.GetTextOrKey("runios-editor:control_panel.resource.handles.unload.tooltip");
        }



        [Flags]
        enum HandleStates
        {
            unloaded = 1 << 0,
            loading = 1 << 1,
            loaded = 1 << 2,
            unloading = 1 << 3,
            failed = 1 << 4
        }

        [Flags]
        enum HandleOrigins
        {
            current = 1 << 0,
            retired = 1 << 1,
            standalone = 1 << 2
        }

        sealed class HandleRow
        {
            public HandleRow(IAssetRegistry registry)
            {
                this.registry = registry;
                identifier = null;

                text = registry.registryId.ToString();
                tooltip = registry.handleType.FullName ?? registry.handleType.Name;
                sourceText = registry.providedAssetType.Name;
                sourceTooltip = registry.providedAssetType.FullName;
                priorityText = registry.priority.ToString();

                children = [];
            }

            // 레지스트리 밖 핸들을 묶는 행입니다.
            public HandleRow(string text)
            {
                this.text = text;
                tooltip = text;

                children = [];
            }

            // 레지스트리에 있는 핸들(current)이나 리로드로 레지스트리에서 빠진 핸들(retired)입니다.
            // 지금 핸들은 레지스트리가 붙잡고 있으므로 강하게 참조하고, 이전 핸들은 약하게 참조합니다.
            public HandleRow(IAssetRegistry registry, Identifier identifier, IAssetHandle handle, HandleOrigins origin, ResourcePack? sourcePack) : this(registry, identifier, identifier.ToString(), sourcePack)
            {
                this.origin = origin;

                if (origin == HandleOrigins.retired)
                    weakDiagnostics = handle is IAssetHandleDiagnostics diagnostics ? new WeakReference<IAssetHandleDiagnostics>(diagnostics) : null;
                else
                    currentDiagnostics = handle as IAssetHandleDiagnostics;
            }

            // 레지스트리 밖에서 직접 만든 핸들입니다.
            public HandleRow(IAssetHandleDiagnostics diagnostics, ResourcePack? sourcePack) : this(null, null, diagnostics.displayName, sourcePack)
            {
                origin = HandleOrigins.standalone;
                tooltip = diagnostics.GetType().FullName ?? text;
                weakDiagnostics = new WeakReference<IAssetHandleDiagnostics>(diagnostics);
            }

            HandleRow(IAssetRegistry? registry, Identifier? identifier, string text, ResourcePack? sourcePack)
            {
                this.registry = registry;
                this.identifier = identifier;

                this.text = text;
                tooltip = text;
                sourceText = sourcePack != null ? GetPackDisplayName(sourcePack) : null;
                sourceTooltip = sourcePack?.identifier.ToString();
            }

            // 레지스트리 밖 핸들이면 null입니다.
            public IAssetRegistry? registry { get; }

            // 레지스트리 행이거나 레지스트리 밖 핸들이면 null입니다.
            public Identifier? identifier { get; }

            public HandleOrigins origin { get; }
            public bool isRegistry => children != null;
            public bool isRetired => origin == HandleOrigins.retired;

            // 진단 정보가 없는 핸들(예: 인스턴스 핸들)이거나, 약하게 참조하는 핸들이 가비지 컬렉트되었으면 null입니다.
            public IAssetHandleDiagnostics? diagnostics => weakDiagnostics != null ? weakDiagnostics.TryGetTarget(out IAssetHandleDiagnostics? target) ? target : null : currentDiagnostics;
            readonly IAssetHandleDiagnostics? currentDiagnostics;

            // 이전 핸들과 레지스트리 밖 핸들은 약한 참조로만 들고 있어서, 이 목록이 핸들을 붙잡아 GC 결과를 바꾸지 않게 합니다.
            readonly WeakReference<IAssetHandleDiagnostics>? weakDiagnostics;

            // 행이 바인드될 때마다 만들지 않도록 미리 만들어 둡니다.
            public string text { get; }
            public string tooltip { get; }
            public string? sourceText { get; }
            public string? sourceTooltip { get; }

            // 레지스트리 행에만 있습니다.
            public string? priorityText { get; }

            // 레지스트리 행에만 있습니다. 필터를 적용할 때마다 비우고 다시 채웁니다.
            public List<TreeViewItemData<HandleRow>>? children { get; }
            public int handleCount { get; set; }

            // 마지막으로 필터를 적용했을 때 트리에 넣었는지 여부입니다.
            public bool isIncluded { get; set; }

            // 100ms마다 다시 바인드되므로 값이 바뀔 때만 문자열을 새로 만듭니다.
            int scopeCount = -1;
            string scopeCountText = string.Empty;

            int? remainingUnloadFrames;
            string remainingUnloadFramesText = string.Empty;

            public string GetScopeCountText()
            {
                if (diagnostics == null)
                    return string.Empty;

                int count = diagnostics.scopeCount;
                if (count != scopeCount)
                {
                    scopeCount = count;
                    scopeCountText = count.ToString();
                }

                return scopeCountText;
            }

            public string GetRemainingUnloadFramesText()
            {
                int? frames = diagnostics?.remainingUnloadFrames;
                if (frames != remainingUnloadFrames)
                {
                    remainingUnloadFrames = frames;
                    remainingUnloadFramesText = frames?.ToString() ?? string.Empty;
                }

                return remainingUnloadFramesText;
            }
        }
    }
}
