#nullable enable
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace RuniOS.Editor
{
    /// <summary>
    /// 링커 입력에는 있지만 이번 빌드 산출물에서 사라진 어셈블리 중, 런타임 진입점(<c>[OnAssemblyLoaded]</c> 같은 생명주기 메서드, 소스 생성기가 만든 <c>__Runi...Initialization</c> 클래스, <c>&lt;Module&gt;..cctor</c>)을 가진 것을 경고합니다.
    /// 이런 어셈블리가 아무도 참조하지 않는 플러그인식이라면 <see cref="UnityEngine.Scripting.AlwaysLinkAssemblyAttribute"/>가 필요합니다.
    /// </summary>
    public sealed class StrippedEntryPointAssemblyWarning : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            // 빌드 폴더에는 이전 빌드의 낡은 DLL이 남아 있을 수 있으므로, 폴더가 아니라 이번 빌드의 파일 목록으로 판정한다.
            // Managed DLL이 하나도 없으면(IL2CPP 등) 판정할 근거가 없으므로 조용히 끝낸다.
            HashSet<string> outputNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BuildFile file in report.GetFiles())
            {
                if (file.path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && file.path.Replace('\\', '/').Contains("/Managed/"))
                    outputNames.Add(Path.GetFileName(file.path));
            }

            if (outputNames.Count <= 0)
                return;

            string inputDirectory = Path.Combine(Path.GetDirectoryName(Application.dataPath)!, "Library", "PlayerScriptAssemblies");
            if (!Directory.Exists(inputDirectory))
                return;

            foreach (string path in Directory.EnumerateFiles(inputDirectory, "*.dll"))
            {
                string fileName = Path.GetFileName(path);
                if (outputNames.Contains(fileName) || !HasEntryPoint(path))
                    continue;

                Debug.LogWarning($"'{fileName}'은(는) 런타임 진입점(OnAssemblyLoaded 등 생명주기 메서드, 생성된 등록 코드, 모듈 초기화자)이 있지만 빌드에서 제거되었습니다. " +
                    "아무도 참조하지 않고 생명주기로만 끼어드는 플러그인식 어셈블리라면 [assembly: UnityEngine.Scripting.AlwaysLinkAssembly]를 추가하고 생명주기 메서드에 [Preserve]를 붙이세요(ROS0040 참고). " +
                    "아무도 쓰지 않는 기능이라면 무시해도 됩니다.");
            }
        }

        static bool HasEntryPoint(string path)
        {
            using FileStream stream = File.OpenRead(path);
            using PEReader peReader = new PEReader(stream);
            if (!peReader.HasMetadata)
                return false;

            MetadataReader reader = peReader.GetMetadataReader();

            // 타입 레지스트리와 마일스톤의 소스 생성기가 만든 등록 클래스. 코어가 로드된 어셈블리마다 이름으로 찾아 호출한다.
            foreach (TypeDefinitionHandle typeHandle in reader.TypeDefinitions)
            {
                string typeName = reader.GetString(reader.GetTypeDefinition(typeHandle).Name);
                if (typeName.StartsWith("__Runi", StringComparison.Ordinal) && typeName.EndsWith("Initialization", StringComparison.Ordinal))
                    return true;
            }

            foreach (MethodDefinitionHandle methodHandle in reader.MethodDefinitions)
            {
                MethodDefinition method = reader.GetMethodDefinition(methodHandle);
                string methodName = reader.GetString(method.Name);

                // ILPP는 사용자 생명주기 메서드마다 '<형식>_<메서드>_RegisterLifecycleMethod' 등록 메서드를 만든다.
                // 컴포넌트 팩토리(*__SFR)는 접두사 없는 'RegisterLifecycleMethod'이고, Burst 잡 등록은 등록 메서드를 만들지 않으므로 걸리지 않는다.
                if (methodName.EndsWith("_RegisterLifecycleMethod", StringComparison.Ordinal))
                    return true;

                // 모듈 초기화자
                if (methodName == ".cctor" && reader.GetString(reader.GetTypeDefinition(method.GetDeclaringType()).Name) == "<Module>")
                    return true;
            }

            return false;
        }
    }
}
