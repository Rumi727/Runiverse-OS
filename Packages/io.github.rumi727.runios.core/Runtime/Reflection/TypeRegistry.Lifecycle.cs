#nullable enable
using Unity.Scripting.LifecycleManagement;

namespace RuniOS.Reflection
{
    public abstract partial class TypeRegistry
    {
        // 자동 등록의 종류는 확장할 수 있게 열어 두지 않고 이름을 하드코딩합니다.
        // 종류마다 등록 코드를 만드는 생성기가 필요한데, 그 생성기(RuniOS.CodeAnalysis)는 코어와 함께 배포되고 외부에서 확장할 수 없습니다.
        // 따라서 런타임만 열어 두어도 얻는 것이 없고, 종류를 추가할 때는 생성기와 이 배열을 함께 고칩니다.
        // 외부에서는 TypeRegistry를 상속해 새 레지스트리를 만들고 직접 등록하면 됩니다.
        static readonly string[] initializationTypeNames =
        {
            "RuniOS.Reflection.Generated.__RuniAttributedTypeRegistryInitialization",
            "RuniOS.Reflection.Generated.__RuniAssignableTypeRegistryInitialization"
        };

        [OnCodeLoaded]
        static void OnCodeLoaded()
        {
            foreach (string typeName in initializationTypeNames)
                GeneratedInitialization.Invoke(typeName, "Initialize");
        }

        // 일부 어셈블리만 다시 로드되어도 OnCodeLoaded는 모든 어셈블리를 다시 등록하므로, 남아 있는 레지스트리에서 먼저 해제해야 합니다.
        [OnCodeUnloading]
        static void OnCodeUnloading()
        {
            foreach (string typeName in initializationTypeNames)
                GeneratedInitialization.Invoke(typeName, "Uninitialize");
        }
    }
}
