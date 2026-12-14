#nullable enable
using RuniOS.Localizations;
using Unity.Scripting.LifecycleManagement;

namespace RuniOS.Editor.Localizations
{
    sealed partial class EditorLanguageSource : LanguageSource
    {
        [OnAssemblyLoaded]
        static void OnAssemblyLoaded() => editor = new EditorLanguageSource();

        [OnAssemblyUnloading]
        static void OnAssemblyUnloading() => editor = runtime;

        public override string languageCode => EditorLocalization.currentLanguage;

        // 이 이벤트는 리소스가 다시 로드되었을 때도 발생합니다.
        public override event Action? onChanged
        {
            add => EditorLocalization.onLanguageUpdate += value;
            remove => EditorLocalization.onLanguageUpdate -= value;
        }
    }
}