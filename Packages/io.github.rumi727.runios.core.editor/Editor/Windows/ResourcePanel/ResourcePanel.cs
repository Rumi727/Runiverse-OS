#nullable enable
using Cysharp.Threading.Tasks;
using RuniOS.Resource;
using RuniOS.UIElements;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace RuniOS.Editor.Windows
{
    public sealed partial class ResourcePanel : ScriptableObject, IControlPanel
    {
        public const string ussClassName = "runios-resource-panel";
        public const string narrowUssClassName = ussClassName + "--narrow";

        const string resourcePath = "RuniOS/Editor/Control Panel/";
        const string recordStackTracesPrefsKey = "RuniOS.Resource.RecordStackTraces";
        // 패널 인스턴스는 에디터를 다시 켜면 새로 만들어지므로, 다시 켜도 남아야 하는 설정은 EditorPrefs에 둡니다.
        const string layoutPrefsKey = "RuniOS.ResourcePanel.Layout";
        const string handleStateFilterPrefsKey = "RuniOS.ResourcePanel.HandleStateFilter";
        const string handleOriginFilterPrefsKey = "RuniOS.ResourcePanel.HandleOriginFilter";

        // 이 너비보다 좁으면 열과 필터 줄을 좁은 배치로 바꿉니다.
        const float narrowWidth = 400;
        const long updateInterval = 100;



        public string label => "runios-editor:control_panel.resource";

        public int sort => 300;

        // 제어판의 새로고침 대신 패널이 붙어 있는 동안 자체 스케줄로 갱신합니다.
        public bool allowUpdate => false;
        public bool allowUpdateInEditor => false;

        ResourcePanelLayout layout;

        VisualElement? root;
        ToolbarButton? reloadButton;
        TwoPaneSplitView? splitView;



        [OnAssemblyLoaded]
        static void OnAssemblyLoaded() => ResourceDiagnostics.recordStackTraces = EditorPrefs.GetBool(recordStackTracesPrefsKey, false);

        public VisualElement CreateGUI()
        {
            layout = (ResourcePanelLayout)EditorPrefs.GetInt(layoutPrefsKey, (int)ResourcePanelLayout.auto);
            handleStateFilter = (HandleStates)EditorPrefs.GetInt(handleStateFilterPrefsKey, 0);
            handleOriginFilter = (HandleOrigins)EditorPrefs.GetInt(handleOriginFilterPrefsKey, 0);

            root = new VisualElement();
            root.AddToClassList(ussClassName);
            root.styleSheets.Add(Resources.Load<StyleSheet>(resourcePath + "Resource Panel Style"));
            Resources.Load<VisualTreeAsset>(resourcePath + "Resource Panel").CloneTree(root);

            CreateToolbar(root);

            CreatePacks(root);

            // 핸들 트리를 만들면서 선택된 핸들을 상세에 보여 주므로 상세를 먼저 만듭니다.
            CreateDetail(root);

            CreateHandles(root);

            SetSplitView(root.Q<TwoPaneSplitView>("split-view"));

            root.schedule.Execute(Refresh).Every(updateInterval);
            Refresh();

            return root;
        }

        void CreateToolbar(VisualElement root)
        {
            ToolbarButton reloadButton = this.reloadButton = root.Q<ToolbarButton>("reload-button");
            reloadButton.AddText("runios-editor:control_panel.resource.reload", x => reloadButton.text = x);
            reloadButton.clicked += static () => ResourceManager.Reload().Forget();

            ToolbarToggle recordToggle = root.Q<ToolbarToggle>("record-stack-traces-toggle");
            recordToggle.AddText("runios-editor:control_panel.resource.record_stack_traces", x => recordToggle.text = x);
            recordToggle.AddText("runios-editor:control_panel.resource.record_stack_traces.tooltip", x => recordToggle.tooltip = x);
            recordToggle.SetValueWithoutNotify(ResourceDiagnostics.recordStackTraces);
            recordToggle.RegisterValueChangedCallback(static evt =>
            {
                ResourceDiagnostics.recordStackTraces = evt.newValue;
                EditorPrefs.SetBool(recordStackTracesPrefsKey, evt.newValue);
            });

            // 메뉴 항목 이름도 번역되어야 하므로 언어가 바뀔 때 메뉴를 다시 만듭니다.
            ToolbarMenu layoutMenu = root.Q<ToolbarMenu>("layout-menu");
            layoutMenu.AddText("runios-editor:control_panel.resource.layout", x =>
            {
                layoutMenu.text = x;
                RebuildLayoutMenu(layoutMenu.menu);
            });
        }

        void RebuildLayoutMenu(DropdownMenu menu)
        {
            menu.ClearItems();
            AppendLayoutAction(ResourcePanelLayout.auto, "runios-editor:control_panel.resource.layout.auto");
            AppendLayoutAction(ResourcePanelLayout.right, "runios-editor:control_panel.resource.layout.right");
            AppendLayoutAction(ResourcePanelLayout.bottom, "runios-editor:control_panel.resource.layout.bottom");

            void AppendLayoutAction(ResourcePanelLayout value, string key) => menu.AppendAction(GetTextOrKey(key), _ =>
            {
                layout = value;
                EditorPrefs.SetInt(layoutPrefsKey, (int)value);
                UpdateLayout();
            }, _ => layout == value ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
        }

        void UpdateLayout()
        {
            if (root == null || splitView == null)
                return;

            Rect rect = splitView.layout;
            bool narrow = rect.width < narrowWidth;
            root.EnableInClassList(narrowUssClassName, narrow);
            SetHandleTreeNarrow(narrow);

            TwoPaneSplitViewOrientation orientation = layout switch
            {
                ResourcePanelLayout.right => TwoPaneSplitViewOrientation.Horizontal,
                ResourcePanelLayout.bottom => TwoPaneSplitViewOrientation.Vertical,
                _ => rect.width >= rect.height ? TwoPaneSplitViewOrientation.Horizontal : TwoPaneSplitViewOrientation.Vertical
            };

            if (splitView.orientation == orientation)
                return;

            // 화면에 붙어 있는 TwoPaneSplitView의 orientation을 바꾸면 분리선 위치가 이전 방향 기준으로 계산된 채 남고,
            // 분할 영역 자체의 크기가 바뀔 때까지 다시 계산되지 않습니다.
            // 그래서 같은 설정으로 새로 만들어 바꿔 끼웁니다. 새 요소는 처음 열 때와 같은 경로로 배치를 잡습니다.
            TwoPaneSplitView oldView = splitView;
            TwoPaneSplitView newView = new TwoPaneSplitView(oldView.fixedPaneIndex, oldView.fixedPaneInitialDimension, orientation)
            {
                name = oldView.name,
                viewDataKey = oldView.viewDataKey
            };

            foreach (string className in oldView.GetClasses())
                newView.AddToClassList(className);

            VisualElement handlePane = oldView[0];
            VisualElement detailPane = oldView[1];
            newView.Add(handlePane);
            newView.Add(detailPane);

            VisualElement parent = oldView.parent;
            int index = parent.IndexOf(oldView);
            oldView.RemoveFromHierarchy();
            parent.Insert(index, newView);

            SetSplitView(newView);
        }

        void SetSplitView(TwoPaneSplitView value)
        {
            splitView = value;
            splitView.RegisterCallback<GeometryChangedEvent>(OnSplitViewGeometryChanged);
        }

        void OnSplitViewGeometryChanged(GeometryChangedEvent evt) => UpdateLayout();

        void Refresh()
        {
            reloadButton?.SetEnabled(!ResourceManager.isLoading);
            RefreshHandles();
            RefreshDetail();
        }
    }
}
