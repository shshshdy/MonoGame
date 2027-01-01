using System.Collections.Generic;
using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// SpriteBatch 顶点（20 字节）：像素坐标 + 纹理坐标 + RGBA8 颜色。
/// 与 Vulkan 管线顶点输入（R32G32_SFLOAT / R32G32_SFLOAT / R8G8B8A8_UNORM）一一对应。
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct SpriteVertex
{
    public float X;
    public float Y;
    public float U;
    public float V;
    public byte R;
    public byte G;
    public byte B;
    public byte A;
}

/// <summary>一遍绘制的混合状态（四个 Blend 因子的取值，后端据此选/建管线）。</summary>
internal struct SpriteBlendSetup
{
    public byte SrcColor;
    public byte DstColor;
    public byte SrcAlpha;
    public byte DstAlpha;

    /// <summary>直通 alpha 的普通混合：RGB 用 SrcAlpha/InvSrcAlpha，A 用 One/InvSrcAlpha。</summary>
    public static SpriteBlendSetup Normal => new()
    {
        SrcColor = (byte)Blend.SourceAlpha,
        DstColor = (byte)Blend.InverseSourceAlpha,
        SrcAlpha = (byte)Blend.One,
        DstAlpha = (byte)Blend.InverseSourceAlpha,
    };

    public static SpriteBlendSetup From(BlendState? state)
    {
        if (state is null) return Normal;
        return new SpriteBlendSetup
        {
            SrcColor = (byte)state.ColorSourceBlend,
            DstColor = (byte)state.ColorDestinationBlend,
            SrcAlpha = (byte)state.AlphaSourceBlend,
            DstAlpha = (byte)state.AlphaDestinationBlend,
        };
    }
}

/// <summary>一次贴图批次对应的索引区间 + 本次绘制的目标/混合/采样。</summary>
internal sealed class SpriteDrawCall
{
    public ITextureResource Texture = null!;
    public int FirstIndex;
    public int IndexCount;
    /// <summary>null = 主帧缓冲（交换链）；否则绘制到该离屏目标。</summary>
    public ITextureResource? Target;
    public SpriteBlendSetup Blend;
    public bool PointSampler;
}

internal enum FrameCommandKind : byte
{
    ClearTarget = 0,
    Draw = 1,
    /// <summary>通用 Effect 绘制：CallIndex 索引 <c>effectCalls</c> 列表。</summary>
    EffectDraw = 2,
}

/// <summary>
/// 一帧内的有序命令：清目标 / 绘制。后端据此在多个 RenderPass（主帧缓冲与离屏目标）间切换，
/// 离屏目标画完后才能被后续命令当纹理采样。
/// </summary>
internal struct FrameCommand
{
    public FrameCommandKind Kind;
    public ITextureResource? Target;
    public Color ClearColor;
    public int CallIndex;
}

/// <summary>GPU 纹理句柄抽象（Vulkan 下为 VkImage + VkImageView + 线性/点采样两套 Sampler + DescriptorSet）。</summary>
internal interface ITextureResource : IDisposable
{
    int Width { get; }
    int Height { get; }
}

/// <summary>离屏渲染目标资源：可作为颜色附件渲染，也可作为纹理采样。</summary>
internal interface IRenderTargetResource : ITextureResource
{
    Color ClearColor { get; set; }
}

/// <summary>保留 CPU 侧 RGBA8 像素的纹理（Headless 软件光栅化 / OHOS NativeWindow 回退后端使用）。</summary>
internal interface ICpuTextureResource : ITextureResource
{
    byte[] Pixels { get; }
}

/// <summary>图形后端抽象：Vulkan（鸿蒙 / Linux）或无窗口空后端（控制台自检）。</summary>
internal interface IGraphicsBackend : IDisposable
{
    bool IsHardware { get; }
    string Description { get; }
    int Width { get; }
    int Height { get; }
    bool SupportsRenderTarget { get; }
    bool SupportsShaders { get; }
    /// <summary>是否支持通用 Effect 管线（读取 Vulkan profile mgfxo：SPIR-V + 反射绑定、常量缓冲、采样器状态、混合/光栅状态）。</summary>
    bool SupportsEffectPipeline { get; }
    void Resize(int width, int height);
    ITextureResource CreateTexture(int width, int height, ReadOnlySpan<byte> rgba);
    ITextureResource CreateRenderTarget(int width, int height);
    /// <summary>创建 Effect 着色器后端资源（Vulkan 下为 VkShaderModule + DescriptorSetLayout + PipelineLayout 缓存）。</summary>
    object? CreateEffectShader(ShaderStage stage, EffectShaderBlob blob);
    void DestroyEffectShader(object shader);
    void RenderFrame(
        Color clearColor,
        ReadOnlySpan<SpriteVertex> vertices,
        ReadOnlySpan<ushort> indices,
        IReadOnlyList<SpriteDrawCall> calls,
        IReadOnlyList<FrameCommand> commands,
        IReadOnlyList<EffectDrawCall> effectCalls);
}

