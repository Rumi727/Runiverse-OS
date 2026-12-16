#nullable enable
using RuniOS.Editor.APIBridge.UnityEditor;
using RuniOS.Inputs;
using Unity.Scripting.LifecycleManagement;

namespace RuniOS.Editor.Inputs
{
    /// <summary>
    /// 입력 스레드가 좌표를 변환할 수 있도록 포커스된 에디터 창의 화면을 <see cref="PointerView.editor"/>에 알립니다.
    /// </summary>
    static partial class EditorPointerViewUpdater
    {
        [OnAssemblyLoaded]
        static void OnAssemblyLoaded() => EditorApplication.update += Update;

        [OnAssemblyUnloading]
        static void OnAssemblyUnloading() => EditorApplication.update -= Update;

        static void Update()
        {
            EditorWindow? window = EditorWindow.focusedWindow;
            if (window == null)
            {
                PointerView.editor = null;
                return;
            }

            float pixelsPerPoint = EditorGUIUtility.pixelsPerPoint;
            Rect content = window.rootVisualElement.worldBound;

            // The position of the window is that of the whole view, including the tab bar and the borders.
            // Its height is not used because it includes the hidden bottom border while the window is maximized.
            Vector2 origin = window.position.position + content.position;
            float scale = 1;
            float height = content.height * pixelsPerPoint;

            // The game is drawn below the toolbar of the Game view, with its own scale.
            if (GameViewBridge.__targetType.IsInstanceOfType(window))
            {
                GameViewBridge gameView = GameViewBridge.__GetInstanceFrom(window);

                origin -= gameView.gameMouseOffset;
                scale = gameView.gameMouseScale / pixelsPerPoint;
                height = gameView.targetRenderSize.y;
            }

            origin *= pixelsPerPoint;

            // This runs on every editor update, so a new instance is created only when something changed.
            if (PointerView.editor is not { } view || view.origin != origin || !view.scale.Approximately(scale) || !view.height.Approximately(height))
                PointerView.editor = new PointerView(origin, scale, height);
        }
    }
}
