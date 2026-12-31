namespace Microsoft.Xna.Framework.Graphics;

public abstract partial class Texture
{
    internal bool Owned = true;

    /// <summary>子类释放各自的 GPU/CPU 资源（DeviceReset / Dispose 时调用）。</summary>
    protected virtual void PlatformRelease()
    {
    }

    private void PlatformGraphicsDeviceResetting()
    {
        PlatformRelease();
    }

    protected override void Dispose(bool disposing)
    {
        PlatformGraphicsDeviceResetting();
        base.Dispose(disposing);
    }
}
