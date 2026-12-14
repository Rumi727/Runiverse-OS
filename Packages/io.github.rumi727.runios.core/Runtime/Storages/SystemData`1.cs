#nullable enable
using RuniOS.Resource;
using RuniOS.Settings;

namespace RuniOS.Storages
{
    /// <summary>
    /// Serves as the base class for data shared by every user of the computer.<br/>
    /// 컴퓨터의 모든 유저가 공유하는 데이터의 기본 클래스입니다.
    /// </summary>
    /// <typeparam name="T">
    /// The data type itself. Its public properties are stored.<br/>
    /// 데이터 타입 자신입니다. 이 타입의 public 속성이 저장됩니다.
    /// </typeparam>
    /// <param name="storage">
    /// The storage of the namespace that owns the data.<br/>
    /// 데이터를 소유하는 네임스페이스의 저장소입니다.
    /// </param>
    /// <param name="name">
    /// The file name without an extension. It must be unique among the data of the same namespace.<br/>
    /// 확장자를 뺀 파일 이름입니다. 같은 네임스페이스의 데이터 사이에서 겹치지 않아야 합니다.
    /// </param>
    public abstract class SystemData<T>(Storage storage, string name) : StoredData<T>(StorageScope.system, storage, name) where T : SystemData<T>, new()
    {
        /// <summary>
        /// Creates an entry that reads and writes one property of this data as a setting.<br/>
        /// 이 데이터의 속성 하나를 설정으로 읽고 쓰는 항목을 만듭니다.
        /// </summary>
        /// <typeparam name="TValue">
        /// The type of the setting value.<br/>
        /// 설정 값의 타입입니다.
        /// </typeparam>
        /// <param name="name">
        /// The name that identifies the setting within this data. It must consist of characters allowed in an <see cref="Identifier"/> path, and it is usually the property name in snake case.<br/>
        /// 이 데이터 안에서 설정을 식별하는 이름입니다. <see cref="Identifier"/> 경로에 쓸 수 있는 문자로 이루어져야 하며, 보통 속성 이름을 snake case로 바꾼 것입니다.
        /// </param>
        /// <param name="getter">
        /// The function that reads the value from the data.<br/>
        /// 데이터에서 값을 읽는 함수입니다.
        /// </param>
        /// <param name="setter">
        /// The function that writes the value to the data.<br/>
        /// 데이터에 값을 쓰는 함수입니다.
        /// </param>
        /// <param name="group">
        /// The group that the setting is shown in, or <see langword="null"/> if it belongs to no group.<br/>
        /// 설정이 표시될 그룹이며, 어느 그룹에도 속하지 않으면 <see langword="null"/>입니다.
        /// </param>
        /// <param name="order">
        /// The position of the setting within its group. Lower values come first.<br/>
        /// 그룹 안에서의 설정 순서입니다. 값이 작을수록 앞에 옵니다.
        /// </param>
        /// <returns>
        /// An entry that refers to the data shared by every user.<br/>
        /// 모든 유저가 공유하는 데이터를 가리키는 항목을 반환합니다.
        /// </returns>
        protected static SettingEntry<TValue> CreateSettingEntry<TValue>(string name, Func<T, TValue> getter, Action<T, TValue> setter, Identifier? group = null, int order = 0)
            => new StoredSettingEntry<T, TValue>(name, getter, setter, false, group, order);
    }
}