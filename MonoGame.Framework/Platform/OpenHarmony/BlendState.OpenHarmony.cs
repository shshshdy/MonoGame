namespace Microsoft.Xna.Framework.Graphics;

public partial class BlendState
{
    /// <summary>混合状态对象本身不持有 GPU 资源：状态在 GraphicsDevice.PlatformApplyBlend 时读取当前对象。</summary>
    internal void PlatformApplyState(GraphicsDevice device)
    {
    }

    partial void PlatformDispose()
    {
    }
}