/// <summary>
/// 空后端：Linux 控制台（没有 OHNativeWindow / Vulkan 设备）下仍可驱动完整 Game 循环与 API 校验，
/// 但不产生真实画面，所有计数仅用于诊断输出。
/// </summary>
internal sealed class NullGraphicsBackend : IGraphicsBackend
{
    /// <summary>为 true 时在 CPU 端把每帧软件光栅化到 <see cref="_frame"/>（自检、无 Vulkan 模拟器回退时使用）。</summary>
    internal static bool SoftwareRasterize;

    private int _width;
    private int _height;
    private byte[]? _frame;

    public bool IsHardware => false;
    public string Description => "Headless (no Vulkan device / no native window)";
    public int Width => _width;
    public int Height => _height;
    public bool SupportsRenderTarget => true;
    public bool SupportsShaders => true;
    public bool SupportsEffectPipeline => false;
    public int FrameCount { get; private set; }
    public int DrawCallCount { get; private set; }
    public int IndexCount { get; private set; }
    public Color LastClearColor { get; private set; }

    public NullGraphicsBackend(int width, int height)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
    }

    public void Resize(int width, int height)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _frame = null;
    }

    public ITextureResource CreateTexture(int width, int height, ReadOnlySpan<byte> rgba) => new NullTexture(width, height, rgba);

    public ITextureResource CreateRenderTarget(int width, int height) => new NullRenderTarget(width, height);

    public object? CreateEffectShader(ShaderStage stage, EffectShaderBlob blob) => null;

    public void DestroyEffectShader(object shader)
    {
    }

    public void RenderFrame(
        Color clearColor,
        ReadOnlySpan<SpriteVertex> vertices,
        ReadOnlySpan<ushort> indices,
        IReadOnlyList<SpriteDrawCall> calls,
        IReadOnlyList<FrameCommand> commands,
        IReadOnlyList<EffectDrawCall> effectCalls)
    {
        FrameCount++;
        LastClearColor = clearColor;
        DrawCallCount += calls.Count;
        IndexCount += indices.Length;
        if (SoftwareRasterize)
        {
            _frame ??= new byte[_width * _height * 4];
            SoftwareRasterizer.RenderFrame(clearColor, vertices, indices, calls, commands, _width, _height, _frame);
        }
    }

    /// <summary>取回最近一次软件光栅化的 RGBA 帧缓冲（仅 <see cref="SoftwareRasterize"/> 打开且已渲染过时为 true）。</summary>
    public bool TryCaptureFrame(out byte[] rgba, out int width, out int height)
    {
        if (_frame is null)
        {
            rgba = Array.Empty<byte>();
            width = 0;
            height = 0;
            return false;
        }
        rgba = _frame;
        width = _width;
        height = _height;
        return true;
    }

    public void Dispose()
    {
        _frame = null;
    }

    internal sealed class NullTexture : ICpuTextureResource
    {
        public int Width { get; }
        public int Height { get; }
        public byte[] Pixels { get; }

        public NullTexture(int width, int height, ReadOnlySpan<byte> rgba)
        {
            Width = width;
            Height = height;
            Pixels = new byte[width * height * 4];
            if (rgba.Length >= Pixels.Length)
                rgba.Slice(0, Pixels.Length).CopyTo(Pixels);
        }

        public void Dispose()
        {
        }
    }

    internal sealed class NullRenderTarget : IRenderTargetResource, ICpuTextureResource
    {
        public int Width { get; }
        public int Height { get; }
        public byte[] Pixels { get; }
        public Color ClearColor { get; set; } = Color.Transparent;

        public NullRenderTarget(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new byte[width * height * 4];
        }

        public void Dispose()
        {
        }
    }
}