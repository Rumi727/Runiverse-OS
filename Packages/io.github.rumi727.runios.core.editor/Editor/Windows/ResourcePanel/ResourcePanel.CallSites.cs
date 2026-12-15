#nullable enable
using RuniOS.Resource;
using RuniOS.UIElements;
using System.Diagnostics;
using System.Reflection;
using UnityEditor.UIElements;
using UnityEditorInternal;
using UnityEngine.UIElements;

namespace RuniOS.Editor.Windows
{
    public sealed partial class ResourcePanel
    {
        TreeView? callSiteTree;
        readonly List<TreeViewItemData<DetailNode>> callSiteItems = [];

        Comparison<DetailNode>? callSiteComparison;



        void CreateCallSites(VisualElement root)
        {
            ToolbarButton refreshButton = root.Q<ToolbarButton>("call-sites-refresh-button");
            refreshButton.AddText("runios-editor:control_panel.resource.detail.call_sites.refresh", x => refreshButton.text = x);
            refreshButton.clicked += RebuildCallSites;

            Label note = root.Q<Label>("call-sites-note");
            note.AddText("runios-editor:control_panel.resource.detail.call_sites.note", x => note.text = note.tooltip = x);

            TreeView tree = callSiteTree = root.Q<TreeView>("call-site-tree");
            tree.makeItem = MakeDetailNodeCell;
            tree.bindItem = (element, index) => BindDetailNodeCell(element, tree.GetItemDataForIndex<DetailNode>(index));
            tree.itemsChosen += OpenDetailNodeSource;
        }

        // 살아 있는 스코프의 생성 스택을 합쳐, 스코프를 요청한 곳부터 바깥 호출 순서로 펼쳐지는 트리를 만듭니다.
        // 스택을 모으고 합치는 데 할당이 들지만, 핸들을 고르거나 새로고침을 누를 때만 만듭니다.
        void RebuildCallSites()
        {
            if (callSiteTree == null)
                return;

            callSiteItems.Clear();

            if (detailRow?.diagnostics is { } diagnostics)
            {
                List<DetailNode> roots = [];
                DetailNode? noRecordNode = null;

                foreach (IAssetScope scope in diagnostics.scopes)
                {
                    StackTrace? stackTrace = (scope as IAssetScopeDiagnostics)?.creationStackTrace;
                    if (stackTrace == null)
                    {
                        noRecordNode ??= new DetailNode(GetTextOrKey("runios-editor:control_panel.resource.detail.call_sites.no_record"), null, 0);
                        noRecordNode.count++;

                        continue;
                    }

                    StackFrame[] frames = stackTrace.GetFrames();
                    List<DetailNode> siblings = roots;
                    for (int i = GetRequesterFrameIndex(frames); i < frames.Length; i++)
                    {
                        DetailNode node = FindOrAddFrameNode(siblings, frames[i]);
                        node.count++;

                        // 가장 바깥 프레임은 자식이 없도록 마지막에는 목록을 만들지 않습니다.
                        if (i < frames.Length - 1)
                            siblings = node.children ??= [];
                    }
                }

                if (noRecordNode != null)
                    roots.Add(noRecordNode);

                FinishCallSiteNodes(roots);

                int id = 0;
                for (int i = 0; i < roots.Count; i++)
                    callSiteItems.Add(ToTreeViewItem(roots[i], ref id));
            }

            callSiteTree.SetRootItems(callSiteItems);
            callSiteTree.Rebuild();
        }

        static DetailNode FindOrAddFrameNode(List<DetailNode> siblings, StackFrame frame)
        {
            MethodBase? method = frame.GetMethod();
            int line = frame.GetFileLineNumber();

            for (int i = 0; i < siblings.Count; i++)
            {
                DetailNode sibling = siblings[i];
                if (sibling.method == method && sibling.line == line)
                    return sibling;
            }

            DetailNode node = CreateFrameNode(frame);
            siblings.Add(node);

            return node;
        }

        // 스코프 수가 많은 경로가 위에 오게 정렬하고 개수 글자를 만듭니다.
        void FinishCallSiteNodes(List<DetailNode> nodes)
        {
            nodes.Sort(callSiteComparison ??= static (x, y) => y.count.CompareTo(x.count));

            for (int i = 0; i < nodes.Count; i++)
            {
                DetailNode node = nodes[i];
                node.countText = "×" + node.count;

                if (node.children != null)
                    FinishCallSiteNodes(node.children);
            }
        }

        // 이력의 로드 시작처럼 스택 하나를 그대로 보여 줄 때는 프레임을 순서대로 자식으로 붙입니다.
        static void AddStackFrameNodes(DetailNode parent, StackTrace stackTrace)
        {
            StackFrame[] frames = stackTrace.GetFrames();
            int start = GetRequesterFrameIndex(frames);
            if (start >= frames.Length)
                return;

            parent.children = new List<DetailNode>(frames.Length - start);
            for (int i = start; i < frames.Length; i++)
                parent.children.Add(CreateFrameNode(frames[i]));
        }

        static DetailNode CreateFrameNode(StackFrame frame)
        {
            MethodBase? method = frame.GetMethod();
            string? file = frame.GetFileName();
            int line = frame.GetFileLineNumber();

            return new DetailNode(method != null ? FormatMethod(method) : "?", string.IsNullOrEmpty(file) ? null : file, line)
            {
                method = method,
                info = string.IsNullOrEmpty(file) ? null : System.IO.Path.GetFileName(file) + ":" + line
            };
        }

        // 비동기 메서드와 반복기는 상태 기계의 MoveNext로 찍히므로 원래 메서드 이름으로 바꿔 보여 줍니다.
        static string FormatMethod(MethodBase method)
        {
            Type? type = method.DeclaringType;
            string name = method.Name;

            if (type != null && name == "MoveNext" && type.Name.StartsWith('<'))
            {
                int end = type.Name.IndexOf('>');
                if (end > 1)
                {
                    name = type.Name[1..end];
                    type = type.DeclaringType;
                }
            }

            return type != null ? type.Name + "." + name : name;
        }

        // 스택은 AssetHandle<T>.GetScope 안에서 잡히므로 맨 위에는 GetScope와 비동기 빌더 프레임이 있습니다.
        // 그 프레임들을 건너뛴 첫 프레임, 즉 스코프를 요청한 곳의 위치를 돌려줍니다.
        static int GetRequesterFrameIndex(StackFrame[] frames)
        {
            int index = 0;
            for (int i = 0; i < frames.Length; i++)
            {
                Type? type = frames[i].GetMethod()?.DeclaringType;
                if (IsAssetHandleType(type))
                    index = i + 1;
                else if (!IsAsyncBuilderType(type))
                    break;
            }

            return index;
        }

        static bool IsAssetHandleType(Type? type)
        {
            // 상태 기계는 중첩 타입이므로 가장 바깥 타입으로 판단합니다.
            while (type?.DeclaringType != null)
                type = type.DeclaringType;

            return type is { IsGenericType: true } && type.GetGenericTypeDefinition() == typeof(AssetHandle<>);
        }

        static bool IsAsyncBuilderType(Type? type)
        {
            string? ns = type?.Namespace;
            return ns is "System.Runtime.CompilerServices" or "Cysharp.Threading.Tasks.CompilerServices";
        }

        static void OpenDetailNodeSource(IEnumerable<object> items)
        {
            foreach (object item in items)
            {
                if (item is DetailNode { file: { } file } node)
                {
                    InternalEditorUtility.OpenFileAtLineExternal(file, node.line);
                    return;
                }
            }
        }
    }
}
