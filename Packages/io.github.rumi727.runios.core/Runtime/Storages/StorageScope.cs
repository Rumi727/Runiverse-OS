#nullable enable
using RuniOS.IO;

namespace RuniOS.Storages
{
    /// <summary>
    /// Identifies whose data is stored, such as data shared by the whole computer.<br/>
    /// 컴퓨터 전체가 공유하는 데이터처럼, 누구의 데이터를 저장하는지 식별합니다.
    /// </summary>
    /// <remarks>
    /// A scope always refers to the same location, so it can be kept for the whole duration of an asynchronous operation.
    /// <br/><br/>
    /// 스코프는 항상 같은 위치를 가리키므로, 비동기 작업이 끝날 때까지 계속 들고 있을 수 있습니다.
    /// </remarks>
    public readonly record struct StorageScope
    {
        /// <summary>
        /// Gets the scope of the data shared by every user of the computer.<br/>
        /// 컴퓨터의 모든 유저가 공유하는 데이터의 스코프를 가져옵니다.
        /// </summary>
        public static StorageScope system { get; } = new StorageScope((RuniPath)"system");

        internal RuniPath root { get; }

        internal StorageScope(RuniPath root) => this.root = root;
    }
}