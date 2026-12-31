using System;

namespace Microsoft.Xna.Framework.Graphics;

public partial class TextureCube
{
    private void PlatformConstruct(GraphicsDevice graphicsDevice, int size, bool mipMap, SurfaceFormat format, bool renderTarget)
    {
        throw new NotSupportedException("OpenHarmony 后端暂不支持 Cube 纹理。");
    }

    private void PlatformGetData<T>(CubeMapFace cubeMapFace, int level, Rectangle rect, T[] data, int startIndex, int elementCount) where T : struct
    {
        throw new NotSupportedException("OpenHarmony 后端暂不支持 Cube 纹理。");
    }

    private void PlatformSetData<T>(CubeMapFace cubeMapFace, int level, Rectangle rect, T[] data, int startIndex, int elementCount) where T : struct
    {
        throw new NotSupportedException("OpenHarmony 后端暂不支持 Cube 纹理。");
    }
}
