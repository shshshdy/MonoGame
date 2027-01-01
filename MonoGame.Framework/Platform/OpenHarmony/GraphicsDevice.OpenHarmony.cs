using System;
using Microsoft.Xna.Framework.Graphics;
using OpenHarmony.VulkanGame.Platform;
using OpenHarmony.VulkanGame.Platform.OHOS;
using OpenHarmony.VulkanGame.Vulkan;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// 鸿蒙（OpenHarmony）平台的 <see cref="GraphicsDevice"/> 后端实现。
///
/// 数据通路沿用原 OpenHarmony.MonoGame 的 Vulkan 后端：
/// OH_NativeXComponent 的 <c>OHNativeWindow*</c> → <see cref="VulkanContext"/>（VK_OHOS_surface）
/// → 无 Vulkan 驱动时回退 <see cref="OHOSSoftwareBackend"/>（CPU 光栅化 + NativeWindow 呈屏）
/// → 无原生窗口（控制台/自检）时回退 <see cref="NullGraphicsBackend"/>。
///
/// 当前状态：
/// - 已接通：SpriteBatch 2D 绘制桥（PlatformDrawUserIndexedPrimitives → SpriteVertex/SpriteDrawCall →
///   Present 时 backend.RenderFrame）、后端创建/销毁、Clear/Present、RenderTarget 绑定、纹理上传。
/// - 已接通：原版 MonoGame Effect 管线（BasicEffect / SpriteEffect / 自定义 .fx 编译的 Vulkan profile mgfxo：
///   EffectPass.Apply → Shader/ConstantBuffer/Textures/SamplerStates/BlendState → EffectDrawCall →
///   VulkanContext 通用 Effect 管线；见 Graphics/EffectPipeline.OpenHarmony.cs）。
/// - 未接通：实例化绘制（PlatformDrawInstancedPrimitives）、深度/模板附件（Effect 的 DepthStencilState 暂不生效）。
/// - 无窗口自检可通过环境变量 MONOGAME_OHOS_SOFTWARE_RASTER=1 让 Null 后端做 CPU 软件光栅化，
///   MONOGAME_OHOS_FRAME_DUMP=/path.ppm 在 Dispose 时导出最后一帧（PPM）。
/// </summary>
public partial class GraphicsDevice
{
    private static readonly SpriteDrawCall[] s_emptyCalls = Array.Empty<SpriteDrawCall>();
    private static readonly FrameCommand[] s_emptyCommands = Array.Empty<FrameCommand>();

    private IGraphicsBackend _backend = null!;
    private IRenderTargetResource _currentTarget;
    private Color _clearColor = Color.Black;

    /// <summary>内部渲染后端（Vulkan / OHOS NativeWindow 软件回退 / Null）。</summary>
    internal IGraphicsBackend Backend => _backend;

    private void PlatformSetup()
    {
        int width = Math.Max(1, PresentationParameters.BackBufferWidth);
        int height = Math.Max(1, PresentationParameters.BackBufferHeight);

        IGraphicsBackend? backend = null;
        IntPtr nativeWindow = PlatformHost.NativeWindow;
        if (nativeWindow != IntPtr.Zero)
        {
            var vk = VulkanContext.TryCreate(nativeWindow, width, height, out var error);
            if (vk != null)
            {
                backend = vk;
                Adapter.PlatformSetVulkanInfo(vk.DeviceName, vk.Description, vk.VendorId, vk.DeviceId);
            }
            else
            {
                // 设备/模拟器没有 Vulkan 驱动（如模拟器 VulkanLoader 报 Found no drivers）时，
                // 仍可通过 XComponent 的 OHNativeWindow* 申请缓冲、CPU 光栅化并 Flush 上屏，避免黑屏。
                var software = OHOSSoftwareBackend.TryCreate(nativeWindow, width, height);
                if (software != null)
                {
                    backend = software;
                    Log.Warn($"Vulkan 初始化失败，回退到 OHOS NativeWindow 软件光栅化后端: {error}");
                }
                else
                {
                    Log.Error($"Vulkan 初始化失败，且无法创建 OHOS NativeWindow 软件回退，回退到无窗口后端: {error}");
                }
            }
        }

        _backend = backend ?? new NullGraphicsBackend(width, height);
        if (_backend is NullGraphicsBackend &&
            Environment.GetEnvironmentVariable("MONOGAME_OHOS_SOFTWARE_RASTER") == "1")
        {
            NullGraphicsBackend.SoftwareRasterize = true;
        }

        // 与旧 OpenHarmony.MonoGame 一致：后端可能按表面实际尺寸/预旋转修正了逻辑宽高，
        // 这里立刻同步回 PresentationParameters，保证宿主/UI 首次布局即按真实逻辑尺寸计算。
        if (_backend.Width != PresentationParameters.BackBufferWidth ||
            _backend.Height != PresentationParameters.BackBufferHeight)
        {
            Log.Info($"GraphicsDevice 逻辑尺寸按后端修正: {PresentationParameters.BackBufferWidth}x{PresentationParameters.BackBufferHeight} → {_backend.Width}x{_backend.Height}");
            PresentationParameters.BackBufferWidth = _backend.Width;
            PresentationParameters.BackBufferHeight = _backend.Height;
        }

        // 能力字段（与 Native 后端同一口径；SpriteBatch 2D 路径为主）。
        MaxTextureSlots = 16;
        MaxVertexTextureSlots = 0;
        _maxVertexBufferSlots = 1;
        UseHalfPixelOffset = false;

        Log.Info($"GraphicsDevice 已创建: {_backend.Description} ({_backend.Width}x{_backend.Height}, hardware={_backend.IsHardware})");
    }

