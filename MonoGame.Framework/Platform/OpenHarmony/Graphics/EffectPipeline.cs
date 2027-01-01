using System;
using System.Collections.Generic;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// Vulkan profile MGFX（mgfxc /Profile:Vulkan 产出的 .mgfxo）里单个着色器的二进制块：
/// <code>
/// int  uniformCount
/// uint uniformSlots, textureSlots, samplerSlots（位掩码）
/// uint textureTypes[16]
/// int  bindingCount
/// { uint binding, descriptorType, descriptorCount, stageFlags; ulong pImmutableSamplers; }[bindingCount]
/// byte spirv[...]
/// </code>
/// 与 <c>Tools/MonoGame.Effect.Compiler/Effect/ShaderProfile.Vulkan.cs</c> 的写入格式一一对应。
/// </summary>
internal sealed class EffectShaderBlob
{
    public byte[] Spirv = Array.Empty<byte>();
    public EffectShaderBinding[] Bindings = Array.Empty<EffectShaderBinding>();
    public uint UniformSlots;
    public uint TextureSlots;
    public uint SamplerSlots;
    public int UniformCount;
    public uint[] TextureTypes = new uint[16];
}

internal struct EffectShaderBinding
{
    public uint Binding;
    public uint DescriptorType;
    public uint DescriptorCount;
    public uint StageFlags;
}

/// <summary>顶点输入属性（位置 = 着色器输入 location，按 <see cref="Shader.Attributes"/> 顺序编号）。</summary>
internal struct EffectVertexAttribute
{
    public int Location;
    public int Binding;
    /// <summary>VkFormat 枚举值。</summary>
    public int Format;
    public int Offset;
}

/// <summary>一次绘制所需的顶点输入布局（由当前顶点声明 + 顶点着色器 Attributes 匹配生成）。</summary>
internal sealed class EffectVertexLayout
{
    public EffectVertexAttribute[] Attributes = Array.Empty<EffectVertexAttribute>();
    /// <summary>每个顶点流（binding）的步长（字节）。</summary>
    public int[] Strides = Array.Empty<int>();
    /// <summary>每个顶点流是否按实例步进（1 = instance）。</summary>
    public byte[] InputRates = Array.Empty<byte>();
    public ulong Hash;
}

/// <summary>Effect 绘制使用的采样器状态快照（映射自 MonoGame <see cref="SamplerState"/>）。</summary>
internal struct EffectSamplerDesc : IEquatable<EffectSamplerDesc>
{
    public byte Filter;      // TextureFilter 枚举值
    public byte AddressU;    // TextureAddressMode 枚举值
    public byte AddressV;
    public byte AddressW;
    public byte BorderR;
    public byte BorderG;
    public byte BorderB;
    public byte BorderA;
    public byte MaxAnisotropy;
    public float MipLodBias;
    public int MaxMipLevel;

    public bool Equals(EffectSamplerDesc o)
    {
        return Filter == o.Filter
            && AddressU == o.AddressU && AddressV == o.AddressV && AddressW == o.AddressW
            && BorderR == o.BorderR && BorderG == o.BorderG && BorderB == o.BorderB && BorderA == o.BorderA
            && MaxAnisotropy == o.MaxAnisotropy && MaxMipLevel == o.MaxMipLevel
            && BitConverter.SingleToInt32Bits(MipLodBias) == BitConverter.SingleToInt32Bits(o.MipLodBias);
    }

    public override bool Equals(object? obj) => obj is EffectSamplerDesc other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Filter);
        hash.Add(AddressU);
        hash.Add(AddressV);
        hash.Add(AddressW);
        hash.Add(BorderR);
        hash.Add(BorderG);
        hash.Add(BorderB);
        hash.Add(BorderA);
        hash.Add(MaxAnisotropy);
        hash.Add(MaxMipLevel);
        hash.Add(BitConverter.SingleToInt32Bits(MipLodBias));
        return hash.ToHashCode();
    }
}

/// <summary>Effect 着色器采样槽在本次绘制时实际绑定的纹理（null = 未绑定，后端用 1x1 白色占位）。</summary>
internal struct EffectTextureBinding
{
    /// <summary>0 = 顶点着色器，1 = 像素着色器。</summary>
    public int Stage;
    public int Slot;
    public ITextureResource? Texture;
}

/// <summary>Effect 着色器采样槽在本次绘制时使用的采样器状态。</summary>
internal struct EffectSamplerBinding
{
    public int Stage;
    public int Slot;
    public EffectSamplerDesc Sampler;
}

/// <summary>BlendState 快照（字段按 MonoGame 枚举原值保存，由后端映射到 Vk 枚举）。</summary>
internal struct EffectBlendDesc
{
    public byte SrcColor;   // Blend
    public byte DstColor;
    public byte SrcAlpha;
    public byte DstAlpha;
    public byte ColorOp;    // BlendFunction
    public byte AlphaOp;
    public byte ColorWriteMask; // ColorWriteChannels 位组合
    public float FactorR;
    public float FactorG;
    public float FactorB;
    public float FactorA;
}

/// <summary>RasterizerState 快照。</summary>
internal struct EffectRasterizerDesc
{
    public byte CullMode;   // CullMode
    public byte FillMode;   // FillMode
    public bool DepthBiasEnable;
    public float DepthBias;
    public float SlopeScaleDepthBias;
}

/// <summary>DepthStencilState 快照（当前 OHOS 主/离屏 Pass 均无深度附件，字段先随绘制保存）。</summary>
internal struct EffectDepthStencilDesc
{
    public bool DepthEnable;
    public bool DepthWrite;
    public byte DepthFunc;  // CompareFunction
}

