#nullable enable
using RuniOS.Editor.Localizations;
using RuniOS.Resource;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;

namespace RuniOS.Editor
{
    /// <summary>
    /// 에디터 상단 툴바의 리컴파일 버튼을 관리합니다.
    /// </summary>
    static partial class RecompileToolbar
    {
        const string recompilePath = "RuniOS/Recompile";
        const string cleanRecompilePath = "RuniOS/Clean Recompile";

        // -rebuildLibrary는 에셋 데이터베이스만 지우고 이 폴더들은 남겨둠
        static readonly string[] buildCachePaths = ["Library/MSBuild", "Library/Bee", "Library/PlayerDataCache"];



        [OnAssemblyLoaded]
        static void OnAssemblyLoaded() => EditorLocalization.onLanguageUpdate += Refresh;

        [OnAssemblyUnloading]
        static void OnAssemblyUnloading() => EditorLocalization.onLanguageUpdate -= Refresh;

        static void Refresh()
        {
            MainToolbar.Refresh(recompilePath);
            MainToolbar.Refresh(cleanRecompilePath);
        }



        [MainToolbarElement(recompilePath, defaultDockPosition = MainToolbarDockPosition.Right)]
        static MainToolbarElement RecompileElement() => new MainToolbarButton(GetContent("Refresh", "runios-editor:recompile_toolbar.recompile"), CompilationPipeline.RequestScriptCompilation);

        [MainToolbarElement(cleanRecompilePath, defaultDockPosition = MainToolbarDockPosition.Right)]
        static MainToolbarElement CleanRecompileElement() => new MainToolbarButton(GetContent("TreeEditor.Trash", "runios-editor:recompile_toolbar.clean_recompile"), CleanRecompile);

        static MainToolbarContent GetContent(string iconName, Identifier tooltip) => new MainToolbarContent((Texture2D)EditorGUIUtility.IconContent(iconName).image, GetTextOrKey(tooltip));



        /// <summary>
        /// 에셋 캐시와 빌드 캐시를 지우고 에디터를 다시 시작해, 모든 에셋과 스크립트를 처음부터 다시 만듭니다.
        /// </summary>
        static void CleanRecompile()
        {
            if (!EditorUtility.DisplayDialog
            (
                GetTextOrKey("runios-editor:recompile_toolbar.clean_recompile"),
                GetTextOrKey("runios-editor:recompile_toolbar.clean_recompile.message"),
                GetTextOrKey("runios-editor:recompile_toolbar.clean_recompile.confirm"),
                GetTextOrKey("runios-editor:recompile_toolbar.clean_recompile.cancel")
            ))
                return;

            // 캐시를 지운 뒤에 재시작이 취소되지 않도록 씬 저장을 먼저 물어봄
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string projectPath = Directory.GetCurrentDirectory();

            BuildPipeline.CleanBuildCache();
            foreach (string path in buildCachePaths)
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, true);
            }

            // 플레이어를 빌드하면 에디터 프로젝트가 빠진 솔루션이 만들어지고, 유니티는 이 파일이 남아있는 한 다시 만들지 않음
            // 이 상태로 IDE가 패키지를 복원하면 NU1105 오류가 캐시에 저장되어 컴파일이 실패함
            File.Delete(Path.GetFileName(projectPath) + ".slnx");

            // 에셋 데이터베이스는 에디터가 열고 있어서 재시작할 때만 지울 수 있음
            EditorApplication.OpenProject(projectPath, "-rebuildLibrary");
        }
    }
}