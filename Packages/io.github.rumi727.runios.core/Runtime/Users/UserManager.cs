#nullable enable
using Cysharp.Threading.Tasks;
using RuniOS.Storages;
using System.IO;
using System.Threading;

namespace RuniOS.Users
{
    /// <summary>
    /// Manages the local users and the current user.<br/>
    /// 로컬 유저들과 현재 유저를 관리합니다.
    /// </summary>
    /// <remarks>
    /// There is always a current user. If no user exists, a default user is created.<br/>
    /// This type can only be used on the main thread.
    /// <br/><br/>
    /// 현재 유저는 항상 존재합니다. 유저가 한 명도 없으면 기본 유저를 만듭니다.<br/>
    /// 이 타입은 메인 스레드에서만 사용할 수 있습니다.
    /// </remarks>
    public static class UserManager
    {
        // OS 계정 이름은 실명인 경우가 많아 다른 사람에게 공개될 수 있으므로 쓰지 않습니다.
        const string defaultUserName = "User";

        static UserListData data
        {
            get
            {
                UserListData data = UserListData.current;
                if (data.users.Count == 0)
                {
                    User user = new User(Guid.NewGuid(), defaultUserName);

                    data.users.Add(user);
                    data.currentUserId = user.id;

                    UserListData.Save();
                }

                return data;
            }
        }

        /// <summary>
        /// Gets all the users. The list always contains at least one user.<br/>
        /// 모든 유저를 가져옵니다. 목록에는 항상 한 명 이상의 유저가 있습니다.
        /// </summary>
        public static IReadOnlyList<User> users => data.users;

        /// <summary>
        /// Gets the current user.<br/>
        /// 현재 유저를 가져옵니다.
        /// </summary>
        public static User current
        {
            get
            {
                UserListData data = UserManager.data;
                return Find(data, data.currentUserId) ?? data.users[0];
            }
        }

        /// <summary>
        /// Gets the token that is canceled when the current user is switched to another one.<br/>
        /// Pass it to operations whose result is only meaningful for the current user. Do not pass it to a write that must be completed.
        /// <br/><br/>
        /// 현재 유저가 다른 유저로 전환될 때 취소되는 토큰을 가져옵니다.<br/>
        /// 결과가 현재 유저에게만 의미 있는 작업에 전달합니다. 끝까지 마쳐야 하는 쓰기에는 전달하지 마십시오.
        /// </summary>
        public static CancellationToken currentCancellationToken => cancellation.Token;
        static CancellationTokenSource cancellation = new CancellationTokenSource();

        /// <summary>
        /// Occurs after the current user has been switched. <see cref="UserData{T}"/> already refers to the new user.<br/>
        /// 현재 유저가 전환된 뒤에 발생합니다. 이때 <see cref="UserData{T}"/>는 이미 새 유저를 가리킵니다.
        /// </summary>
        public static event Action? currentChanged;

        /// <summary>
        /// Creates a new user without switching to it.<br/>
        /// 새 유저를 만듭니다. 만든 유저로 전환하지는 않습니다.
        /// </summary>
        /// <param name="name">
        /// The display name of the user.<br/>
        /// 유저의 표시 이름입니다.
        /// </param>
        /// <returns>
        /// The created user.<br/>
        /// 만들어진 유저를 반환합니다.
        /// </returns>
        /// <exception cref="IOException">
        /// May be thrown when the user list cannot be saved. The user has already been added to the list.<br/>
        /// 유저 목록을 저장할 수 없는 경우 발생할 수 있습니다. 이때 유저는 이미 목록에 추가되어 있습니다.
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        /// May be thrown when access to the user list file is denied. The user has already been added to the list.<br/>
        /// 유저 목록 파일에 대한 접근이 거부된 경우 발생할 수 있습니다. 이때 유저는 이미 목록에 추가되어 있습니다.
        /// </exception>
        public static User Create(string name)
        {
            User user = new User(Guid.NewGuid(), name);

            data.users.Add(user);
            UserListData.Save();

            return user;
        }

        /// <summary>
        /// Changes the display name of the specified <paramref name="user"/>.<br/>
        /// 지정된 <paramref name="user"/>의 표시 이름을 바꿉니다.
        /// </summary>
        /// <param name="user">
        /// The user to rename.<br/>
        /// 이름을 바꿀 유저입니다.
        /// </param>
        /// <param name="name">
        /// The new display name.<br/>
        /// 새 표시 이름입니다.
        /// </param>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="user"/> is not in the user list.<br/>
        /// <paramref name="user"/>가 유저 목록에 없는 경우 발생합니다.
        /// </exception>
        /// <exception cref="IOException">
        /// May be thrown when the user list cannot be saved. The name has already been changed in memory.<br/>
        /// 유저 목록을 저장할 수 없는 경우 발생할 수 있습니다. 이때 메모리의 이름은 이미 바뀌어 있습니다.
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        /// May be thrown when access to the user list file is denied. The name has already been changed in memory.<br/>
        /// 유저 목록 파일에 대한 접근이 거부된 경우 발생할 수 있습니다. 이때 메모리의 이름은 이미 바뀌어 있습니다.
        /// </exception>
        public static void Rename(User user, string name)
        {
            GetListed(user).name = name;
            UserListData.Save();
        }

