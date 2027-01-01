using System.Collections.Generic;
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using OpenHarmony.NDK.Bindings.Native;

namespace OpenHarmony.VulkanGame.Platform.OHOS;

/// <summary>
/// OHOS NativeWindow 软件光栅化后端：Vulkan 不可用（模拟器无 Vulkan 驱动）时作为回退。
/// 每帧用 <see cref="SoftwareRasterizer"/> 在 CPU 上按 Vulkan 管线同一套顶点/索引/纹理/混合规则画到 RGBA 帧缓冲，
/// 再通过 OHNativeWindow API（RequestBuffer → mmap 写入 → FlushBuffer）提交给 XComponent 表面显示。
/// </summary>
internal sealed unsafe class OHOSSoftwareBackend : IGraphicsBackend
{
    private const int ProtReadWrite = 3; // PROT_READ | PROT_WRITE
    private const int MapShared = 1;     // MAP_SHARED
    private const short PollIn = 1;      // POLLIN

    private readonly IntPtr _window;
    private int _width;
    private int _height;
    private byte[] _frame;
    private int _warnCount;
    private bool _loggedFirstPresent;

    public bool IsHardware => false;
    public string Description => "OHOS Software (NativeWindow CPU rasterizer)";
    public int Width => _width;
    public int Height => _height;
    public bool SupportsRenderTarget => true;
    public bool SupportsShaders => true;
    /// <summary>CPU 光栅化只实现内置 SpriteBatch 管线；通用 Effect（SPIR-V）绘制在软件回退下忽略。</summary>
    public bool SupportsEffectPipeline => false;

    private OHOSSoftwareBackend(IntPtr window, int width, int height)
    {
        _window = window;
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _frame = new byte[_width * _height * 4];
    }

    public static OHOSSoftwareBackend? TryCreate(IntPtr window, int width, int height)
    {
        if (window == IntPtr.Zero)
            return null;
        try
        {
            int ret = ExternalWindow.OH_NativeWindow_NativeWindowHandleOpt(
                window, ExternalWindow.SET_BUFFER_GEOMETRY, Math.Max(1, width), Math.Max(1, height));
            if (ret != 0)
                Log.Warn($"OH_NativeWindow_NativeWindowHandleOpt(SET_BUFFER_GEOMETRY) 返回 {ret}，仍尝试软件回退");
            return new OHOSSoftwareBackend(window, width, height);
        }
        catch (Exception ex)
        {
            Log.Error($"创建 OHOS NativeWindow 软件后端失败: {ex}");
            return null;
        }
    }

