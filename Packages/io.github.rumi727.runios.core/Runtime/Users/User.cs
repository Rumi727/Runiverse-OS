#nullable enable
using Newtonsoft.Json;
using RuniOS.IO;
using RuniOS.Storages;

namespace RuniOS.Users
{
    /// <summary>
    /// Represents a local user that owns its own persistent data.<br/>
    /// 자신만의 영구 데이터를 소유하는 로컬 유저를 나타냅니다.
    /// </summary>
    /// <remarks>
    /// The same user can be represented by different instances over time, so compare <see cref="id"/> instead of references.<br/>
    /// 같은 유저라도 시간이 지나면 다른 인스턴스로 나타날 수 있으므로, 참조 대신 <see cref="id"/>를 비교해야 합니다.
    /// </remarks>
    public sealed class User
    {
        /// <summary>
        /// Gets the identifier that distinguishes this user from the others.<br/>
        /// 이 유저를 다른 유저와 구분하는 식별자를 가져옵니다.
        /// </summary>
        public Guid id { get; }

        /// <summary>
        /// Gets the display name of this user. Different users can have the same name.<br/>
        /// 이 유저의 표시 이름을 가져옵니다. 서로 다른 유저가 같은 이름을 가질 수 있습니다.
        /// </summary>
        public string name { get; internal set; }

        /// <summary>
        /// Gets the scope of the persistent files owned by this user.<br/>
        /// 이 유저가 소유하는 영구 파일의 스코프를 가져옵니다.
        /// </summary>
        [JsonIgnore]
        public StorageScope scope { get; }

        [JsonConstructor]
        internal User(Guid id, string name)
        {
            this.id = id;
            this.name = name;

            scope = new StorageScope((RuniPath)$"users/{id:N}");
        }
    }
}