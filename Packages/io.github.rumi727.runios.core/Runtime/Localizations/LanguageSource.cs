#nullable enable
using RuniOS.Texts;

namespace RuniOS.Localizations
{
    /// <summary>
    /// Provides the language that translations are shown in and reports when they need to be looked up again.<br/>
    /// 번역을 표시할 언어를 제공하고, 번역을 다시 조회해야 할 때 알립니다.
    /// </summary>
    /// <remarks>
    /// This type can only be used on the main thread.<br/>
    /// 이 타입은 메인 스레드에서만 사용할 수 있습니다.
    /// </remarks>
    public abstract class LanguageSource : ITextChangeSource
    {
        /// <summary>
        /// Gets the source that follows <see cref="LocalizationUtility.currentLanguage"/>.<br/>
        /// <see cref="LocalizationUtility.currentLanguage"/>를 따르는 소스를 가져옵니다.
        /// </summary>
        public static LanguageSource runtime { get; } = new RuntimeLanguageSource();

#if UNITY_EDITOR
        /// <summary>
        /// Gets the source that follows the language of the editor windows. It only exists in the editor.<br/>
        /// 에디터 창의 언어를 따르는 소스를 가져옵니다. 에디터에만 존재합니다.
        /// </summary>
        public static LanguageSource editor { get; internal set; } = runtime;
#endif

        /// <summary>
        /// Gets the current language code of this source.<br/>
        /// 이 소스의 현재 언어 코드를 가져옵니다.
        /// </summary>
        public abstract string languageCode { get; }

        /// <summary>
        /// Occurs when <see cref="languageCode"/> has changed or the language assets have been reloaded.<br/>
        /// <see cref="languageCode"/>가 바뀌었거나 언어 에셋이 다시 로드되었을 때 발생합니다.
        /// </summary>
        public abstract event Action? onChanged;
    }
}