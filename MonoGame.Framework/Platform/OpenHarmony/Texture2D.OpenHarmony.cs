using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// 2D 纹理：CPU 侧保留 RGBA8 像素（<c>_rgba</c>），首次 SetData 时创建后端纹理资源。
/// 支持 level 0、arraySlice 0 的 Color/ColorSRgb（RGBA8）与 Alpha8（字形遮罩，扩展为白色 RGBA）数据；
/// 其余组合按“忽略 mip 层/不支持的格式”处理。
/// </summary>
public partial class Texture2D : Texture
{
    internal ITextureResource? Resource;

    private byte[]? _rgba;

    private void PlatformConstruct(int width, int height, bool mipmap, SurfaceFormat format, SurfaceType type, bool shared)
    {
        if (type != SurfaceType.Texture)
            return;

        var bytes = width * height * 4;
        _rgba = new byte[bytes];
    }

    internal void EnsureResource()
    {
        if (Resource == null && _rgba != null && GraphicsDevice != null)
            Resource = GraphicsDevice.Backend.CreateTexture(width, height, _rgba);
    }

    private void PlatformSetData<T>(int level, T[] data, int startIndex, int elementCount) where T : struct
    {
        if (level != 0 || _rgba == null)
            return;

        var bytes = MemoryMarshal.AsBytes(data.AsSpan(startIndex, elementCount));
        if (_format == SurfaceFormat.Alpha8)
        {
            var count = Math.Min(bytes.Length, width * height);
            for (var i = 0; i < count; i++)
            {
                var dst = i * 4;
                _rgba[dst] = 255;
                _rgba[dst + 1] = 255;
                _rgba[dst + 2] = 255;
                _rgba[dst + 3] = bytes[i];
            }
        }
        else
        {
            var copy = Math.Min(bytes.Length, _rgba.Length);
            bytes.Slice(0, copy).CopyTo(_rgba);
        }

        Resource?.Dispose();
        Resource = null;
        EnsureResource();
    }

    private void PlatformSetData<T>(int level, int arraySlice, Rectangle rect, T[] data, int startIndex, int elementCount) where T : struct
    {
        if (level != 0 || arraySlice != 0 || _rgba == null)
            return;

        var bytes = MemoryMarshal.AsBytes(data.AsSpan(startIndex, elementCount));
        if (_format == SurfaceFormat.Alpha8)
        {
            var src = 0;
            for (var y = 0; y < rect.Height && src < bytes.Length; y++)
            {
                for (var x = 0; x < rect.Width && src < bytes.Length; x++, src++)
                {
                    var dst = ((rect.Y + y) * width + rect.X + x) * 4;
                    _rgba[dst] = 255;
                    _rgba[dst + 1] = 255;
                    _rgba[dst + 2] = 255;
                    _rgba[dst + 3] = bytes[src];
                }
                src += rect.Width - Math.Min(rect.Width, Math.Max(0, bytes.Length - src));
            }
        }
        else
        {
            var rowBytes = rect.Width * 4;
            var src = 0;
            for (var y = 0; y < rect.Height && src < bytes.Length; y++)
            {
                var dst = ((rect.Y + y) * width + rect.X) * 4;
                var count = Math.Min(rowBytes, Math.Min(bytes.Length - src, _rgba.Length - dst));
                if (count <= 0)
                    break;
                bytes.Slice(src, count).CopyTo(_rgba.AsSpan(dst, count));
                src += rowBytes;
            }
        }

        Resource?.Dispose();
        Resource = null;
        EnsureResource();
    }

    private void PlatformGetData<T>(int level, int arraySlice, Rectangle rect, T[] data, int startIndex, int elementCount) where T : struct
    {
        if (level != 0 || arraySlice != 0 || _rgba == null)
            return;

        var bytes = MemoryMarshal.AsBytes(data.AsSpan(startIndex, elementCount));
        if (_format == SurfaceFormat.Alpha8)
        {
            var dst = 0;
            for (var y = 0; y < rect.Height && dst < bytes.Length; y++)
            {
                for (var x = 0; x < rect.Width && dst < bytes.Length; x++, dst++)
                    bytes[dst] = _rgba[((rect.Y + y) * width + rect.X + x) * 4 + 3];
            }
        }
        else
        {
            var rowBytes = rect.Width * 4;
            var dst = 0;
            for (var y = 0; y < rect.Height && dst < bytes.Length; y++)
            {
                var src = ((rect.Y + y) * width + rect.X) * 4;
                var count = Math.Min(rowBytes, Math.Min(bytes.Length - dst, _rgba.Length - src));
                if (count <= 0)
                    break;
                _rgba.AsSpan(src, count).CopyTo(bytes.Slice(dst, count));
                dst += rowBytes;
            }
        }
    }

    private void PlatformReload(Stream textureStream)
    {
        // 由 StbImageSharp 解码后覆盖现有像素（Reload 契约要求尺寸一致由调用方保证）。
        using var ms = new MemoryStream();
        textureStream.CopyTo(ms);
        ms.Position = 0;
        var result = StbImageSharp.ImageResult.FromStream(ms, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        if (result == null || _rgba == null || result.Width != width || result.Height != height)
            return;

        Array.Copy(result.Data, _rgba, Math.Min(result.Data.Length, _rgba.Length));
        Resource?.Dispose();
        Resource = null;
        EnsureResource();
    }

    protected override void PlatformRelease()
    {
        Resource?.Dispose();
        Resource = null;
        _rgba = null;
    }
}
