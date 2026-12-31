using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// 共享核心 2D 绘制管线（SpriteBatch）到 OHOS 内部后端（<see cref="IGraphicsBackend"/>）的桥接。
///
/// 核心 SpriteBatch 的路径：SpriteEffect（矩阵经顶点常量缓冲 0 下发）→
/// <see cref="GraphicsDevice.DrawUserIndexedPrimitives{T}(PrimitiveType, T[], int, int, short[], int, int, VertexDeclaration)"/>
/// → <see cref="PlatformDrawUserIndexedPrimitives{T}"/>(VertexPositionColorTexture)。
/// 这里把顶点（应用 SpriteEffect 的 MatrixTransform * Projection）转换到像素坐标，
/// 转成后端使用的 <see cref="SpriteVertex"/>（20 字节），按当前纹理/混合/采样状态生成
/// <see cref="SpriteDrawCall"/> 与帧命令，在 Present 时由 <see cref="IGraphicsBackend.RenderFrame"/> 一次性提交。
/// </summary>
public partial class GraphicsDevice
{
    private const int MaxFrameVertices = ushort.MaxValue;
    private readonly List<SpriteVertex> _frameVertices = new();
    private readonly List<ushort> _frameIndices = new();
    private readonly List<SpriteDrawCall> _frameCalls = new();
    private readonly List<FrameCommand> _frameCommands = new();
    private bool _ohosSpriteBridgeWarned;

    private void PlatformDrawUserIndexedPrimitives<T>(
        PrimitiveType primitiveType, T[] vertexData, int vertexOffset, int numVertices,
        short[] indexData, int indexOffset, int primitiveCount, VertexDeclaration vertexDeclaration) where T : struct
    {
        if (primitiveType != PrimitiveType.TriangleList || vertexData is not VertexPositionColorTexture[] vertices)
        {
            WarnUnsupportedDraw(typeof(T), primitiveType);
            return;
        }

        AppendSpriteBatchDraw(vertices, vertexOffset, numVertices, indexData, null, indexOffset, primitiveCount);
    }

    private void PlatformDrawUserIndexedPrimitives<T>(
        PrimitiveType primitiveType, T[] vertexData, int vertexOffset, int numVertices,
        int[] indexData, int indexOffset, int primitiveCount, VertexDeclaration vertexDeclaration) where T : struct
    {
        if (primitiveType != PrimitiveType.TriangleList || vertexData is not VertexPositionColorTexture[] vertices)
        {
            WarnUnsupportedDraw(typeof(T), primitiveType);
            return;
        }

        AppendSpriteBatchDraw(vertices, vertexOffset, numVertices, null, indexData, indexOffset, primitiveCount);
    }

    private void WarnUnsupportedDraw(Type vertexType, PrimitiveType primitiveType)
    {
        if (_ohosSpriteBridgeWarned)
            return;
        _ohosSpriteBridgeWarned = true;
        Log.Warn($"OpenHarmony 2D 桥接暂不支持 {primitiveType} / {vertexType.Name} 绘制，已忽略该 draw call");
    }

