#nullable enable
using RuniOS.Storages;

namespace RuniOS.Localizations
{
    sealed partial class LocalizationUserData() : UserData<LocalizationUserData>(Kernel.storage, "localization")
    {
        /// <summary>
        /// 유저가 고른 언어 코드입니다. <see langword="null"/>이면 OS 언어를 따릅니다.
        /// </summary>
        public string? language { get; set; }
    }
}