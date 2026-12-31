using System;

namespace Microsoft.Xna.Framework.Graphics;

public partial class RenderTargetCube
{
    private void PlatformConstruct(GraphicsDevice graphicsDevice, bool mipMap, DepthFormat preferredDepthFormat, int preferredMultiSampleCount, RenderTargetUsage usage)
    {
        throw new NotSupportedException("OpenHarmony 后端暂不支持 Cube 渲染目标。");
    }
}