    private unsafe void AppendSpriteBatchDraw(
        VertexPositionColorTexture[] vertices, int vertexOffset, int numVertices,
        short[]? indexData16, int[]? indexData32, int indexOffset, int primitiveCount)
    {
        if (primitiveCount <= 0 || numVertices <= 0)
            return;

        int indexCount = primitiveCount * 3;

        var texture = Textures[0] as Texture2D;
        if (texture == null)
            return;
        if (texture.Resource == null)
            texture.EnsureResource();
        var textureResource = texture.Resource;
        if (textureResource == null)
        {
            WarnUnsupportedDraw(typeof(VertexPositionColorTexture), PrimitiveType.TriangleList);
            return;
        }

        if (_frameVertices.Count + numVertices > MaxFrameVertices)
        {
            Log.Warn($"OpenHarmony 单帧顶点数超出上限（{_frameVertices.Count}+{numVertices}），忽略本次绘制");
            return;
        }

        // SpriteEffect 的矩阵（TransformMatrix * Projection）在顶点着色器常量缓冲 0：
        // EffectParameter.SetValue 已按列主序转置，ConstantBuffer 中 16 个 float 依次为
        // 第 0 列 (M11,M21,M31,M41)、第 1 列 …，顶点按行向量 p * M 变换到裁剪空间。
        ReadOnlySpan<float> matrix = default;
        var cb = _vertexConstantBuffers[0];
        if (cb != null && cb.OHOSRawData.Length >= 64)
            matrix = MemoryMarshal.Cast<byte, float>(cb.OHOSRawData.Slice(0, 64));
        bool hasMatrix = matrix.Length == 16;
        Span<float> m = stackalloc float[16];
        if (hasMatrix)
            matrix.CopyTo(m);

        float vw = _currentTarget != null ? _currentTarget.Width : _viewport.Width;
        float vh = _currentTarget != null ? _currentTarget.Height : _viewport.Height;
        if (vw <= 0) vw = Math.Max(1, PresentationParameters.BackBufferWidth);
        if (vh <= 0) vh = Math.Max(1, PresentationParameters.BackBufferHeight);
        float halfW = vw * 0.5f;
        float halfH = vh * 0.5f;

        int firstIndex = _frameIndices.Count;
        int baseVertex = _frameVertices.Count;

        fixed (VertexPositionColorTexture* src = vertices)
        {
            VertexPositionColorTexture* p = src + vertexOffset;
            for (int i = 0; i < numVertices; i++, p++)
            {
                float x = p->Position.X;
                float y = p->Position.Y;
                float sx, sy;
                if (hasMatrix)
                {
                    // _buffer 按列主序存放：b[0..3]=(M11,M21,M31,M41)、b[4..7]=(M12,M22,M32,M42)…
                    // 行向量 p * M：clip.x = p·col? = x*M11 + y*M21 + z*M31 + M41 等。
                    float z = p->Position.Z;
                    float cx = x * m[0] + y * m[1] + z * m[2] + m[3];
                    float cy = x * m[4] + y * m[5] + z * m[6] + m[7];
                    float cw = x * m[12] + y * m[13] + z * m[14] + m[15];
                    if (cw != 0f && cw != 1f)
                    {
                        float inv = 1f / cw;
                        cx *= inv;
                        cy *= inv;
                    }
                    // 裁剪空间 [-1,1] → 像素坐标（屏幕 y 向下）：XNA 正交投影 y=0 在顶部 (+1)，
                    // 而 Vulkan 管线按 y=0 在顶部把像素坐标映射到 NDC，因此屏幕 Y = (1 - clipY) * H/2。
                    sx = (cx + 1f) * halfW;
                    sy = (1f - cy) * halfH;
                }
                else
                {
                    // 无顶点常量缓冲（非 SpriteEffect 路径）：按像素坐标直接提交。
                    sx = x;
                    sy = y;
                }

                var color = p->Color;
                _frameVertices.Add(new SpriteVertex
                {
                    X = sx,
                    Y = sy,
                    U = p->TextureCoordinate.X,
                    V = p->TextureCoordinate.Y,
                    R = color.R,
                    G = color.G,
                    B = color.B,
                    A = color.A,
                });
            }
        }

        if (indexData16 != null)
        {
            for (int i = 0; i < indexCount; i++)
                _frameIndices.Add((ushort)(baseVertex + indexData16[indexOffset + i]));
        }
        else
        {
            for (int i = 0; i < indexCount; i++)
                _frameIndices.Add((ushort)(baseVertex + indexData32![indexOffset + i]));
        }

        var blend = SpriteBlendSetup.From(_actualBlendState ?? _blendState);
        var sampler = SamplerStates[0];
        bool pointSampler = sampler != null &&
            (sampler.Filter == TextureFilter.Point || sampler.Filter == TextureFilter.PointMipLinear);

        int callIndex = _frameCalls.Count;
        _frameCalls.Add(new SpriteDrawCall
        {
            Texture = textureResource,
            FirstIndex = firstIndex,
            IndexCount = indexCount,
            Target = _currentTarget,
            Blend = blend,
            PointSampler = pointSampler,
        });
        _frameCommands.Add(new FrameCommand
        {
            Kind = FrameCommandKind.Draw,
            Target = _currentTarget,
            CallIndex = callIndex,
        });
    }

    // 旧的占位实现保留签名，避免共享核心其它绘制入口调用时编译/链接缺失（当前未接通）。
    private void PlatformDrawUserPrimitives<T>(PrimitiveType primitiveType, T[] vertexData, int vertexOffset, VertexDeclaration vertexDeclaration, int vertexCount) where T : struct
    {
        WarnUnsupportedDraw(typeof(T), primitiveType);
    }

    private void PlatformDrawPrimitives(PrimitiveType primitiveType, int vertexStart, int vertexCount)
    {
        WarnUnsupportedDraw(typeof(VertexBuffer), primitiveType);
    }

    private void PlatformDrawIndexedPrimitives(PrimitiveType primitiveType, int baseVertex, int startIndex, int primitiveCount)
    {
        WarnUnsupportedDraw(typeof(VertexBuffer), primitiveType);
    }

    private void PlatformDrawInstancedPrimitives(PrimitiveType primitiveType, int baseVertex, int startIndex, int primitiveCount, int baseInstance, int instanceCount)
    {
        WarnUnsupportedDraw(typeof(VertexBuffer), primitiveType);
    }
}
