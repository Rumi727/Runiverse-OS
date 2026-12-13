#nullable enable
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
    public abstract class SystemData<T>(Storage storage, string name) : StoredData<T>(StorageScope.system, storage, name) where T : SystemData<T>, new();
}