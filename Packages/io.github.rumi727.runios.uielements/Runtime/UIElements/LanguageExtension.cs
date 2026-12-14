#nullable enable
using RuniOS.Localizations;
using RuniOS.Resource;
using UnityEngine.UIElements;

namespace RuniOS.UIElements
{
    /// <summary>
    /// Looks up localized texts in the language of the panel that an element is attached to.<br/>
    /// 요소가 붙어 있는 패널의 언어로 지역화된 텍스트를 조회합니다.
    /// </summary>
    public static class LanguageExtension
    {
        /// <summary>
        /// Gets the language source of the panel that the element is attached to: the editor language for editor panels, and the runtime language otherwise.<br/>
        /// 요소가 붙어 있는 패널의 언어 소스를 가져옵니다. 에디터 패널이면 에디터 언어이고, 그 밖에는 런타임 언어입니다.
        /// </summary>
        /// <param name="element">
        /// The element to check. The runtime language is used while it is not attached to a panel.<br/>
        /// 확인할 요소입니다. 패널에 붙어 있지 않은 동안에는 런타임 언어를 사용합니다.
        /// </param>
        /// <returns>
        /// The language source that the element should follow.<br/>
        /// 요소가 따라야 하는 언어 소스를 반환합니다.
        /// </returns>
        public static LanguageSource GetLanguageSource(this VisualElement element)
        {
#if UNITY_EDITOR
            if (element.panel?.contextType == ContextType.Editor)
                return LanguageSource.editor;
#endif

            return LanguageSource.runtime;
        }

        /// <summary>
        /// Retrieves the localized text in the language of the element.<br/>
        /// 요소의 언어로 지역화된 텍스트를 검색합니다.
        /// </summary>
        /// <param name="element">
        /// The element that shows the text.<br/>
        /// 텍스트를 표시하는 요소입니다.
        /// </param>
        /// <param name="identifier">
        /// The localization identifier to look up.<br/>
        /// 조회할 로컬라이징 식별자입니다.
        /// </param>
        /// <returns>
        /// The localized text if found; otherwise, <see langword="null"/>.<br/>
        /// 찾은 경우 지역화된 텍스트를 반환하고, 그렇지 않으면 <see langword="null"/>을 반환합니다.
        /// </returns>
        public static string? GetText(this VisualElement element, Identifier identifier) => LocalizationUtility.GetText(identifier, element.GetLanguageSource().languageCode);

        /// <summary>
        /// Retrieves the localized text in the language of the element, or the identifier itself if there is no translation.<br/>
        /// 요소의 언어로 지역화된 텍스트를 검색하며, 번역이 없으면 식별자를 그대로 가져옵니다.
        /// </summary>
        /// <param name="element">
        /// The element that shows the text.<br/>
        /// 텍스트를 표시하는 요소입니다.
        /// </param>
        /// <param name="identifier">
        /// The localization identifier to look up.<br/>
        /// 조회할 로컬라이징 식별자입니다.
        /// </param>
        /// <returns>
        /// The localized text if found; otherwise, the string form of <paramref name="identifier"/>.<br/>
        /// 찾은 경우 지역화된 텍스트를 반환하고, 그렇지 않으면 <paramref name="identifier"/>의 문자열 형태를 반환합니다.
        /// </returns>
        public static string GetTextOrKey(this VisualElement element, Identifier identifier) => LocalizationUtility.GetTextOrKey(identifier, element.GetLanguageSource().languageCode);
    }
}