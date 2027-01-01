using System;
using System.Runtime.InteropServices;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>索引缓冲：与 <see cref="VertexBuffer"/> 一样先在 CPU 侧保留字节镜像。</summary>
public partial class IndexBuffer
{
    private byte[]? _data;

    /// <summary>CPU 侧索引字节镜像（供 Effect 管线在绘制时上传到 GPU 索引缓冲）。</summary>
    internal byte[]? OHOSRawData => _data;

    private void PlatformConstruct(IndexElementSize indexElementSize, int indexCount)
    {
        var indexBytes = indexElementSize == IndexElementSize.SixteenBits ? 2 : 4;
        _data = new byte[Math.Max(0, indexCount * indexBytes)];
    }

    private void PlatformGetData<T>(int offsetInBytes, T[] data, int startIndex, int elementCount) where T : struct
    {
        if (_data == null)
            return;

        var dst = MemoryMarshal.AsBytes(data.AsSpan(startIndex, elementCount));
        var bytes = Math.Min(dst.Length, Math.Max(0, _data.Length - offsetInBytes));
        if (bytes > 0)
            _data.AsSpan(offsetInBytes, bytes).CopyTo(dst);
    }

    private void PlatformSetData<T>(int offsetInBytes, T[] data, int startIndex, int elementCount, SetDataOptions options) where T : struct
    {
        if (_data == null)
            return;

        var src = MemoryMarshal.AsBytes(data.AsSpan(startIndex, elementCount));
        var count = Math.Min(src.Length, Math.Max(0, _data.Length - offsetInBytes));
        if (count > 0)
            src.Slice(0, count).CopyTo(_data.AsSpan(offsetInBytes, count));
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
