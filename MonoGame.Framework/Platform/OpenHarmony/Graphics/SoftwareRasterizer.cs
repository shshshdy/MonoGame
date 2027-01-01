using System.IO;
using System.Collections.Generic;
using System;
namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// 参考软件光栅化器（无 Vulkan 设备时使用，也是自检/导出帧的校验路径）：
/// 按 Vulkan 管线的同一套顶点/索引/纹理/混合/采样/离屏目标规则把命令流画到 CPU 帧缓冲。
/// 仅用于离屏查看、模拟器回退与单元测试，真机上仍由 VulkanContext 走 Vulkan。
/// </summary>
internal static class SoftwareRasterizer
{
    public static void RenderFrame(
        Color clearColor,
        ReadOnlySpan<SpriteVertex> vertices,
        ReadOnlySpan<ushort> indices,
        IReadOnlyList<SpriteDrawCall> calls,
        IReadOnlyList<FrameCommand> commands,
        int width,
        int height,
        byte[] mainTarget)
    {
        Fill(mainTarget, clearColor);
        byte[] target = mainTarget;
        int targetW = width;
        int targetH = height;
        ITextureResource? active = null;

        for (int c = 0; c < commands.Count; c++)
        {
            FrameCommand cmd = commands[c];
            ITextureResource? cmdTarget = cmd.Kind switch
            {
                FrameCommandKind.ClearTarget => cmd.Target,
                FrameCommandKind.Draw => cmd.CallIndex >= 0 && cmd.CallIndex < calls.Count ? calls[cmd.CallIndex].Target : null,
                // 通用 Effect 绘制软件光栅化不执行，仅按目标切换（实际无绘制，不需要处理目标）
                _ => active,
            };

            if (!ReferenceEquals(cmdTarget, active))
            {
                active = cmdTarget;
                if (cmdTarget is IRenderTargetResource rt && cmdTarget is ICpuTextureResource rtCpu && rtCpu.Pixels.Length >= rt.Width * rt.Height * 4)
                {
                    target = rtCpu.Pixels;
                    targetW = rt.Width;
                    targetH = rt.Height;
                    Fill(target, rt.ClearColor);
                }
                else
                {
                    target = mainTarget;
                    targetW = width;
                    targetH = height;
                }
            }

            if (cmd.Kind != FrameCommandKind.Draw || cmd.CallIndex < 0 || cmd.CallIndex >= calls.Count)
                continue;
            SpriteDrawCall call = calls[cmd.CallIndex];
            if (call.Texture is not ICpuTextureResource texture || call.IndexCount <= 0)
                continue;

            int end = Math.Min(call.FirstIndex + call.IndexCount, indices.Length);
            for (int i = call.FirstIndex; i + 2 < end; i += 3)
            {
                SpriteVertex v0 = vertices[indices[i]];
                SpriteVertex v1 = vertices[indices[i + 1]];
                SpriteVertex v2 = vertices[indices[i + 2]];
                RasterizeTriangle(v0, v1, v2, texture, call, targetW, targetH, target);
            }
        }
    }

    private static void Fill(byte[] target, Color color)
    {
        for (int p = 0; p + 3 < target.Length; p += 4)
        {
            target[p] = color.R;
            target[p + 1] = color.G;
            target[p + 2] = color.B;
            target[p + 3] = color.A;
        }
    }