    private void PlatformInitialize()
    {
        PresentationParameters.MultiSampleCount =
            GetClampedMultisampleCount(PresentationParameters.BackBufferFormat, PresentationParameters.MultiSampleCount);

        _viewport = new Viewport(0, 0, PresentationParameters.BackBufferWidth, PresentationParameters.BackBufferHeight);
        _scissorRectangle = _viewport.Bounds;
        _currentTarget = null;
    }

    internal int PlatformGetMaxMultiSampleCount(SurfaceFormat format)
    {
        // 当前 Vulkan 交换链 / 软件回退均未启用 MSAA。
        return 1;
    }

    private void OnPresentationChanged()
    {
        PresentationParameters.MultiSampleCount =
            GetClampedMultisampleCount(PresentationParameters.BackBufferFormat, PresentationParameters.MultiSampleCount);

        var width = Math.Max(1, PresentationParameters.BackBufferWidth);
        var height = Math.Max(1, PresentationParameters.BackBufferHeight);
        _backend.Resize(width, height);

        _viewport = new Viewport(0, 0, width, height, _viewport.MinDepth, _viewport.MaxDepth);
        _scissorRectangle = new Rectangle(0, 0, width, height);
        _currentTarget = null;
    }

    private void PlatformClear(ClearOptions options, Vector4 color, float depth, int stencil)
    {
        if ((options & ClearOptions.Target) == 0)
            return;

        var clear = new Color(color);
        if (_currentTarget != null)
        {
            _currentTarget.ClearColor = clear;
            _frameCommands.Add(new FrameCommand { Kind = FrameCommandKind.ClearTarget, Target = _currentTarget, ClearColor = clear });
        }
        else
        {
            _clearColor = clear;
        }
    }

    private void PlatformDispose()
    {
        _currentTarget = null;
        _frameVertices.Clear();
        _frameIndices.Clear();
        _frameCalls.Clear();
        _frameCommands.Clear();
        _frameEffectCalls.Clear();
        _ohosEffectLayoutCache.Clear();
        DumpFrameIfRequested();
        _backend?.Dispose();
    }

    private void DumpFrameIfRequested()
    {
        var dumpPath = Environment.GetEnvironmentVariable("MONOGAME_OHOS_FRAME_DUMP");
        if (string.IsNullOrEmpty(dumpPath))
            return;
        if (_backend is not NullGraphicsBackend nullBackend)
        {
            Log.Warn($"MONOGAME_OHOS_FRAME_DUMP 仅在无窗口后端可用，当前后端: {_backend.GetType().Name}");
            return;
        }
        if (!nullBackend.TryCaptureFrame(out var rgba, out var width, out var height) || rgba.Length < width * height * 4)
        {
            Log.Warn("MONOGAME_OHOS_FRAME_DUMP: 没有可导出的帧（需同时设置 MONOGAME_OHOS_SOFTWARE_RASTER=1）");
            return;
        }
        try
        {
            // 写二进制 PPM (P6)：无压缩、便于在宿主上直接查看/比对像素。
            var header = System.Text.Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n");
            var rgb = new byte[width * height * 3];
            for (int i = 0, j = 0; i < width * height; i++)
            {
                rgb[j++] = rgba[i * 4 + 0];
                rgb[j++] = rgba[i * 4 + 1];
                rgb[j++] = rgba[i * 4 + 2];
            }
            using var fs = System.IO.File.Create(dumpPath);
            fs.Write(header, 0, header.Length);
            fs.Write(rgb, 0, rgb.Length);
            Log.Info($"已导出软件光栅化帧: {dumpPath} ({width}x{height})");
        }
        catch (Exception ex)
        {
            Log.Warn($"导出帧失败: {ex.Message}");
        }
    }

