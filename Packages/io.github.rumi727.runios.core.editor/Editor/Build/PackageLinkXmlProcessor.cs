#nullable enable
using System.IO;
using System.Xml.Linq;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.UnityLinker;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RuniOS.Editor
{
    /// <summary>
    /// 패키지 루트에 있는 <c>linkmerge.xml</c>을 하나로 합쳐 UnityLinker에 넘깁니다.
    /// UnityLinker는 <c>Assets</c> 밖의 link.xml을 읽지 않으므로 패키지의 보존 규칙은 이 프로세서로 전달합니다.
    /// </summary>
    public sealed class PackageLinkXmlProcessor : IUnityLinkerProcessor
    {
        const string FileName = "linkmerge.xml";
        const string OutputPath = "Temp/RuniOS/PackageLink.xml";

        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            // 빌드마다 한 번만 실행되므로 XDocument 할당은 문제되지 않음
            XElement linker = new XElement("linker");
            foreach (PackageInfo package in PackageInfo.GetAllRegisteredPackages())
            {
                string path = Path.Combine(package.resolvedPath, FileName);
                if (File.Exists(path))
                    linker.Add(XDocument.Load(path).Root!.Elements());
            }

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath)!);
            new XDocument(linker).Save(OutputPath);

            return Path.GetFullPath(OutputPath);
        }
    }
}
