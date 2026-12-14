#nullable enable
using RuniOS.Storages;

namespace RuniOS.Users
{
    sealed class UserListData() : SystemData<UserListData>(Kernel.storage, "users")
    {
        public List<User> users { get; set; } = [];
        public Guid currentUserId { get; set; }
    }
}