    public void Resize(int width, int height)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _frame = new byte[_width * _height * 4];
        int ret = ExternalWindow.OH_NativeWindow_NativeWindowHandleOpt(_window, ExternalWindow.SET_BUFFER_GEOMETRY, _width, _height);
        if (ret != 0)
            WarnThrottled($"SET_BUFFER_GEOMETRY({_width}x{_height}) 返回 {ret}");
    }

    public ITextureResource CreateTexture(int width, int height, ReadOnlySpan<byte> rgba)
        => new CpuTexture(width, height, rgba);

    public ITextureResource CreateRenderTarget(int width, int height)
        => new CpuRenderTarget(Math.Max(1, width), Math.Max(1, height));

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
        SoftwareRasterizer.RenderFrame(clearColor, vertices, indices, calls, commands, _width, _height, _frame);
        PresentToNativeWindow();
    }

    private void PresentToNativeWindow()
    {
        IntPtr buffer = IntPtr.Zero;
        int releaseFenceFd = -1;
        int ret = ExternalWindow.OH_NativeWindow_NativeWindowRequestBuffer(_window, &buffer, &releaseFenceFd);
        if (ret != 0 || buffer == IntPtr.Zero)
        {
            WarnThrottled($"RequestBuffer 失败 ret={ret} buffer=0x{(ulong)buffer:X}");
            if (releaseFenceFd >= 0)
                ExternalWindow.close(releaseFenceFd);
            return;
        }

        // 等待消费者归还缓冲区的 release fence（有 fence 才需要等），等完由本端关闭 fd。
        WaitAndCloseFence(ref releaseFenceFd);

        BufferHandle* handle = ExternalWindow.OH_NativeWindow_GetBufferHandleFromNative(buffer);
        if (handle == null || handle->fd < 0)
        {
            WarnThrottled($"GetBufferHandleFromNative 失败 handle=0x{(ulong)handle:X}");
            AbortBuffer(buffer);
            return;
        }

        int stride = handle->stride > 0 ? handle->stride : handle->width * 4;
        int bufWidth = handle->width > 0 ? handle->width : _width;
        int bufHeight = handle->height > 0 ? handle->height : _height;
        int format = handle->format;
        int size = handle->size;
        long mapSize = size > 0 ? size : (long)stride * bufHeight;
        if (mapSize <= 0)
        {
            WarnThrottled($"缓冲尺寸无效 size={size} stride={stride} {bufWidth}x{bufHeight}");
            AbortBuffer(buffer);
            return;
        }

        IntPtr hint = (IntPtr)handle->virAddr;
        IntPtr addr = ExternalWindow.mmap(hint, (nuint)mapSize, ProtReadWrite, MapShared, handle->fd, 0);
        if (addr == IntPtr.Zero || addr == new IntPtr(-1))
        {
            WarnThrottled($"mmap 失败 fd={handle->fd} hint=0x{(ulong)hint:X} size={mapSize}");
            AbortBuffer(buffer);
            return;
        }

        try
        {
            bool bgra = format is ExternalWindow.PIXEL_FMT_BGRA_8888 or ExternalWindow.PIXEL_FMT_BGRX_8888;
            int copyWidth = Math.Min(bufWidth, _width);
            int copyHeight = Math.Min(bufHeight, _height);
            int rowBytes = copyWidth * 4;
            if (stride < rowBytes)
                rowBytes = stride;

            fixed (byte* srcBase = _frame)
            {
                byte* dstBase = (byte*)addr;
                for (int y = 0; y < copyHeight; y++)
                {
                    byte* src = srcBase + (long)y * _width * 4;
                    byte* dst = dstBase + (long)y * stride;
                    if (!bgra)
                    {
                        Buffer.MemoryCopy(src, dst, rowBytes, rowBytes);
                    }
                    else
                    {
                        for (int x = 0; x < copyWidth; x++)
                        {
                            dst[x * 4] = src[x * 4 + 2];
                            dst[x * 4 + 1] = src[x * 4 + 1];
                            dst[x * 4 + 2] = src[x * 4];
                            dst[x * 4 + 3] = src[x * 4 + 3];
                        }
                    }
                }
            }

            // Flush 的 acquireFenceFd 不能复用 RequestBuffer 的 releaseFenceFd，这里传 -1。
            var region = new NativeRegion { rects = IntPtr.Zero, rectNumber = 0 };
            int flushRet = ExternalWindow.OH_NativeWindow_NativeWindowFlushBuffer(_window, buffer, -1, region);
            buffer = IntPtr.Zero; // 已交还队列，不再 Abort / Unreference
            if (flushRet != 0)
            {
                WarnThrottled($"FlushBuffer 返回 {flushRet}");
            }
            else if (!_loggedFirstPresent)
            {
                _loggedFirstPresent = true;
                Log.Info($"NativeWindow 软件呈屏成功: {bufWidth}x{bufHeight} stride={stride} format={format} size={size}");
            }
        }
        catch (Exception ex)
        {
            WarnThrottled($"NativeWindow 呈屏异常: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            ExternalWindow.munmap(addr, (nuint)mapSize);
            if (buffer != IntPtr.Zero)
                AbortBuffer(buffer);
        }
    }

    private static void WaitAndCloseFence(ref int fenceFd)
    {
        if (fenceFd < 0)
            return;
        var pfd = new PollFd { fd = fenceFd, events = PollIn, revents = 0 };
        ExternalWindow.poll(&pfd, 1, 1000);
        ExternalWindow.close(fenceFd);
        fenceFd = -1;
    }

    private void AbortBuffer(IntPtr buffer)
    {
        int ret = ExternalWindow.OH_NativeWindow_NativeWindowAbortBuffer(_window, buffer);
        if (ret != 0)
            WarnThrottled($"AbortBuffer 返回 {ret}");
    }

    public void Dispose()
    {
    }

    private void WarnThrottled(string message)
    {
        if (_warnCount++ < 5)
            Log.Warn(message);
    }

    private sealed class CpuTexture : ICpuTextureResource
    {
        public int Width { get; }
        public int Height { get; }
        public byte[] Pixels { get; }

        public CpuTexture(int width, int height, ReadOnlySpan<byte> rgba)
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

    private sealed class CpuRenderTarget : IRenderTargetResource, ICpuTextureResource
    {
        public int Width { get; }
        public int Height { get; }
        public byte[] Pixels { get; }
        public Color ClearColor { get; set; } = Color.Transparent;

        public CpuRenderTarget(int width, int height)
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