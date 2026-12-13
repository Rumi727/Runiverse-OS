#nullable enable
namespace RuniOS.Inputs
{
    /// <summary>
    /// 데스크톱 좌표(왼쪽 위 기준 픽셀)를 화면 좌표(왼쪽 아래 기준 픽셀)로 바꿉니다.
    /// </summary>
    /// <param name="origin">화면 왼쪽 위의 데스크톱 좌표입니다.</param>
    /// <param name="scale">데스크톱 1픽셀에 해당하는 화면 픽셀 수입니다.</param>
    /// <param name="height">화면의 높이입니다.</param>
    sealed record PointerView(Vector2 origin, float scale, float height)
    {
#if UNITY_EDITOR
        /// <summary>
        /// 포커스된 에디터 창의 화면이며, 포커스된 창이 없으면 null입니다. 메인 스레드가 갱신하고 입력 스레드가 읽습니다.
        /// </summary>
        public static PointerView? editor
        {
            get => _editor;
            set => _editor = value;
        }
        static volatile PointerView? _editor;
#endif

        public Vector2 ToView(Vector2 desktopPosition)
        {
            Vector2 position = (desktopPosition - origin) * scale;

            // The bottom row of desktop pixels is 0, just like the leftmost column.
            return new Vector2(position.x, height - scale - position.y);
        }
    }
}
