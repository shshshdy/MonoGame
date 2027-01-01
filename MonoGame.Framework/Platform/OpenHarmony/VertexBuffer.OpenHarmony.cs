using System;
using System.Runtime.InteropServices;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// 顶点缓冲：CPU 侧保留一份字节镜像（<c>_data</c>），供后续在 GraphicsDevice 绘制管线中
/// 上传到 Vulkan 顶点缓冲；当前绘制管线未接通，只维护数据与生命周期。
/// </summary>
public partial class VertexBuffer
{
    private byte[]? _data;

    /// <summary>CPU 侧顶点字节镜像（供 Effect 管线在绘制时上传到 GPU 顶点缓冲）。</summary>
    internal byte[]? OHOSRawData => _data;

    private unsafe void PlatformConstruct()
    {
        _data = new byte[Math.Max(0, VertexCount * VertexDeclaration.VertexStride)];
    }

    private unsafe void PlatformGetData<T>(int offsetInBytes, T[] data, int startIndex, int elementCount, int vertexStride)
    {
        if (_data == null)
            return;

        var elementSize = Marshal.SizeOf<T>();
        var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var dst = new Span<byte>((byte*)handle.AddrOfPinnedObject() + startIndex * elementSize, elementCount * elementSize);
            var bytes = Math.Min(dst.Length, Math.Max(0, _data.Length - offsetInBytes));
            if (bytes > 0)
                _data.AsSpan(offsetInBytes, bytes).CopyTo(dst);
        }
        finally
        {
            handle.Free();
        }
    }

    private unsafe void PlatformSetData<T>(int offsetInBytes, T[] data, int startIndex, int elementCount, int vertexStride, SetDataOptions options, int bufferSize, int elementSizeInBytes)
    {
        var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var src = new ReadOnlySpan<byte>((byte*)handle.AddrOfPinnedObject() + startIndex * elementSizeInBytes, elementCount * elementSizeInBytes);
            WriteBytes(offsetInBytes, src, bufferSize);
        }
        finally
        {
            handle.Free();
        }
    }

    private unsafe void PlatformSetData<T>(int offsetInBytes, Span<T> data, int elementCount, int vertexStride, SetDataOptions options, int bufferSize, int elementSizeInBytes)
    {
        // 核心的 Span<T> 重载没有 struct 约束，不能直接用 MemoryMarshal.AsBytes，这里通过 fixed 取原始字节。
        fixed (T* ptr = data)
        {
            var bytes = new ReadOnlySpan<byte>(ptr, Math.Min(elementCount, data.Length) * elementSizeInBytes);
            WriteBytes(offsetInBytes, bytes, bufferSize);
        }
    }

    private void WriteBytes(int offsetInBytes, ReadOnlySpan<byte> bytes, int bufferSize)
    {
        if (bufferSize > 0 && (_data == null || _data.Length < bufferSize))
            _data = new byte[bufferSize];
        if (_data == null)
            return;
        var count = Math.Min(bytes.Length, Math.Max(0, _data.Length - offsetInBytes));
        if (count > 0)
            bytes.Slice(0, count).CopyTo(_data.AsSpan(offsetInBytes, count));
    }

    private void PlatformGraphicsDeviceResetting()
    {
        _data = null;
    }

    protected override void Dispose(bool disposing)
    {
        _data = null;
        base.Dispose(disposing);
    }
}