        /// <summary>
        /// Saves the data of the current user and switches to the specified <paramref name="user"/>. Nothing happens if it is already the current user.<br/>
        /// 현재 유저의 데이터를 저장하고 지정된 <paramref name="user"/>로 전환합니다. 이미 현재 유저라면 아무 일도 일어나지 않습니다.
        /// </summary>
        /// <param name="user">
        /// The user to switch to.<br/>
        /// 전환할 유저입니다.
        /// </param>
        /// <remarks>
        /// If the data of the current user cannot be saved, the user is not switched.<br/>
        /// If only the user list cannot be saved, the user has already been switched when the exception is thrown.
        /// <br/><br/>
        /// 현재 유저의 데이터를 저장할 수 없으면 유저는 전환되지 않습니다.<br/>
        /// 유저 목록만 저장할 수 없는 경우에는, 예외가 발생했을 때 유저가 이미 전환되어 있습니다.
        /// </remarks>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="user"/> is not in the user list.<br/>
        /// <paramref name="user"/>가 유저 목록에 없는 경우 발생합니다.
        /// </exception>
        /// <exception cref="IOException">
        /// May be thrown when the data of the current user or the user list cannot be saved.<br/>
        /// 현재 유저의 데이터나 유저 목록을 저장할 수 없는 경우 발생할 수 있습니다.
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        /// May be thrown when access to the file of the data or the user list is denied.<br/>
        /// 데이터 파일이나 유저 목록 파일에 대한 접근이 거부된 경우 발생할 수 있습니다.
        /// </exception>
        public static void Switch(User user)
        {
            user = GetListed(user);

            User previous = current;
            if (user.id == previous.id)
                return;

            StoredData.SaveAndUnload(previous.scope);
            data.currentUserId = user.id;

            CancellationTokenSource previousCancellation = cancellation;
            cancellation = new CancellationTokenSource();

            try
            {
                previousCancellation.Cancel();
            }
            catch (Exception e)
            {
                // 유저는 이미 바뀌었으므로, 취소 콜백이 실패해도 전환을 알려야 합니다.
                Debug.LogException(e);
            }

            currentChanged.SafeInvoke();

            // 저장에 실패해도 전환은 끝난 상태가 되도록 마지막에 저장합니다.
            UserListData.Save();
        }

        /// <summary>
        /// Removes the specified <paramref name="user"/> from the user list and permanently deletes all of its files.<br/>
        /// 지정된 <paramref name="user"/>를 유저 목록에서 제거하고 모든 파일을 영구적으로 삭제합니다.
        /// </summary>
        /// <param name="user">
        /// The user to delete. It cannot be the current user.<br/>
        /// 삭제할 유저입니다. 현재 유저는 삭제할 수 없습니다.
        /// </param>
        /// <returns>
        /// An asynchronous operation that represents completion of the deletion.<br/>
        /// 삭제 완료를 나타내는 비동기 작업입니다.
        /// </returns>
        /// <remarks>
        /// If the files cannot be deleted, the user has already been removed from the list and the remaining files are left on the disk.<br/>
        /// 파일을 삭제할 수 없는 경우, 유저는 이미 목록에서 제거되어 있고 남은 파일은 디스크에 그대로 남습니다.
        /// </remarks>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="user"/> is not in the user list.<br/>
        /// <paramref name="user"/>가 유저 목록에 없는 경우 발생합니다.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when <paramref name="user"/> is the current user.<br/>
        /// <paramref name="user"/>가 현재 유저인 경우 발생합니다.
        /// </exception>
        /// <exception cref="IOException">
        /// May be thrown when the user list cannot be saved or the files cannot be deleted.<br/>
        /// 유저 목록을 저장할 수 없거나 파일을 삭제할 수 없는 경우 발생할 수 있습니다.
        /// </exception>
        /// <exception cref="UnauthorizedAccessException">
        /// May be thrown when access to the user list file or the files of the user is denied.<br/>
        /// 유저 목록 파일이나 유저의 파일에 대한 접근이 거부된 경우 발생할 수 있습니다.
        /// </exception>
        public static async UniTask Delete(User user)
        {
            user = GetListed(user);
            if (user.id == current.id)
                throw new InvalidOperationException("The current user cannot be deleted. Switch to another user first.");

            // 파일을 지우다 중단되어도 반쯤 지워진 유저가 목록에 남지 않도록 먼저 제거합니다.
            data.users.Remove(user);
            UserListData.Save();

            string path = Storage.GetScopePath(user.scope);

            // 파일이 많으면 오래 걸리므로 메인 스레드를 막지 않습니다.
            await UniTask.RunOnThreadPool(() =>
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, true);
            });
        }

        // 데이터를 다시 로드하면 같은 유저의 인스턴스가 바뀌므로, 목록에 있는 인스턴스를 id로 찾습니다.
        static User GetListed(User user) => Find(data, user.id) ?? throw new ArgumentException($"The user is not in the user list: {user.id}", nameof(user));

        static User? Find(UserListData data, Guid id)
        {
            foreach (User user in data.users)
            {
                if (user.id == id)
                    return user;
            }

            return null;
        }
    }
}