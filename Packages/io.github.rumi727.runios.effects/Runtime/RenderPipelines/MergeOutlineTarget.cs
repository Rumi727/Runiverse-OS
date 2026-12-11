#nullable enable
namespace RuniOS.Effects
{
    /// <summary>
    /// A renderer to draw into the outline mask, with the texture whose alpha clips it.<br/>
    /// 외곽선 마스크에 그릴 렌더러와, 알파로 잘라낼 텍스처입니다.
    /// </summary>
    public readonly struct MergeOutlineTarget
    {
        public MergeOutlineTarget(Renderer renderer, Texture texture, int subMeshCount)
        {
            this.renderer = renderer;
            this.texture = texture;
            this.subMeshCount = subMeshCount;
        }

        public Renderer renderer { get; }
        public Texture texture { get; }
        public int subMeshCount { get; }
    }
}