    private void PlatformPresent()
    {
        // 本帧累积的 SpriteBatch 绘制 / 通用 Effect 绘制与清屏、离屏目标命令一次性提交。
        _backend.RenderFrame(
            _clearColor,
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_frameVertices),
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_frameIndices),
            _frameCalls,
            _frameCommands,
            _frameEffectCalls);
        _frameVertices.Clear();
        _frameIndices.Clear();
        _frameCalls.Clear();
        _frameCommands.Clear();
        _frameEffectCalls.Clear();

        // 交换链重建后后端可能按表面变换修正了逻辑尺寸（预旋转/旋转屏幕）：
        // 同步回 PresentationParameters / Viewport，并通知 UI 宿主按新尺寸重新布局（对应旧框架 Present 的同步逻辑）。
        if (_backend.Width != PresentationParameters.BackBufferWidth ||
            _backend.Height != PresentationParameters.BackBufferHeight)
        {
            Log.Info($"GraphicsDevice 逻辑尺寸按后端修正: {PresentationParameters.BackBufferWidth}x{PresentationParameters.BackBufferHeight} → {_backend.Width}x{_backend.Height}");
            PresentationParameters.BackBufferWidth = _backend.Width;
            PresentationParameters.BackBufferHeight = _backend.Height;
            Viewport = new Viewport(0, 0, _backend.Width, _backend.Height, _viewport.MinDepth, _viewport.MaxDepth);
            ScissorRectangle = Viewport.Bounds;
            EventHelpers.Raise(this, PresentationChanged, new PresentationEventArgs(PresentationParameters));
            OnDeviceReset();
        }
    }

    private void PlatformSetViewport(ref Viewport viewport)
    {
    }

    private void PlatformApplyDefaultRenderTarget()
    {
        _currentTarget = null;
    }

    private void PlatformResolveRenderTargets()
    {
    }

    private IRenderTarget PlatformApplyRenderTargets()
    {
        IRenderTarget first = null;
        _currentTarget = null;
        for (var i = 0; i < _currentRenderTargetCount; i++)
        {
            var binding = _currentRenderTargetBindings[i];
            var target = binding.RenderTarget;
            if (i == 0)
            {
                first = target as IRenderTarget;
                var rt2d = target as RenderTarget2D;
                _currentTarget = rt2d?.TargetResource;
            }
        }

        return first;
    }

    private void PlatformBeginApplyState()
    {
    }

    private void PlatformApplyBlend()
    {
        _blendStateDirty = false;
        _blendFactorDirty = false;
    }

    private void PlatformApplyState(bool applyShaders)
    {
        _scissorRectangleDirty = false;
        if (!applyShaders)
            return;

        // Effect 管线在每次绘制调用时把当前着色器/常量缓冲/纹理/采样器/混合/光栅状态拍进 EffectDrawCall
        // （见 Graphics/EffectPipeline.OpenHarmony.cs），这里只需清脏标记，Present 时统一提交给后端。
        _indexBufferDirty = false;
        _vertexBuffersDirty = false;
        _vertexShaderDirty = false;
        _pixelShaderDirty = false;
    }

    private void PlatformDrawUserPrimitives<T>(PrimitiveType primitiveType, T[] vertexData, int vertexOffset, VertexDeclaration vertexDeclaration, int vertexCount) where T : struct
    {
        RecordEffectDrawUserPrimitives(primitiveType, vertexData, vertexOffset, vertexDeclaration, vertexCount);
    }

    private void PlatformDrawPrimitives(PrimitiveType primitiveType, int vertexStart, int vertexCount)
    {
        RecordEffectDrawPrimitives(primitiveType, vertexStart, vertexCount);
    }

    private void PlatformDrawIndexedPrimitives(PrimitiveType primitiveType, int baseVertex, int startIndex, int primitiveCount)
    {
        RecordEffectDrawIndexedPrimitives(primitiveType, baseVertex, startIndex, primitiveCount);
    }

    private void PlatformDrawInstancedPrimitives(PrimitiveType primitiveType, int baseVertex, int startIndex, int primitiveCount, int baseInstance, int instanceCount)
    {
        if (_ohosEffectWarnCount < 8)
        {
            _ohosEffectWarnCount++;
            Log.Warn($"OpenHarmony 后端暂不支持实例化绘制（{primitiveType}, instances={instanceCount}），已忽略");
        }
    }

    private void PlatformGetBackBufferData<T>(Rectangle? rect, T[] data, int startIndex, int count) where T : struct
    {
        throw new NotSupportedException("OpenHarmony 后端暂不支持读取后缓冲数据。");
    }

    private static Rectangle PlatformGetTitleSafeArea(int x, int y, int width, int height)
    {
        return new Rectangle(x, y, width, height);
    }
}
