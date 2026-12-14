#nullable enable
using Newtonsoft.Json;
using RuniOS.IO;
using RuniOS.Resource;
using System.IO;
using Unity.Scripting.LifecycleManagement;

namespace RuniOS.Storages
{
    /// <summary>
    /// Represents data that is stored in a single JSON file.<br/>
    /// JSON 파일 하나에 저장되는 데이터를 나타냅니다.
    /// </summary>
    /// <remarks>
    /// Inherit <see cref="SystemData{T}"/> or <see cref="UserData{T}"/> to define data.<br/>
    /// 데이터를 정의하려면 <see cref="SystemData{T}"/>나 <see cref="UserData{T}"/>를 상속합니다.
    /// </remarks>
    // 파생 클래스의 public 프로퍼티가 그대로 저장되므로, 이 클래스에는 public 인스턴스 멤버를 두지 않습니다.
    public abstract partial class StoredData
    {
        static readonly Dictionary<PhysicalPath, StoredData> loaded = [];

        // 기본 설정은 기본값이 들어 있는 리스트에 읽은 값을 덧붙입니다.
        private protected static JsonSerializerSettings serializerSettings { get; } = new JsonSerializerSettings
        {
            ObjectCreationHandling = ObjectCreationHandling.Replace
        };

        // 일부 어셈블리만 다시 로드되면 이전 타입의 데이터가 남아 새 타입과 파일이 겹치므로 비워야 합니다.
        [OnCodeUnloading]
        static void OnCodeUnloading() => SaveAll();

        /// <summary>
        /// Saves all the loaded data and removes it from memory, so that the next access reads the files again.<br/>
        /// 로드된 데이터를 모두 저장하고 메모리에서 비워, 다음에 접근할 때 파일을 다시 읽게 합니다.
        /// </summary>
        internal static void SaveAll()
        {
            foreach (StoredData data in loaded.Values)
            {
                try
                {
                    data.Write();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }

                data.Unload();
            }

            loaded.Clear();
        }

        /// <summary>
        /// Saves the loaded data of the specified <paramref name="scope"/> and removes it from memory.<br/>
        /// If any of it cannot be saved, the exception is thrown and nothing is removed.
        /// <br/><br/>
        /// 지정된 <paramref name="scope"/>의 로드된 데이터를 저장하고 메모리에서 비웁니다.<br/>
        /// 하나라도 저장할 수 없으면 예외가 발생하고 아무것도 비우지 않습니다.
        /// </summary>
        internal static void SaveAndUnload(StorageScope scope)
        {
            foreach (StoredData data in loaded.Values)
            {
                if (data.scope == scope)
                    data.Write();
            }

            foreach (StoredData data in loaded.Values)
            {
                if (data.scope != scope)
                    continue;

                data.Unload();
                loaded.Remove(data.filePath);
            }
        }

        private protected StorageScope scope { get; }
        private protected PhysicalPath filePath { get; }

        readonly string nameSpace;
        readonly string name;

        private protected StoredData(StorageScope scope, Storage storage, string name)
        {
            this.scope = scope;
            nameSpace = storage.nameSpace;
            this.name = name;

            filePath = storage.GetPhysicalPath(scope, $"data/{name}.json");
        }

        internal Identifier GetSettingId(string settingName) => new Identifier(nameSpace, $"{name}.{settingName}");

        private protected void Register()
        {
            if (!loaded.TryAdd(filePath, this))
                throw new InvalidOperationException($"'{GetType()}' uses the same file as '{loaded[filePath].GetType()}': {filePath}");
        }

        private protected void Write()
        {
            string path = filePath;
            string tempPath = path + ".tmp";
            string json = JsonConvert.SerializeObject(this, Formatting.Indented, serializerSettings);

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            // 쓰는 도중에 프로세스가 종료되어도 기존 파일이 남도록, 다 쓴 뒤에 교체합니다.
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, path, true);
        }

        private protected abstract void Unload();
    }
}