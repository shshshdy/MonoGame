namespace Microsoft.Xna.Framework.Graphics;

internal partial class GraphicsCapabilities
{
    /// <summary>
    /// 鸿蒙（Vulkan 1.0 + Vulkan OHOS surface）能力声明。
    /// 目前后端仅实现 2D SpriteBatch 路径（RGBA8 纹理、混合、点/线性采样、离屏目标、内置效果），
    /// 3D、实例化、纹理数组等能力先按 HiDef 口径声明，后续随后端补齐再收紧。
    /// </summary>
    private void PlatformInitialize(GraphicsDevice device)
    {
        SupportsNonPowerOfTwo = device.GraphicsProfile == GraphicsProfile.HiDef;
        SupportsTextureFilterAnisotropic = true;

        SupportsDepth24 = true;
        SupportsPackedDepthStencil = true;
        SupportsDepthNonLinear = false;
        SupportsTextureMaxLevel = true;

        // 后端当前只消费 RGBA8 纹理：声明不支持 DXT/S3TC，让 ContentReader 在加载时用
        // DxtUtil 解压为 Color（否则压缩纹理会按原始块数据写入 RGBA 缓冲，画成乱码/不可见）。
        SupportsDxt1 = false;
        SupportsS3tc = false;

        SupportsSRgb = true;

        SupportsTextureArrays = device.GraphicsProfile == GraphicsProfile.HiDef;
        SupportsDepthClamp = device.GraphicsProfile == GraphicsProfile.HiDef;
        SupportsVertexTextures = device.GraphicsProfile == GraphicsProfile.HiDef;
        SupportsFloatTextures = true;
        SupportsHalfFloatTextures = true;
        SupportsNormalized = true;

        SupportsInstancing = true;
        SupportsBaseIndexInstancing = true;
        SupportsSeparateBlendStates = true;

        MaxTextureAnisotropy = (device.GraphicsProfile == GraphicsProfile.Reach) ? 2 : 16;
    }
}
