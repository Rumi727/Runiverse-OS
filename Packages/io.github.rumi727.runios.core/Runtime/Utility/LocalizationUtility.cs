#nullable enable
using RuniOS.Formats;
using RuniOS.Localizations;
using RuniOS.Resource;
using RuniOS.Resource.Languages;
using RuniOS.Settings;
using UnityEngine;

namespace RuniOS.Utility
{
    /// <summary>
    /// Looks up localized texts in the loaded language assets.<br/>
    /// 로드된 언어 에셋에서 지역화된 텍스트를 조회합니다.
    /// </summary>
    /// <remarks>
    /// This type can only be used on the main thread.<br/>
    /// 이 타입은 메인 스레드에서만 사용할 수 있습니다.
    /// </remarks>
    public static class LocalizationUtility
    {
        static LocalizationUtility() => ResourceManager.preReloadCompletionEvent += cachedParseResult.Clear;

        static readonly Dictionary<(Identifier identifier, string languageCode), IReadOnlyList<CompositeFormatSegment>> cachedParseResult = [];

        /// <summary>
        /// Gets the setting that stores the language code chosen by the current user. Its value is <see langword="null"/> while it follows the language of the operating system.<br/>
        /// 현재 유저가 고른 언어 코드를 저장하는 설정을 가져옵니다. 운영체제의 언어를 따르는 동안에는 값이 <see langword="null"/>입니다.
        /// </summary>
        public static SettingEntry<string?> languageSetting => LocalizationUserData.languageSetting;

        /// <summary>
        /// Gets the language code that is used when no language is specified.<br/>
        /// If <see cref="languageSetting"/> is <see langword="null"/>, it is chosen from the language of the operating system, and languages other than Korean and Japanese become <c>en_us</c>.
        /// <br/><br/>
        /// 언어를 지정하지 않았을 때 사용되는 언어 코드를 가져옵니다.<br/>
        /// <see cref="languageSetting"/>이 <see langword="null"/>이면 운영체제의 언어에 맞춰 정하며, 한국어와 일본어가 아닌 언어는 <c>en_us</c>가 됩니다.
        /// </summary>
        public static string currentLanguage => languageSetting.value ?? Application.systemLanguage switch
        {
            SystemLanguage.Korean => "ko_kr",
            SystemLanguage.Japanese => "ja_jp",
            _ => "en_us"
        };

        /// <summary>
        /// Retrieves the localized text for the given identifier and language code.<br/>
        /// 주어진 식별자와 언어 코드에 대한 지역화된 텍스트를 검색합니다.
        /// </summary>
        /// <param name="identifier">
        /// The unique identifier (key) for the localized text.<br/>
        /// 지역화된 텍스트의 고유 식별자(키).
        /// </param>
        /// <param name="languageCode">
        /// The specific language code to look up. <see langword="null"/> uses <see cref="currentLanguage"/>.<br/>
        /// 조회할 특정 언어 코드. <see langword="null"/>이면 <see cref="currentLanguage"/>를 사용합니다.
        /// </param>
        /// <returns>
        /// The localized text if found; otherwise, <see langword="null"/>.<br/>
        /// 찾은 경우 지역화된 텍스트, 그렇지 않으면 <see langword="null"/>입니다.
        /// </returns>
        public static string? GetText(Identifier identifier, string? languageCode = null)
        {
            languageCode ??= currentLanguage;

            LanguageAssetRegistry? registry = AssetRegistryManager.Get<LanguageAssetRegistry>();
            IReadOnlyDictionary<string, string>? asset = registry?.GetAsset(new Identifier(identifier.nameSpace, languageCode));

            return asset?.GetValueOrDefault(identifier.path.value);
        }

        public static string GetTextOrKey(Identifier identifier, string? languageCode = null) => GetText(identifier, languageCode) ?? identifier;

        public static IReadOnlyList<CompositeFormatSegment> GetFormatSegments(Identifier identifier, string? languageCode = null)
        {
            languageCode ??= currentLanguage;

            if (!cachedParseResult.TryGetValue((identifier, languageCode), out IReadOnlyList<CompositeFormatSegment>? segments))
            {
                segments = CompositeFormat.Parse(GetTextOrKey(identifier, languageCode));
                cachedParseResult.Add((identifier, languageCode), segments);
            }

            return segments;
        }

        public static IEnumerable<string> GetAllLanguageCode()
        {
            LanguageAssetRegistry? registry = AssetRegistryManager.Get<LanguageAssetRegistry>();
            return registry?.GetAllLanguageCodes() ?? [];
        }
    }
}