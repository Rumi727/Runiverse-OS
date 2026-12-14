#nullable enable
using RuniOS.Resource;
using RuniOS.Storages;
using RuniOS.Texts;
using RuniOS.Users;
using System.IO;

namespace RuniOS.Settings
{
    /// <summary>
    /// Represents a single setting that reads and writes a property of stored data and reports its changes.<br/>
    /// 저장되는 데이터의 속성 하나를 읽고 쓰며 변경을 알리는 설정 항목을 나타냅니다.
    /// </summary>
    /// <typeparam name="T">
    /// The type of the setting value.<br/>
    /// 설정 값의 타입입니다.
    /// </typeparam>
    /// <remarks>
    /// An entry does not hold the value itself, so it stays valid when the data is unloaded or the user is switched.<br/>
    /// This type can only be used on the main thread.
    /// <br/><br/>
    /// 항목은 값을 직접 들고 있지 않으므로, 데이터가 비워지거나 유저가 전환되어도 계속 사용할 수 있습니다.<br/>
    /// 이 타입은 메인 스레드에서만 사용할 수 있습니다.
    /// </remarks>
    public abstract class SettingEntry<T>
    {
        private protected SettingEntry(Identifier? group, int order)
        {
            this.group = group;
            this.order = order;
        }

        /// <summary>
        /// Gets the identifier of the setting, whose path is the data name and the setting name joined by a dot.<br/>
        /// 설정의 식별자를 가져옵니다. 경로는 데이터 이름과 설정 이름을 점으로 이은 것입니다.
        /// </summary>
        public abstract Identifier id { get; }

        /// <summary>
        /// Gets the group that the setting is shown in, or <see langword="null"/> if it belongs to no group. The path can be divided into levels with <c>/</c>.<br/>
        /// 설정이 표시될 그룹을 가져오며, 어느 그룹에도 속하지 않으면 <see langword="null"/>입니다. 경로는 <c>/</c>로 단계를 나눌 수 있습니다.
        /// </summary>
        public Identifier? group { get; }

        /// <summary>
        /// Gets the position of the setting within its group. Lower values come first.<br/>
        /// 그룹 안에서의 설정 순서를 가져옵니다. 값이 작을수록 앞에 옵니다.
        /// </summary>
        public int order { get; }

        /// <summary>
        /// Gets the display name of the setting, translated with the key <c>setting.&lt;id path&gt;.name</c>.<br/>
        /// <c>setting.&lt;식별자 경로&gt;.name</c> 키로 번역되는 설정의 표시 이름을 가져옵니다.
        /// </summary>
        public Text name => field ??= GetText("name");

        /// <summary>
        /// Gets the description of the setting, translated with the key <c>setting.&lt;id path&gt;.description</c>.<br/>
        /// <c>setting.&lt;식별자 경로&gt;.description</c> 키로 번역되는 설정의 설명을 가져옵니다.
        /// </summary>
        public Text description => field ??= GetText("description");

        /// <summary>
        /// Gets or sets the current value. Setting it does not save the data; see <see cref="Save"/>.<br/>
        /// 현재 값을 가져오거나 설정합니다. 설정해도 데이터가 저장되지는 않습니다. <see cref="Save"/>를 참고하십시오.
        /// </summary>
        /// <remarks>
        /// Changes made inside a mutable value, such as a list, are not detected. Assign a new instance instead.<br/>
        /// 리스트처럼 변경 가능한 값의 내용을 바꾼 것은 감지되지 않습니다. 대신 새 인스턴스를 대입하십시오.
        /// </remarks>
        /// <exception cref="IOException">
        /// May be thrown when the data is not loaded yet and its file cannot be read.<br/>
        /// 데이터가 아직 로드되지 않았고 파일을 읽을 수 없는 경우 발생할 수 있습니다.
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        /// May be thrown when the data is not loaded yet and access to its file is denied.<br/>
        /// 데이터가 아직 로드되지 않았고 파일에 대한 접근이 거부된 경우 발생할 수 있습니다.
        /// </exception>
        public abstract T value { get; set; }

        /// <summary>
        /// Gets the value that the setting has when nothing is stored.<br/>
        /// 저장된 값이 없을 때 설정이 가지는 값을 가져옵니다.
        /// </summary>
        public abstract T defaultValue { get; }

        /// <summary>
        /// Occurs after <see cref="value"/> has been set to a different value.<br/>
        /// If the data belongs to a user, it also occurs after the current user has been switched, even when both users have the same value.
        /// <br/><br/>
        /// <see cref="value"/>가 다른 값으로 설정된 뒤에 발생합니다.<br/>
        /// 유저별 데이터라면 현재 유저가 전환된 뒤에도 발생하며, 이때는 두 유저의 값이 같아도 발생합니다.
        /// </summary>
        /// <seealso cref="UserManager.currentChanged"/>
        public abstract event Action? onChanged;

        /// <summary>
        /// Saves the data that contains this setting to the file immediately.<br/>
        /// 이 설정이 들어 있는 데이터를 파일에 즉시 저장합니다.
        /// </summary>
        /// <remarks>
        /// Loaded data is saved automatically when the application quits, as described in <see cref="StoredData{T}"/>.<br/>
        /// <see cref="StoredData{T}"/>에 설명된 대로, 로드된 데이터는 애플리케이션이 종료될 때 자동으로 저장됩니다.
        /// </remarks>
        /// <exception cref="IOException">
        /// May be thrown when the file cannot be written.<br/>
        /// 파일을 쓸 수 없는 경우 발생할 수 있습니다.
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        /// May be thrown when access to the file is denied.<br/>
        /// 파일에 대한 접근이 거부된 경우 발생할 수 있습니다.
        /// </exception>
        public abstract void Save();

        Text GetText(string key)
        {
            Identifier id = this.id;
            return Text.Local(new Identifier(id.nameSpace, $"setting.{id.path}.{key}"));
        }
    }
}