/// <summary>
/// 一次通用 Effect 绘制（BasicEffect / 自定义 MGFX Effect / SpriteBatch + 自定义 Effect）的完整快照。
/// 由 <see cref="GraphicsDevice"/> 在绘制调用时录制，<see cref="IGraphicsBackend.RenderFrame"/> 时统一提交。
/// </summary>
internal sealed class EffectDrawCall
{
    /// <summary>后端着色器句柄（VulkanContext 下为 VkEffectShader）。</summary>
    public object? VertexShader;
    public object? PixelShader;
    /// <summary>null = 主帧缓冲（交换链 / 逻辑主目标）；否则绘制到该离屏目标。</summary>
    public ITextureResource? Target;
    /// <summary>PrimitiveType 枚举值。</summary>
    public byte Topology;

    // 顶点流 0 的原始字节 + 匹配后的输入布局（多流只支持流 0）
    public byte[] VertexBytes = Array.Empty<byte>();
    public EffectVertexLayout VertexLayout = null!;
    /// <summary>顶点缓冲绑定偏移（字节，= SetVertexBuffer 的 VertexOffset * 步长；用户顶点数组绘制为 0）。</summary>
    public int VertexBufferOffset;
    // 非索引绘制：[VertexStart, VertexStart + VertexCount)
    public int VertexStart;
    public int VertexCount;
    // 索引绘制：索引原始字节（Index32 决定 16/32 位），从 StartIndex 起 IndexCount 个索引，BaseVertex 为顶点基址
    public byte[]? IndexBytes;
    public bool Index32;
    public int StartIndex;
    public int IndexCount;
    public int BaseVertex;

    // 顶点/像素常量缓冲槽 0 的数据副本（shader.UniformSlots bit0 置位时）
    public byte[]? UniformVertex;
    public byte[]? UniformPixel;

    public EffectTextureBinding[] Textures = Array.Empty<EffectTextureBinding>();
    public EffectSamplerBinding[] Samplers = Array.Empty<EffectSamplerBinding>();
    public EffectBlendDesc Blend;
    public EffectRasterizerDesc Rasterizer;
    public EffectDepthStencilDesc DepthStencil;

    /// <summary>按 (stage, slot) 查找纹理绑定；未绑定返回 null。</summary>
    public ITextureResource? FindTexture(int stage, int slot)
    {
        var textures = Textures;
        for (int i = 0; i < textures.Length; i++)
            if (textures[i].Stage == stage && textures[i].Slot == slot)
                return textures[i].Texture;
        return null;
    }

    /// <summary>按 (stage, slot) 查找采样器描述；未找到返回 false（使用默认线性夹取）。</summary>
    public bool TryFindSampler(int stage, int slot, out EffectSamplerDesc desc)
    {
        var samplers = Samplers;
        for (int i = 0; i < samplers.Length; i++)
        {
            if (samplers[i].Stage == stage && samplers[i].Slot == slot)
            {
                desc = samplers[i].Sampler;
                return true;
            }
        }
        desc = default;
        return false;
    }
}

/// <summary>Effect 管线相关的格式/枚举换算（平台共用）。</summary>
internal static class EffectPipelineUtil
{
    /// <summary>XNA <see cref="PrimitiveType"/> → 顶点数/索引数的换算（仅三角形/线段/点）。</summary>
    public static int PrimitiveIndexCount(PrimitiveType type, int primitiveCount)
    {
        switch (type)
        {
            case PrimitiveType.PointList: return primitiveCount;
            case PrimitiveType.LineList: return primitiveCount * 2;
            case PrimitiveType.LineStrip: return primitiveCount + 1;
            case PrimitiveType.TriangleList: return primitiveCount * 3;
            case PrimitiveType.TriangleStrip: return primitiveCount + 2;
            default: return primitiveCount * 3;
        }
    }

    public static int ToVkTopology(PrimitiveType type)
    {
        return type switch
        {
            PrimitiveType.PointList => 0,    // VK_PRIMITIVE_TOPOLOGY_POINT_LIST
            PrimitiveType.LineList => 1,     // VK_PRIMITIVE_TOPOLOGY_LINE_LIST
            PrimitiveType.LineStrip => 2,    // VK_PRIMITIVE_TOPOLOGY_LINE_STRIP
            PrimitiveType.TriangleList => 3, // VK_PRIMITIVE_TOPOLOGY_TRIANGLE_LIST
            PrimitiveType.TriangleStrip => 4,// VK_PRIMITIVE_TOPOLOGY_TRIANGLE_STRIP
            _ => 3,
        };
    }

    /// <summary>MonoGame <see cref="VertexElementFormat"/> → VkFormat 枚举值。</summary>
    public static int ToVkFormat(VertexElementFormat format)
    {
        return format switch
        {
            VertexElementFormat.Single => 100,              // R32_SFLOAT
            VertexElementFormat.Vector2 => 103,             // R32G32_SFLOAT
            VertexElementFormat.Vector3 => 106,             // R32G32B32_SFLOAT
            VertexElementFormat.Vector4 => 109,             // R32G32B32A32_SFLOAT
            VertexElementFormat.Color => 37,                // R8G8B8A8_UNORM
            VertexElementFormat.Byte4 => 41,                // R8G8B8A8_UINT
            VertexElementFormat.Short2 => 82,               // R16G16_SINT
            VertexElementFormat.Short4 => 96,               // R16G16B16A16_SINT
            VertexElementFormat.NormalizedShort2 => 78,     // R16G16_SNORM
            VertexElementFormat.NormalizedShort4 => 92,     // R16G16B16A16_SNORM
            VertexElementFormat.HalfVector2 => 83,          // R16G16_SFLOAT
            VertexElementFormat.HalfVector4 => 97,          // R16G16B16A16_SFLOAT
            _ => 109,
        };
    }
}
