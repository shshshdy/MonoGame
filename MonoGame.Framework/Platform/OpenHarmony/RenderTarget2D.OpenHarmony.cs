namespace Microsoft.Xna.Framework.Graphics;

public partial class RenderTarget2D
{
    internal IRenderTargetResource? TargetResource;

    private void PlatformConstruct(GraphicsDevice graphicsDevice, int width, int height, bool mipMap, DepthFormat preferredDepthFormat, int preferredMultiSampleCount, RenderTargetUsage usage, bool shared)
    {
        if (graphicsDevice.Backend.SupportsRenderTarget)
            TargetResource = graphicsDevice.Backend.CreateRenderTarget(width, height) as IRenderTargetResource;
    }

    private void PlatformGraphicsDeviceResetting()
    {
        TargetResource?.Dispose();
        TargetResource = null;
    }
}
