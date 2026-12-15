#nullable enable
using RuniOS.Editor.Localizations;
using RuniOS.Reflection;
using RuniOS.UIElements;
using System.Collections.Immutable;
using UnityEngine.UIElements;

namespace RuniOS.Editor.Windows
{
    public sealed partial class ControlPanel : EditorWindow
    {
        [GenerateAssignableTypeRegistry(true, typeof(IControlPanel), typeof(ScriptableObject))]
        public static partial AssignableTypeRegistry panelTypes { get; }

        public static GUIStyle bigLabelStyle => _bigLabelStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
        static GUIStyle? _bigLabelStyle;



        // ReSharper disable once Unity.IncorrectMethodSignature
        [MenuItem("RuniOS/Control Panel")]
        public static ControlPanel GetWindow() => GetWindow<ControlPanel>();



        public ImmutableArray<IControlPanel> panels { get; private set; }
        [SerializeField] ScriptableObject[]? _panels; // 도메인 재로드시에도 에디터 창의 데이터가 유지될 수 있게하기 위한 똥꼬쇼

        public IControlPanel? selectedPanel
        {
            get
            {
                if (!panels.IsDefault && panelIndex >= 0 && panelIndex < panels.Length)
                    return panels[panelIndex];

                return null;
            }
        }

        public int panelIndex
        {
            get => _panelIndex;
            set
            {
                if (_panelIndex == value)
                    return;

                _panelIndex = value;

                // 창 UI가 아직 없으면 CreateGUI가 이 값으로 만듭니다.
                if (tabGroup == null)
                    return;

                tabGroup.SetValueWithoutNotify(CreateTabState());
                RebuildPanelElement();
            }
        }
        [SerializeField] int _panelIndex = 0;

        public bool isDelayedRepaint
        {
            get => _isDelayedRepaint;
            set
            {
                _isDelayedRepaint = value;
                refreshDelayToggle?.SetValueWithoutNotify(value);
            }
        }
        [SerializeField] bool _isDelayedRepaint = true;

        public Texture2D? icon => _icon;
        [SerializeField] Texture2D? _icon;
        
        public Texture2D? iconDark => _iconDark;
        [SerializeField] Texture2D? _iconDark;

        void OnEnable()
        {
            _ = SystemInfo.deviceModel; //이거 없으면 유니티 킬때 딱 한번 에러남 deviceModel 프로퍼티를 GUI 단계에서 처음 호출할 때 생기는 유니티 버그인듯
            
            // 도메인 재로드시에도 에디터 창의 데이터가 유지될 수 있게하기 위한 똥꼬쇼
            // 코드 리로드 후 다른 패널을 가리키는 참조가 섞일 수 있어서, 개수가 아니라 타입을 비교함
            if (_panels == null || !_panels.Select(static x => x != null ? x.GetType() : null).SequenceEqual(panelTypes.registeredTypes))
                _panels = panelTypes.registeredTypes.Select(CreateInstance).ToArray();
            panels = [.._panels.OfType<IControlPanel>().OrderBy(x => x.sort)];
            
            EditorLocalization.onLanguageUpdate += TitleUpdate;
            TitleUpdate();
        }
        
        void OnDisable() => EditorLocalization.onLanguageUpdate -= TitleUpdate;

        void TitleUpdate()
        {
            titleContent = new GUIContent(GetTextOrKey("runios-editor:control_panel.title"), EditorGUIUtility.isProSkin ? _iconDark : _icon);

            if (tabGroup != null)
            {
                for (int i = 0; i < panels.Length; i++)
                    tabGroup.GetButton(i).text = GetTextOrKey(panels[i].label);
            }

            if (refreshDelayToggle != null)
                refreshDelayToggle.text = GetTextOrKey("runios-editor:control_panel.refresh_delay");
        }

        bool isUpdatable => selectedPanel != null && (Kernel.isPlaying || selectedPanel.allowUpdateInEditor) && selectedPanel.allowUpdate;

        void Update()
        {
            if (isUpdatable && !isDelayedRepaint)
                panelElement?.MarkDirtyRepaint();
        }

        void OnInspectorUpdate()
        {
            // 플레이 모드에 들어가거나 나오면 갱신 가능 여부가 바뀌므로 여기서 같이 맞춥니다.
            UpdateRefreshDelayToggle();

            if (isUpdatable && isDelayedRepaint)
                panelElement?.MarkDirtyRepaint();
        }

        ToggleButtonGroup? tabGroup;
        Toggle? refreshDelayToggle;
        VisualElement? panelElement;
        void CreateGUI()
        {
            if (panels.IsDefault)
                return;

            // 남는 높이는 패널만 맞추도록 머리 부분은 줄어들지 않게 합니다.
            VisualElement header = new VisualElement { style = { flexShrink = 0, paddingTop = 10 } };

            tabGroup = new ToggleButtonGroup(CreateTabState()) { isMultipleSelection = false, allowEmptySelection = false, style = { alignSelf = Align.Center } };
            for (int i = 0; i < panels.Length; i++)
                tabGroup.Add(new Button());

            // 생성자에 넘긴 상태는 버튼이 없을 때 들어가 버튼 모양에 반영되지 않고, 버튼을 추가할 때도 값이 같으면 다시 그리지 않으므로 버튼을 다 넣은 뒤 다시 넣습니다.
            tabGroup.SetValueWithoutNotify(CreateTabState());

            tabGroup.RegisterValueChangedCallback(evt =>
            {
                ToggleButtonGroupState state = evt.newValue;
                for (int i = 0; i < state.length; i++)
                {
                    if (state[i])
                    {
                        panelIndex = i;
                        break;
                    }
                }
            });
            header.Add(tabGroup);

            refreshDelayToggle = new Toggle { value = isDelayedRepaint, style = { alignSelf = Align.Center, marginTop = 5 } };
            refreshDelayToggle.RegisterValueChangedCallback(evt => isDelayedRepaint = evt.newValue);
            header.Add(refreshDelayToggle);

            header.Add(new Separator { style = { marginTop = 5 } });
            rootVisualElement.Add(header);

            TitleUpdate();
            UpdateRefreshDelayToggle();
            RebuildPanelElement();
        }

        // 저장된 인덱스가 패널 수를 벗어나면(패널이 사라진 경우) 아무 탭도 고르지 않습니다. 이전에도 이때는 패널을 그리지 않았습니다.
        ToggleButtonGroupState CreateTabState() => new ToggleButtonGroupState(selectedPanel != null ? 1UL << panelIndex : 0, panels.Length);

        void UpdateRefreshDelayToggle()
        {
            if (refreshDelayToggle == null)
                return;

            DisplayStyle display = isUpdatable ? DisplayStyle.Flex : DisplayStyle.None;
            if (refreshDelayToggle.style.display != display)
                refreshDelayToggle.style.display = display;
        }

        void RebuildPanelElement()
        {
            panelElement?.RemoveFromHierarchy();
            panelElement = selectedPanel?.CreateGUI();

            if (panelElement != null)
                rootVisualElement.Add(panelElement);

            UpdateRefreshDelayToggle();
        }

        void OnDestroy()
        {
            if (_panels == null)
                return;
            
            for (int i = 0; i < _panels.Length; i++)
            {
                ScriptableObject? panel = _panels[i];
                if (panel != null)
                    DestroyImmediate(_panels[i]);
            }
        }
    }
}