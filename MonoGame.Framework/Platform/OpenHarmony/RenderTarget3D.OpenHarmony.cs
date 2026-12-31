using System;

namespace Microsoft.Xna.Framework.Graphics;

public partial class RenderTarget3D
{
    private void PlatformConstruct(GraphicsDevice graphicsDevice, int width, int height, bool mipMap, DepthFormat preferredDepthFormat, int preferredMultiSampleCount, RenderTargetUsage usage)
    {
        throw new NotSupportedException("OpenHarmony 后端暂不支持 3D 渲染目标。");
    }
}
