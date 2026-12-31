using System;

namespace Microsoft.Xna.Framework.Graphics;

public partial class Texture3D
{
    private void PlatformConstruct(GraphicsDevice graphicsDevice, int width, int height, int depth, bool mipMap, SurfaceFormat format, bool renderTarget)
    {
        throw new NotSupportedException("OpenHarmony 后端暂不支持 3D 纹理。");
    }

    private void PlatformSetData<T>(int level, int left, int top, int right, int bottom, int front, int back, T[] data, int startIndex, int elementCount) where T : struct
    {
        throw new NotSupportedException("OpenHarmony 后端暂不支持 3D 纹理。");
    }

    private void PlatformGetData<T>(int level, int left, int top, int right, int bottom, int front, int back, T[] data, int startIndex, int elementCount) where T : struct
    {
        throw new NotSupportedException("OpenHarmony 后端暂不支持 3D 纹理。");
    }
}
