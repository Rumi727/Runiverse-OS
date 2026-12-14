#nullable enable
using RuniOS.Users;

namespace RuniOS.Storages
{
    /// <summary>
    /// Serves as the base class for data that is stored separately for each user.<br/>
    /// 유저마다 따로 저장되는 데이터의 기본 클래스입니다.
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
    /// <remarks>
    /// The current data always belongs to <see cref="UserManager.current"/>. When the user is switched, the data is saved and replaced by that of the new user.<br/>
    /// 현재 데이터는 항상 <see cref="UserManager.current"/>의 것입니다. 유저가 전환되면 데이터가 저장되고 새 유저의 데이터로 교체됩니다.
    /// </remarks>
    public abstract class UserData<T>(Storage storage, string name) : StoredData<T>(UserManager.current.scope, storage, name) where T : UserData<T>, new();
}