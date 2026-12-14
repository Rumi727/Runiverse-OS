#nullable enable
using RuniOS.Resource;

namespace RuniOS.Localizations
{
    sealed class RuntimeLanguageSource : LanguageSource
    {
        public override string languageCode => LocalizationUtility.currentLanguage;

        public override event Action? onChanged
        {
            add
            {
                LocalizationUtility.languageSetting.onChanged += value;
                ResourceManager.reloadCompletionEvent += value;
            }
            remove
            {
                LocalizationUtility.languageSetting.onChanged -= value;
                ResourceManager.reloadCompletionEvent -= value;
            }
        }
    }
}