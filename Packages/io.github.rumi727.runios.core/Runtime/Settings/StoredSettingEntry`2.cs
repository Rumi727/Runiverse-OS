#nullable enable
using RuniOS.Resource;
using RuniOS.Storages;
using RuniOS.Users;

namespace RuniOS.Settings
{
    sealed class StoredSettingEntry<TData, T>(string settingName, Func<TData, T> getter, Action<TData, T> setter, bool isUserData, Identifier? group, int order) : SettingEntry<T>(group, order) where TData : StoredData<TData>, new()
    {
        // 정적 초기화 중에 데이터를 로드하다 실패하면 그 타입을 계속 쓸 수 없게 되므로, 처음 읽을 때 정합니다.
        public override Identifier id => _id ??= StoredData<TData>.current.GetSettingId(settingName);
        Identifier? _id;

        public override T value
        {
            get => getter(StoredData<TData>.current);
            set
            {
                TData data = StoredData<TData>.current;
                T previous = getter(data);

                setter(data, value);

                // 속성이 값을 고쳐서 저장할 수 있으므로 다시 읽어 비교합니다.
                if (!EqualityComparer<T>.Default.Equals(previous, getter(data)))
                    _changed.SafeInvoke();
            }
        }

        public override T defaultValue => getter(new TData());

        // 구독자가 있는 동안만 UserManager가 이 항목을 참조하게 합니다.
        public override event Action? onChanged
        {
            add
            {
                if (isUserData && _changed == null)
                    UserManager.currentChanged += OnUserChanged;

                _changed += value;
            }
            remove
            {
                bool hadHandler = _changed != null;
                _changed -= value;

                if (isUserData && hadHandler && _changed == null)
                    UserManager.currentChanged -= OnUserChanged;
            }
        }
        Action? _changed;

        public override void Save() => StoredData<TData>.Save();

        void OnUserChanged() => _changed.SafeInvoke();
    }
}