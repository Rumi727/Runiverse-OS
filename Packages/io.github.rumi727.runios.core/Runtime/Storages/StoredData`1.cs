#nullable enable
using Newtonsoft.Json;
using System.IO;

namespace RuniOS.Storages
{
    /// <summary>
    /// Provides loading and saving for the data type <typeparamref name="T"/>, which has a single current instance.<br/>
    /// 현재 인스턴스를 하나만 갖는 데이터 타입 <typeparamref name="T"/>의 로드와 저장을 제공합니다.
    /// </summary>
    /// <typeparam name="T">
    /// The data type itself. Its public properties are stored.<br/>
    /// 데이터 타입 자신입니다. 이 타입의 public 속성이 저장됩니다.
    /// </typeparam>
    /// <remarks>
    /// This type can only be used on the main thread.<br/>
    /// Loaded data is saved automatically when the application quits. Outside play mode, call <see cref="Save"/> after changing it.
    /// <br/><br/>
    /// 이 타입은 메인 스레드에서만 사용할 수 있습니다.<br/>
    /// 로드된 데이터는 애플리케이션이 종료될 때 자동으로 저장됩니다. 플레이 모드가 아닐 때는 바꾼 뒤 <see cref="Save"/>를 호출해야 합니다.
    /// </remarks>
    public abstract class StoredData<T> : StoredData where T : StoredData<T>, new()
    {
        /// <summary>
        /// Gets the current data, loading it from the file on the first access.<br/>
        /// Values that are not in the file keep their defaults. If the file cannot be parsed, it is renamed with the <c>.broken</c> extension and the defaults are used.
        /// <br/><br/>
        /// 현재 데이터를 가져오며, 처음 접근할 때 파일에서 로드합니다.<br/>
        /// 파일에 없는 값은 기본값으로 남습니다. 파일을 해석할 수 없으면 이름에 <c>.broken</c>을 붙여 옮기고 기본값을 사용합니다.
        /// </summary>
        /// <remarks>
        /// The instance is replaced when the data is unloaded, and changes made to an old instance are lost. Do not keep it across an <see langword="await"/>.<br/>
        /// 데이터가 비워지면 인스턴스가 교체되며, 이전 인스턴스를 바꾼 내용은 사라집니다. <see langword="await"/>를 넘겨 들고 있지 마십시오.
        /// </remarks>
        /// <exception cref="IOException">
        /// May be thrown on the first access when the file exists but cannot be read.<br/>
        /// 처음 접근할 때 파일이 있지만 읽을 수 없는 경우 발생할 수 있습니다.
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        /// May be thrown on the first access when the file exists but access to it is denied.<br/>
        /// 처음 접근할 때 파일이 있지만 접근이 거부된 경우 발생할 수 있습니다.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown on the first access when another data type already uses the same file.<br/>
        /// 처음 접근할 때 다른 데이터 타입이 이미 같은 파일을 사용하고 있는 경우 발생합니다.
        /// </exception>
        public static T current => _current ??= Load();
        static T? _current;

        private protected StoredData(StorageScope scope, Storage storage, string name) : base(scope, storage, name) { }

        /// <summary>
        /// Saves the current data to the file immediately.<br/>
        /// 현재 데이터를 파일에 즉시 저장합니다.
        /// </summary>
        /// <exception cref="IOException">
        /// May be thrown when the file cannot be written.<br/>
        /// 파일을 쓸 수 없는 경우 발생할 수 있습니다.
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        /// May be thrown when access to the file is denied.<br/>
        /// 파일에 대한 접근이 거부된 경우 발생할 수 있습니다.
        /// </exception>
        public static void Save() => current.Write();

        // 첫 접근과 종료 시점에는 기다릴 수 없고 IIOProvider는 동기로 끝난다고 보장하지 않으므로, System.IO를 직접 씁니다.
        static T Load()
        {
            T data = new T();
            string path = data.filePath;

            if (File.Exists(path))
            {
                // 읽기에 실패했을 때 기본값을 쓰면 종료할 때 멀쩡한 파일을 덮어쓰므로, 예외를 잡지 않습니다.
                string json = File.ReadAllText(path);

                try
                {
                    JsonConvert.PopulateObject(json, data, serializerSettings);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    File.Move(path, path + ".broken", true);

                    // 일부 값만 채워졌을 수 있으므로 새로 만듭니다.
                    data = new T();
                }
            }

            data.Register();
            return data;
        }

        private protected sealed override void Unload() => _current = null;
    }
}