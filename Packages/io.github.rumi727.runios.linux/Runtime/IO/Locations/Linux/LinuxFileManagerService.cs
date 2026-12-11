#nullable enable
using Cysharp.Threading.Tasks;
using RuniOS.IO.Locations.Linux.DBus;
using RuniOS.Services;
using RuniOS.Resource;
using Tmds.DBus.Protocol;

namespace RuniOS.IO.Locations.Linux
{
    /// <summary>
    /// Shows paths in the file manager through the freedesktop FileManager1 D-Bus interface.<br/>
    /// freedesktop FileManager1 D-Bus 인터페이스로 파일 관리자에서 경로를 보여 줍니다.
    /// </summary>
    public sealed partial class LinuxFileManagerService : IFileManagerService
    {
        const string fileManager1ServiceName = "org.freedesktop.FileManager1";
        const string fileManager1Path = "/org/freedesktop/FileManager1";

        LinuxFileManagerService() { }

        /// <summary>
        /// Gets the Linux file manager service instance.<br/>
        /// Linux 파일 관리자 서비스 인스턴스를 가져옵니다.
        /// </summary>
        public static LinuxFileManagerService instance { get; } = new();

        /// <summary>
        /// The identifier of the Linux file manager service.<br/>
        /// Linux 파일 관리자 서비스의 식별자입니다.
        /// </summary>
        public static readonly Identifier id = new Identifier("runios", "file-manager/linux");
        Identifier IService.id => id;

        /// <summary>
        /// Asynchronously opens the specified folder in the file manager.<br/>
        /// 지정한 폴더를 파일 관리자에서 비동기로 엽니다.
        /// </summary>
        public static async UniTask ShowFolder(PhysicalPath path)
        {
            FileManager1 fileManager = await GetFileManager();
            await fileManager.ShowFoldersAsync([new Uri(path).AbsoluteUri], string.Empty);
        }

        /// <summary>
        /// Asynchronously opens the folders containing the specified items in the file manager and selects the items.<br/>
        /// 지정한 항목이 들어 있는 폴더를 파일 관리자에서 비동기로 열고 항목을 선택합니다.
        /// </summary>
        public static async UniTask ShowItems(IEnumerable<PhysicalPath> paths)
        {
            FileManager1 fileManager = await GetFileManager();
            await fileManager.ShowItemsAsync(paths.Select(static x => new Uri(x).AbsoluteUri).ToArray(), string.Empty);
        }

        static async UniTask<FileManager1> GetFileManager()
        {
            DBusConnection connection = DBusConnection.Session;
            await connection.ConnectAsync();

            return new FileManager1(connection, fileManager1ServiceName, new ObjectPath(fileManager1Path));
        }

        UniTask IFileManagerService.ShowFolder(PhysicalPath path) => ShowFolder(path);
        UniTask IFileManagerService.ShowItems(IEnumerable<PhysicalPath> paths) => ShowItems(paths);

#if UNITY_EDITOR_LINUX || !UNITY_EDITOR
        [UnityEngine.Scripting.Preserve]
        [Unity.Scripting.LifecycleManagement.OnAssemblyLoaded]
        static void OnAssemblyLoaded() => ServiceRegistry.Register(instance);

        [UnityEngine.Scripting.Preserve]
        [Unity.Scripting.LifecycleManagement.OnAssemblyUnloading]
        static void OnAssemblyUnloading()
        {
            ServiceRegistry.Unregister(instance);

            // 공유 연결의 소켓 수신 대기가 언로드되는 ALC를 붙잡지 않도록 연결을 끊습니다.
            DBusConnection.Session.Dispose();
        }
#endif
    }
}
