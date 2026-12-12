#nullable enable
using UnityEngine.UIElements;

namespace RuniOS.UIElements.Grids
{
    public partial class GridView
    {
        /// <summary>
        /// The USS class name of <see cref="fitButton"/>.<br/>
        /// <see cref="fitButton"/>의 USS 클래스 이름입니다.
        /// </summary>
        public const string fitButtonUssClassName = ussClassName + "__fit-button";

        /// <summary>
        /// The USS class name added to <see cref="fitButton"/> while <see cref="fitsToContent"/> is <see langword="true"/>.<br/>
        /// <see cref="fitsToContent"/>가 <see langword="true"/>인 동안 <see cref="fitButton"/>에 추가되는 USS 클래스 이름입니다.
        /// </summary>
        public const string fitButtonCheckedUssClassName = fitButtonUssClassName + "--checked";

        /// <summary>
        /// The USS class name of the icon inside <see cref="fitButton"/>.<br/>
        /// <see cref="fitButton"/> 안의 아이콘의 USS 클래스 이름입니다.
        /// </summary>
        public const string fitButtonIconUssClassName = fitButtonUssClassName + "-icon";

        /// <summary>
        /// Gets the button at the bottom-right corner, at the end of the range sliders, that toggles <see cref="fitsToContent"/>.<br/>
        /// 오른쪽 아래 구석, 범위 슬라이더 끝에 있으며 <see cref="fitsToContent"/>를 켜고 끄는 버튼을 가져옵니다.
        /// </summary>
        public Button fitButton { get; }

        Button CreateFitButton()
        {
            Button button = new(() => fitsToContent = !fitsToContent) { name = "fit-button" };
            button.AddToClassList(fitButtonUssClassName);

            // There is no fit icon that runtime UI can load, so the icon is an element that the theme draws.
            VisualElement icon = new() { name = "icon", pickingMode = PickingMode.Ignore };
            icon.AddToClassList(fitButtonIconUssClassName);
            button.Add(icon);

            return button;
        }

        /// <summary>
        /// Gets or sets whether the view is kept fitted to the content: horizontally the range that <see cref="horizontalRangeSlider"/> spans, and vertically all the tracks.<br/>
        /// While it is <see langword="true"/>, the view is fitted again whenever the content or the grid changes size. Changing the view in any other way, such as zooming, panning, or dragging a range slider, sets it to <see langword="false"/>.<br/>
        /// The zoom stays within the limits of <see cref="axis"/> and <see cref="verticalScale"/>, so content that cannot fit is shown from its start.
        /// <br/><br/>
        /// 뷰를 내용에 맞춘 채로 유지할지 여부를 가져오거나 설정합니다. 가로는 <see cref="horizontalRangeSlider"/>가 나타내는 범위, 세로는 모든 트랙입니다.<br/>
        /// <see langword="true"/>인 동안에는 내용이나 그리드의 크기가 바뀔 때마다 뷰를 다시 맞춥니다. 확대·축소, 이동, 범위 슬라이더 끌기처럼 다른 방법으로 뷰를 바꾸면 <see langword="false"/>가 됩니다.<br/>
        /// 배율은 <see cref="axis"/>와 <see cref="verticalScale"/>의 한계 안에 머무므로, 다 맞출 수 없는 내용은 처음부터 보입니다.
        /// </summary>
        [UxmlAttribute]
        public bool fitsToContent
        {
            get;
            set
            {
                field = value;
                fitButton.EnableInClassList(fitButtonCheckedUssClassName, value);

                if (value)
                {
                    FitHorizontally();
                    FitVertically();
                }
            }
        }

        // The view that the last horizontal fit set. A view other than this was set by something else, while a change of only the width or the scroll range keeps it.
        double fittedOffset;
        double fittedPixelsPerUnit;

        // Set while the grid changes the view to fit it, so that the change does not turn fitting off.
        bool isFitting;

        // The content range comes from scrollRange or the last refresh of the layers, and the width from the last layout. Nothing changes while either has no length yet.
        void FitHorizontally()
        {
            isFitting = true;
            if (axis.width > 0 && (axis.scrollRange ?? GetItemRange()) is { } range)
                axis.SetView(range.start, axis.width / range.length);

            isFitting = false;

            fittedOffset = axis.offset;
            fittedPixelsPerUnit = axis.pixelsPerUnit;
        }

        // The content length is the one of the last layout, so this is called again when the tracks are laid out with a new length.
        void FitVertically()
        {
            isFitting = true;

            float viewportHeight = trackViewport.layout.height;
            if (viewportHeight > 0 && contentLength > 0)
                SetVerticalView(0, viewportHeight / contentLength);
            else
                verticalOffset = 0;

            isFitting = false;
        }

        // A change of the width or the scroll range also raises axis.changed, but keeps the view, so only a different view turns fitting off.
        void OnAxisChangedForFit()
        {
            if (fitsToContent && !isFitting && !(axis.offset.Approximately(fittedOffset) && axis.pixelsPerUnit.Approximately(fittedPixelsPerUnit)))
                fitsToContent = false;
        }

        // The vertical view changes only when something sets it; a new length of the tracks keeps the offset at 0 while fitted.
        void OnVerticalViewChangedForFit()
        {
            if (fitsToContent && !isFitting)
                fitsToContent = false;
        }
    }
}
