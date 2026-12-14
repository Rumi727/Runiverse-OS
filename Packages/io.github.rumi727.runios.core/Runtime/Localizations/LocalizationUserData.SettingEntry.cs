#nullable enable
using RuniOS.Settings;

namespace RuniOS.Localizations
{
    // 소스 제너레이터가 만들 코드와 같은 모양이며, 제너레이터가 생기면 이 파일을 지웁니다.
    partial class LocalizationUserData
    {
        public static SettingEntry<string?> languageSetting { get; } = CreateSettingEntry("language", static x => x.language, static (x, value) => x.language = value, group: "runios:general");
    }
}