    private static void RasterizeTriangle(
        in SpriteVertex v0,
        in SpriteVertex v1,
        in SpriteVertex v2,
        ICpuTextureResource texture,
        SpriteDrawCall call,
        int width,
        int height,
        byte[] target)
    {
        SpriteVertex a = v0, b = v1, c = v2;
        float area = Edge(a.X, a.Y, b.X, b.Y, c.X, c.Y);
        if (area < 0f)
        {
            (b, c) = (c, b);
            area = -area;
        }
        if (area < 1e-6f)
            return;

        float minX = MathF.Min(a.X, MathF.Min(b.X, c.X));
        float maxX = MathF.Max(a.X, MathF.Max(b.X, c.X));
        float minY = MathF.Min(a.Y, MathF.Min(b.Y, c.Y));
        float maxY = MathF.Max(a.Y, MathF.Max(b.Y, c.Y));

        int x0 = Math.Clamp((int)MathF.Floor(minX), 0, width - 1);
        int x1 = Math.Clamp((int)MathF.Ceiling(maxX), 0, width - 1);
        int y0 = Math.Clamp((int)MathF.Floor(minY), 0, height - 1);
        int y1 = Math.Clamp((int)MathF.Ceiling(maxY), 0, height - 1);
        if (x1 < x0 || y1 < y0)
            return;

        float invArea = 1f / area;
        int texW = texture.Width;
        int texH = texture.Height;
        byte[] texPixels = texture.Pixels;
        if (texPixels.Length < texW * texH * 4 || target.Length < width * height * 4)
            return;

        for (int y = y0; y <= y1; y++)
        {
            float py = y + 0.5f;
            for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5f;
                // 重心坐标 + top-left 规则：共享斜边的两个三角形边界像素只归属其中一个，避免半透明被叠两次
                float e0 = Edge(b.X, b.Y, c.X, c.Y, px, py);
                float e1 = Edge(c.X, c.Y, a.X, a.Y, px, py);
                float e2 = Edge(a.X, a.Y, b.X, b.Y, px, py);
                if (!EdgeInside(e0, b.X, b.Y, c.X, c.Y) ||
                    !EdgeInside(e1, c.X, c.Y, a.X, a.Y) ||
                    !EdgeInside(e2, a.X, a.Y, b.X, b.Y))
                    continue;

                float wa = e0 * invArea;
                float wb = e1 * invArea;
                float wc = e2 * invArea;

                float u = wa * a.U + wb * b.U + wc * c.U;
                float v = wa * a.V + wb * b.V + wc * c.V;
                float cr = wa * a.R + wb * b.R + wc * c.R;
                float cg = wa * a.G + wb * b.G + wc * c.G;
                float cb = wa * a.B + wb * b.B + wc * c.B;
                float ca = wa * a.A + wb * b.A + wc * c.A;

                float tr, tg, tb, ta;
                if (call.PointSampler)
                    SampleNearest(texPixels, texW, texH, u, v, out tr, out tg, out tb, out ta);
                else
                    SampleBilinear(texPixels, texW, texH, u, v, out tr, out tg, out tb, out ta);

                // 直通 alpha：纹理采样 × 顶点色
                float sr = tr / 255f * (cr / 255f);
                float sg = tg / 255f * (cg / 255f);
                float sb = tb / 255f * (cb / 255f);
                float sa = ta / 255f * (ca / 255f);

                int p = (y * width + x) * 4;
                float dr = target[p] / 255f;
                float dg = target[p + 1] / 255f;
                float db = target[p + 2] / 255f;
                float da = target[p + 3] / 255f;

                BlendChannel(call.Blend.SrcColor, call.Blend.DstColor, sr, sg, sb, sa, dr, dg, db, da, out float or, out float og, out float ob);
                float sfa = Factor((Blend)call.Blend.SrcAlpha, sa, sa, da, da);
                float dfa = Factor((Blend)call.Blend.DstAlpha, sa, sa, da, da);
                float oa = sa * sfa + da * dfa;

                target[p] = (byte)Math.Clamp(or * 255f + 0.5f, 0f, 255f);
                target[p + 1] = (byte)Math.Clamp(og * 255f + 0.5f, 0f, 255f);
                target[p + 2] = (byte)Math.Clamp(ob * 255f + 0.5f, 0f, 255f);
                target[p + 3] = (byte)Math.Clamp(oa * 255f + 0.5f, 0f, 255f);
            }
        }
    }

    private static bool EdgeInside(float e, float ax, float ay, float bx, float by)
    {
        if (e > 1e-4f) return true;
        if (e < -1e-4f) return false;
        // 边界像素按 top-left 规则只归一侧（y 向下：dy>0 或 dy==0 && dx>0）
        float dy = by - ay;
        float dx = bx - ax;
        return dy > 0f || (dy == 0f && dx > 0f);
    }

    private static void BlendChannel(
        byte srcFactor, byte dstFactor,
        float sr, float sg, float sb, float sa,
        float dr, float dg, float db, float da,
        out float or, out float og, out float ob)
    {
        float fr = Factor((Blend)srcFactor, sr, sa, dr, da);
        float fg = Factor((Blend)srcFactor, sg, sa, dg, da);
        float fb = Factor((Blend)srcFactor, sb, sa, db, da);
        float br = Factor((Blend)dstFactor, sr, sa, dr, da);
        float bg = Factor((Blend)dstFactor, sg, sa, dg, da);
        float bb = Factor((Blend)dstFactor, sb, sa, db, da);
        or = sr * fr + dr * br;
        og = sg * fg + dg * bg;
        ob = sb * fb + db * bb;
    }

    private static float Factor(Blend factor, float s, float sa, float d, float da) => factor switch
    {
        Blend.Zero => 0f,
        Blend.One => 1f,
        Blend.SourceColor => s,
        Blend.InverseSourceColor => 1f - s,
        Blend.DestinationColor => d,
        Blend.InverseDestinationColor => 1f - d,
        Blend.SourceAlpha => sa,
        Blend.InverseSourceAlpha => 1f - sa,
        Blend.DestinationAlpha => da,
        Blend.InverseDestinationAlpha => 1f - da,
        _ => 1f,
    };

    private static void SampleNearest(byte[] pixels, int width, int height, float u, float v, out float r, out float g, out float b, out float a)
    {
        int ix = Math.Clamp((int)MathF.Floor(u * width), 0, width - 1);
        int iy = Math.Clamp((int)MathF.Floor(v * height), 0, height - 1);
        int p = (iy * width + ix) * 4;
        r = pixels[p];
        g = pixels[p + 1];
        b = pixels[p + 2];
        a = pixels[p + 3];
    }

    private static void SampleBilinear(byte[] pixels, int width, int height, float u, float v, out float r, out float g, out float b, out float a)
    {
        // 与 Vulkan sampler 对齐：VK_FILTER_LINEAR + VK_SAMPLER_ADDRESS_MODE_CLAMP_TO_EDGE
        float tx = u * width - 0.5f;
        float ty = v * height - 0.5f;
        int ix0 = (int)MathF.Floor(tx);
        int iy0 = (int)MathF.Floor(ty);
        float fx = tx - ix0;
        float fy = ty - iy0;
        int ix1 = ix0 + 1;
        int iy1 = iy0 + 1;
        ix0 = Math.Clamp(ix0, 0, width - 1);
        ix1 = Math.Clamp(ix1, 0, width - 1);
        iy0 = Math.Clamp(iy0, 0, height - 1);
        iy1 = Math.Clamp(iy1, 0, height - 1);

        int p00 = (iy0 * width + ix0) * 4;
        int p10 = (iy0 * width + ix1) * 4;
        int p01 = (iy1 * width + ix0) * 4;
        int p11 = (iy1 * width + ix1) * 4;
        float w00 = (1f - fx) * (1f - fy);
        float w10 = fx * (1f - fy);
        float w01 = (1f - fx) * fy;
        float w11 = fx * fy;
        r = pixels[p00] * w00 + pixels[p10] * w10 + pixels[p01] * w01 + pixels[p11] * w11;
        g = pixels[p00 + 1] * w00 + pixels[p10 + 1] * w10 + pixels[p01 + 1] * w01 + pixels[p11 + 1] * w11;
        b = pixels[p00 + 2] * w00 + pixels[p10 + 2] * w10 + pixels[p01 + 2] * w01 + pixels[p11 + 2] * w11;
        a = pixels[p00 + 3] * w00 + pixels[p10 + 3] * w10 + pixels[p01 + 3] * w01 + pixels[p11 + 3] * w11;
    }

    private static float Edge(float ax, float ay, float bx, float by, float px, float py)
    {
        return (bx - ax) * (py - ay) - (by - ay) * (px - ax);
    }

    /// <summary>把 RGBA 帧缓冲写成 24 位 BMP（行自底向上，输入行 0 为画面顶部）。</summary>
    public static void SaveBmp(string path, byte[] rgba, int width, int height)
    {
        int rowStride = (width * 3 + 3) & ~3;
        int imageSize = rowStride * height;
        int fileSize = 54 + imageSize;
        byte[] header = new byte[54];
        header[0] = (byte)'B';
        header[1] = (byte)'M';
        WriteInt(header, 2, fileSize);
        WriteInt(header, 10, 54);
        WriteInt(header, 14, 40);
        WriteInt(header, 18, width);
        WriteInt(header, 22, height);
        header[26] = 1;
        header[28] = 24;
        WriteInt(header, 34, imageSize);
        WriteInt(header, 38, 2835);
        WriteInt(header, 42, 2835);

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        fs.Write(header);
        byte[] row = new byte[rowStride];
        for (int y = height - 1; y >= 0; y--)
        {
            Array.Clear(row);
            int src = y * width * 4;
            for (int x = 0; x < width; x++)
            {
                int d = x * 3;
                row[d] = rgba[src + x * 4 + 2];
                row[d + 1] = rgba[src + x * 4 + 1];
                row[d + 2] = rgba[src + x * 4];
            }
            fs.Write(row);
        }
    }

    private static void WriteInt(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
        buffer[offset + 2] = (byte)(value >> 16);
        buffer[offset + 3] = (byte)(value >> 24);
    }
}