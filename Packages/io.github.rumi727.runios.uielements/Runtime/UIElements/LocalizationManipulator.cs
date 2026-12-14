#nullable enable
using RuniOS.Localizations;
using UnityEngine.UIElements;

namespace RuniOS.UIElements
{
    /// <summary>
    /// Notifies when the texts of the target need to be looked up again, following the language of the panel that the target is attached to.<br/>
    /// 대상이 붙어 있는 패널의 언어를 따라, 대상의 텍스트를 다시 조회해야 할 때 알립니다.
    /// </summary>
    /// <remarks>
    /// Look up the texts with <see cref="LanguageExtension"/> so that they use the same language.<br/>
    /// 같은 언어를 사용하도록 텍스트는 <see cref="LanguageExtension"/>으로 조회하십시오.
    /// </remarks>
    public class LocalizationManipulator : Manipulator
    {
        public LocalizationManipulator() { }
        public LocalizationManipulator(Action onLanguageChanged) => this.onLanguageChanged = onLanguageChanged;

        /// <summary>
        /// Occurs when the target is attached to a panel, when the language of the panel changes, and when the language assets are reloaded.<br/>
        /// 대상이 패널에 붙었을 때, 그 패널의 언어가 바뀌었을 때, 언어 에셋이 다시 로드되었을 때 발생합니다.
        /// </summary>
        public event Action? onLanguageChanged;

        // 붙어 있는 동안 구독한 소스이며, 떨어질 때 같은 소스에서 해제해야 합니다.
        LanguageSource? languageSource;

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<AttachToPanelEvent>(OnAttach);
            target.RegisterCallback<DetachFromPanelEvent>(OnDetach);

            if (target.panel != null)
                Subscribe();
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<AttachToPanelEvent>(OnAttach);
            target.UnregisterCallback<DetachFromPanelEvent>(OnDetach);

            Unsubscribe();
        }

        protected virtual void OnAttach(AttachToPanelEvent evt) => Subscribe();

        protected virtual void OnDetach(DetachFromPanelEvent evt) => Unsubscribe();

        protected virtual void OnLanguageChanged() => onLanguageChanged?.Invoke();

        void Subscribe()
        {
            Unsubscribe();

            languageSource = target.GetLanguageSource();
            languageSource.onChanged += OnLanguageChanged;

            OnLanguageChanged();
        }

        void Unsubscribe()
        {
            if (languageSource == null)
                return;

            languageSource.onChanged -= OnLanguageChanged;
            languageSource = null;
        }
    }
}