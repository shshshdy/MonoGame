using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Graphics;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// OpenHarmony 通用 Effect 绘制录制（平台 partial）：把共享核心 Effect 管线（EffectPass.Apply →
/// VertexShader/PixelShader/ConstantBuffer/Textures/SamplerStates/BlendState/RasterizerState）
/// 的当前状态在绘制调用时刻拍成 <see cref="EffectDrawCall"/>，交给 Present 时的
/// <see cref="IGraphicsBackend.RenderFrame"/>（Vulkan 下由 <c>VulkanContext</c> 建/选管线并提交）。
/// </summary>
public partial class GraphicsDevice
{
    private static readonly EffectDrawCall[] s_emptyEffectCalls = Array.Empty<EffectDrawCall>();

    private readonly List<EffectDrawCall> _frameEffectCalls = new();
    private readonly Dictionary<(Shader shader, VertexDeclaration declaration), EffectVertexLayout> _ohosEffectLayoutCache = new();
    private int _ohosEffectWarnCount;

    /// <summary>当前是否应走通用 Effect 管线（后端支持 + 绑定了非内置 SpriteEffect 的着色器）。</summary>
    private bool OhosUseEffectPipeline()
    {
        if (!_backend.SupportsEffectPipeline)
            return false;
        var vs = _vertexShader;
        var ps = _pixelShader;
        if (vs == null || ps == null)
            return false;
        // 内置 SpriteEffect 的顶点/像素着色器（SpriteBatch 默认路径）保持原有专用 2D 桥。
        return !(vs.OHOSIsStockSpriteShader && ps.OHOSIsStockSpriteShader);
    }

    private bool OhosUseEffectPipelineForBufferDraws()
    {
        if (!_backend.SupportsEffectPipeline)
            return false;
        return _vertexShader != null && _pixelShader != null;
    }

    private void WarnEffectDrawThrottled(string message)
    {
        if (_ohosEffectWarnCount >= 8)
            return;
        _ohosEffectWarnCount++;
        Log.Warn(message);
    }

    private bool TryResolveEffectShaders(out Shader vertexShader, out Shader pixelShader, out object vertexHandle, out object pixelHandle)
    {
        vertexShader = _vertexShader!;
        pixelShader = _pixelShader!;
        vertexHandle = vertexShader.OHOSGetBackendShader()!;
        pixelHandle = pixelShader.OHOSGetBackendShader()!;
        if (vertexHandle == null || pixelHandle == null)
        {
            WarnEffectDrawThrottled(
                $"OpenHarmony Effect 绘制跳过：着色器 {vertexShader.Entrypoint}/{pixelShader.Entrypoint} 的后端资源不可用" +
                "（需要 /Profile:Vulkan 的 .mgfxo，且后端为支持 Effect 的 Vulkan 管线）");
            return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- 用户顶点数组（UserPrimitives / UserIndexedPrimitives）

    private unsafe void RecordEffectDrawUserIndexed<T>(
        PrimitiveType primitiveType, T[] vertexData, int vertexOffset, int numVertices,
        short[]? index16, int[]? index32Data, int indexOffset, int primitiveCount, VertexDeclaration vertexDeclaration) where T : struct
    {
        if (!OhosUseEffectPipeline())
            return;
        if (primitiveCount <= 0 || numVertices <= 0)
            return;
        if (!TryResolveEffectShaders(out var vs, out var ps, out var vsHandle, out var psHandle))
            return;

        if (vertexOffset < 0 || numVertices > vertexData.Length - vertexOffset)
        {
            WarnEffectDrawThrottled($"OpenHarmony Effect 绘制参数越界：vertexOffset={vertexOffset} numVertices={numVertices} length={vertexData.Length}");
            return;
        }

        int indexCount = EffectPipelineUtil.PrimitiveIndexCount(primitiveType, primitiveCount);
        var vertexBytes = new byte[numVertices * vertexDeclaration.VertexStride];
        CopyUserVertices(vertexData, vertexOffset, numVertices, vertexDeclaration.VertexStride, vertexBytes);

        byte[]? indexBytes = null;
        bool index32 = false;
        if (index16 != null)
        {
            if (indexOffset < 0 || indexCount > index16.Length - indexOffset)
            {
                WarnEffectDrawThrottled("OpenHarmony Effect 绘制参数越界：索引数组长度不足（short）");
                return;
            }
            indexBytes = new byte[indexCount * sizeof(short)];
            MemoryMarshal.AsBytes(index16.AsSpan(indexOffset, indexCount)).CopyTo(indexBytes);
        }
        else if (index32Data != null)
        {
            if (indexOffset < 0 || indexCount > index32Data.Length - indexOffset)
            {
                WarnEffectDrawThrottled("OpenHarmony Effect 绘制参数越界：索引数组长度不足（int）");
                return;
            }
            index32 = true;
            indexBytes = new byte[indexCount * sizeof(int)];
            MemoryMarshal.AsBytes(index32Data.AsSpan(indexOffset, indexCount)).CopyTo(indexBytes);
        }

        var layout = GetEffectVertexLayout(vs, vertexDeclaration, 0);
        var call = BuildEffectDrawCall(
            primitiveType, vs, ps, vsHandle, psHandle, layout, vertexBytes, 0,
            vertexStart: 0, vertexCount: numVertices,
            indexBytes, index32, startIndex: 0, indexCount, baseVertex: 0);
        AddEffectDrawCall(call);
    }

    private static void CopyUserVertices<T>(T[] vertexData, int vertexOffset, int vertexCount, int stride, byte[] destination) where T : struct
    {
        int elementSize = System.Runtime.InteropServices.Marshal.SizeOf<T>();
        int copySize = Math.Min(elementSize, stride);
        for (int i = 0; i < vertexCount; i++)
        {
            var src = MemoryMarshal.AsBytes(vertexData.AsSpan(vertexOffset + i, 1));
            src.Slice(0, copySize).CopyTo(destination.AsSpan(i * stride, copySize));
        }
    }

    private void RecordEffectDrawUserPrimitives<T>(
        PrimitiveType primitiveType, T[] vertexData, int vertexOffset, VertexDeclaration vertexDeclaration, int vertexCount) where T : struct
    {
        if (!OhosUseEffectPipelineForBufferDraws() || vertexCount <= 0)
        {
            WarnUnsupportedDraw(typeof(T), primitiveType);
            return;
        }
        if (!TryResolveEffectShaders(out var vs, out var ps, out var vsHandle, out var psHandle))
            return;
        if (vertexOffset < 0 || vertexCount > vertexData.Length - vertexOffset)
        {
            WarnEffectDrawThrottled($"OpenHarmony Effect 绘制参数越界：vertexOffset={vertexOffset} vertexCount={vertexCount} length={vertexData.Length}");
            return;
        }

        var vertexBytes = new byte[vertexCount * vertexDeclaration.VertexStride];
        CopyUserVertices(vertexData, vertexOffset, vertexCount, vertexDeclaration.VertexStride, vertexBytes);
        var layout = GetEffectVertexLayout(vs, vertexDeclaration, 0);
        var call = BuildEffectDrawCall(
            primitiveType, vs, ps, vsHandle, psHandle, layout, vertexBytes, 0,
            vertexStart: 0, vertexCount,
            indexBytes: null, index32: false, startIndex: 0, indexCount: 0, baseVertex: 0);
        AddEffectDrawCall(call);
    }

    // ---------------------------------------------------------------- 顶点缓冲 / 索引缓冲

    private void RecordEffectDrawIndexedPrimitives(PrimitiveType primitiveType, int baseVertex, int startIndex, int primitiveCount)
    {
        if (!OhosUseEffectPipelineForBufferDraws())
        {
            WarnUnsupportedDraw(typeof(VertexBuffer), primitiveType);
            return;
        }
        if (primitiveCount <= 0)
            return;
        if (!TryResolveEffectShaders(out var vs, out var ps, out var vsHandle, out var psHandle))
            return;

        var vertexBuffer = GetBoundVertexBuffer0(out int vertexOffsetInVertices);
        var indexBuffer = _indexBuffer;
        if (vertexBuffer == null || indexBuffer == null)
        {
            WarnEffectDrawThrottled("OpenHarmony Effect 索引绘制跳过：未绑定顶点缓冲或索引缓冲");
            return;
        }

        var vbData = vertexBuffer.OHOSRawData;
        var ibData = indexBuffer.OHOSRawData;
        if (vbData == null || ibData == null)
        {
            WarnEffectDrawThrottled("OpenHarmony Effect 索引绘制跳过：顶点/索引缓冲数据不可用");
            return;
        }

        int indexCount = EffectPipelineUtil.PrimitiveIndexCount(primitiveType, primitiveCount);
        bool index32 = indexBuffer.IndexElementSize == IndexElementSize.ThirtyTwoBits;
        int indexStride = index32 ? 4 : 2;
        int startIndexBytes = startIndex * indexStride;
        int indexByteCount = indexCount * indexStride;
        if (startIndex < 0 || startIndexBytes + indexByteCount > ibData.Length)
        {
            WarnEffectDrawThrottled("OpenHarmony Effect 索引绘制参数越界：索引缓冲长度不足");
            return;
        }
        var indexBytes = new byte[indexByteCount];
        Array.Copy(ibData, startIndexBytes, indexBytes, 0, indexByteCount);

        var declaration = vertexBuffer.VertexDeclaration;
        var layout = GetEffectVertexLayout(vs, declaration, 0);
        var call = BuildEffectDrawCall(
            primitiveType, vs, ps, vsHandle, psHandle, layout, (byte[])vbData.Clone(),
            vertexBufferOffset: vertexOffsetInVertices * declaration.VertexStride,
            vertexStart: 0, vertexCount: 0,
            indexBytes, index32, startIndex: 0, indexCount, baseVertex);
        AddEffectDrawCall(call);
    }

    private void RecordEffectDrawPrimitives(PrimitiveType primitiveType, int vertexStart, int vertexCount)
    {
        if (!OhosUseEffectPipelineForBufferDraws())
        {
            WarnUnsupportedDraw(typeof(VertexBuffer), primitiveType);
            return;
        }
        if (vertexCount <= 0)
            return;
        if (!TryResolveEffectShaders(out var vs, out var ps, out var vsHandle, out var psHandle))
            return;

        var vertexBuffer = GetBoundVertexBuffer0(out int vertexOffsetInVertices);
        if (vertexBuffer == null)
        {
            WarnEffectDrawThrottled("OpenHarmony Effect 绘制跳过：未绑定顶点缓冲");
            return;
        }
        var vbData = vertexBuffer.OHOSRawData;
        if (vbData == null)
        {
            WarnEffectDrawThrottled("OpenHarmony Effect 绘制跳过：顶点缓冲数据不可用");
            return;
        }

        var declaration = vertexBuffer.VertexDeclaration;
        var layout = GetEffectVertexLayout(vs, declaration, 0);
        var call = BuildEffectDrawCall(
            primitiveType, vs, ps, vsHandle, psHandle, layout, (byte[])vbData.Clone(),
            vertexBufferOffset: vertexOffsetInVertices * declaration.VertexStride,
            vertexStart, vertexCount,
            indexBytes: null, index32: false, startIndex: 0, indexCount: 0, baseVertex: 0);
        AddEffectDrawCall(call);
    }

    private VertexBuffer? GetBoundVertexBuffer0(out int vertexOffsetInVertices)
    {
        vertexOffsetInVertices = 0;
        if (_vertexBuffers == null || _vertexBuffers.Count == 0)
            return null;
        var binding = _vertexBuffers.Get(0);
        vertexOffsetInVertices = binding.VertexOffset;
        if (_vertexBuffers.Count > 1)
            WarnEffectDrawThrottled($"OpenHarmony Effect 绘制暂只支持单个顶点流（当前绑定 {_vertexBuffers.Count} 个），只取流 0");
        return binding.VertexBuffer;
    }

    // ---------------------------------------------------------------- 组装 EffectDrawCall

    private EffectDrawCall BuildEffectDrawCall(
        PrimitiveType primitiveType, Shader vs, Shader ps, object vsHandle, object psHandle,
        EffectVertexLayout layout, byte[] vertexBytes, int vertexBufferOffset,
        int vertexStart, int vertexCount,
        byte[]? indexBytes, bool index32, int startIndex, int indexCount, int baseVertex)
    {
        CaptureEffectResources(vs, ps, out var textures, out var samplers);
        return new EffectDrawCall
        {
            VertexShader = vsHandle,
            PixelShader = psHandle,
            Target = _currentTarget,
            Topology = (byte)primitiveType,
            VertexBytes = vertexBytes,
            VertexLayout = layout,
            VertexBufferOffset = vertexBufferOffset,
            VertexStart = vertexStart,
            VertexCount = vertexCount,
            IndexBytes = indexBytes,
            Index32 = index32,
            StartIndex = startIndex,
            IndexCount = indexCount,
            BaseVertex = baseVertex,
            UniformVertex = vs.OHOSUniformSlots != 0 ? CopyConstantBuffer(_vertexConstantBuffers[0]) : null,
            UniformPixel = ps.OHOSUniformSlots != 0 ? CopyConstantBuffer(_pixelConstantBuffers[0]) : null,
            Textures = textures,
            Samplers = samplers,
            Blend = CaptureEffectBlend(),
            Rasterizer = CaptureEffectRasterizer(),
            DepthStencil = CaptureEffectDepthStencil(),
        };
    }

    private void AddEffectDrawCall(EffectDrawCall call)
    {
        int callIndex = _frameEffectCalls.Count;
        _frameEffectCalls.Add(call);
        _frameCommands.Add(new FrameCommand
        {
            Kind = FrameCommandKind.EffectDraw,
            Target = _currentTarget,
            CallIndex = callIndex,
        });
    }

    private byte[]? CopyConstantBuffer(ConstantBuffer? buffer)
    {
        if (buffer == null || buffer.IsDisposed)
            return null;
        var raw = buffer.OHOSRawData;
        if (raw.Length == 0)
            return null;
        return raw.ToArray();
    }

    private void CaptureEffectResources(Shader vs, Shader ps, out EffectTextureBinding[] textures, out EffectSamplerBinding[] samplers)
    {
        var vsBlob = vs.OHOSBlob;
        var psBlob = ps.OHOSBlob;
        int texCount = 0, sampCount = 0;
        if (vsBlob != null)
        {
            texCount += BitOperations.PopCount(vsBlob.TextureSlots);
            sampCount += BitOperations.PopCount(vsBlob.SamplerSlots);
        }
        if (psBlob != null)
        {
            texCount += BitOperations.PopCount(psBlob.TextureSlots);
            sampCount += BitOperations.PopCount(psBlob.SamplerSlots);
        }

        textures = texCount > 0 ? new EffectTextureBinding[texCount] : Array.Empty<EffectTextureBinding>();
        samplers = sampCount > 0 ? new EffectSamplerBinding[sampCount] : Array.Empty<EffectSamplerBinding>();
        int ti = 0, si = 0;
        CaptureStageResources(0, vsBlob, VertexTextures, VertexSamplerStates, MaxVertexTextureSlots,
            textures, samplers, ref ti, ref si);
        CaptureStageResources(1, psBlob, Textures, SamplerStates, MaxTextureSlots,
            textures, samplers, ref ti, ref si);
    }

    private void CaptureStageResources(
        int stage, EffectShaderBlob? blob, TextureCollection stageTextures, SamplerStateCollection stageSamplers, int maxSlots,
        EffectTextureBinding[] textures, EffectSamplerBinding[] samplers, ref int ti, ref int si)
    {
        if (blob == null)
            return;
        uint texMask = blob.TextureSlots;
        for (int slot = 0; slot < 16 && slot < maxSlots; slot++)
        {
            if ((texMask & (1u << slot)) == 0)
                continue;
            Texture? texture = stageTextures[slot];
            textures[ti++] = new EffectTextureBinding
            {
                Stage = stage,
                Slot = slot,
                Texture = ResolveEffectTexture(texture),
            };
        }

        uint sampMask = blob.SamplerSlots;
        for (int slot = 0; slot < 16 && slot < maxSlots; slot++)
        {
            if ((sampMask & (1u << slot)) == 0)
                continue;
            samplers[si++] = new EffectSamplerBinding
            {
                Stage = stage,
                Slot = slot,
                Sampler = CaptureSampler(stageSamplers[slot]),
            };
        }
    }

    private ITextureResource? ResolveEffectTexture(Texture? texture)
    {
        if (texture == null)
            return null;
        if (texture is RenderTarget2D rt)
            return rt.TargetResource;
        if (texture is Texture2D t2)
        {
            if (t2.Resource == null)
                t2.EnsureResource();
            return t2.Resource;
        }
        WarnEffectDrawThrottled($"OpenHarmony Effect 纹理只支持 2D（Texture2D / RenderTarget2D），已忽略 {texture.GetType().Name}");
        return null;
    }

    private static EffectSamplerDesc CaptureSampler(SamplerState sampler)
    {
        var border = sampler.BorderColor;
        return new EffectSamplerDesc
        {
            Filter = (byte)sampler.Filter,
            AddressU = (byte)sampler.AddressU,
            AddressV = (byte)sampler.AddressV,
            AddressW = (byte)sampler.AddressW,
            BorderR = border.R,
            BorderG = border.G,
            BorderB = border.B,
            BorderA = border.A,
            MaxAnisotropy = (byte)Math.Clamp(sampler.MaxAnisotropy, 1, 255),
            MipLodBias = sampler.MipMapLevelOfDetailBias,
            MaxMipLevel = sampler.MaxMipLevel,
        };
    }

    private EffectBlendDesc CaptureEffectBlend()
    {
        var state = _actualBlendState ?? _blendState ?? BlendState.AlphaBlend;
        var factor = BlendFactor;
        return new EffectBlendDesc
        {
            SrcColor = (byte)state.ColorSourceBlend,
            DstColor = (byte)state.ColorDestinationBlend,
            SrcAlpha = (byte)state.AlphaSourceBlend,
            DstAlpha = (byte)state.AlphaDestinationBlend,
            ColorOp = (byte)state.ColorBlendFunction,
            AlphaOp = (byte)state.AlphaBlendFunction,
            ColorWriteMask = (byte)state.ColorWriteChannels,
            FactorR = factor.R / 255f,
            FactorG = factor.G / 255f,
            FactorB = factor.B / 255f,
            FactorA = factor.A / 255f,
        };
    }

    private EffectRasterizerDesc CaptureEffectRasterizer()
    {
        var state = _actualRasterizerState ?? RasterizerState.CullCounterClockwise;
        return new EffectRasterizerDesc
        {
            CullMode = (byte)state.CullMode,
            FillMode = (byte)state.FillMode,
            DepthBiasEnable = state.DepthBias != 0f || state.SlopeScaleDepthBias != 0f,
            DepthBias = state.DepthBias,
            SlopeScaleDepthBias = state.SlopeScaleDepthBias,
        };
    }

    private EffectDepthStencilDesc CaptureEffectDepthStencil()
    {
        var state = _actualDepthStencilState ?? DepthStencilState.Default;
        return new EffectDepthStencilDesc
        {
            DepthEnable = state.DepthBufferEnable,
            DepthWrite = state.DepthBufferWriteEnable,
            DepthFunc = (byte)state.DepthBufferFunction,
        };
    }

    // ---------------------------------------------------------------- 顶点输入布局（语义匹配，同 Native VertexInputLayout.GenerateInputElements）

    private EffectVertexLayout GetEffectVertexLayout(Shader vertexShader, VertexDeclaration declaration, int instanceFrequency)
    {
        var key = (vertexShader, declaration);
        if (_ohosEffectLayoutCache.TryGetValue(key, out var cached))
            return cached;
        var layout = BuildEffectVertexLayout(vertexShader, new[] { declaration }, new[] { instanceFrequency });
        _ohosEffectLayoutCache[key] = layout;
        return layout;
    }

    private static EffectVertexLayout BuildEffectVertexLayout(Shader vertexShader, VertexDeclaration[] declarations, int[] instanceFrequencies)
    {
        var attributes = vertexShader.Attributes;
        var layout = new EffectVertexLayout
        {
            Attributes = new EffectVertexAttribute[attributes.Length],
            Strides = new int[declarations.Length],
            InputRates = new byte[declarations.Length],
        };
        for (int j = 0; j < declarations.Length; j++)
        {
            layout.Strides[j] = declarations[j].VertexStride;
            layout.InputRates[j] = (byte)(instanceFrequencies[j] > 0 ? 1 : 0);
        }

        for (int i = 0; i < attributes.Length; i++)
        {
            var attr = attributes[i];
            bool found = false;
            for (int j = 0; j < declarations.Length && !found; j++)
            {
                var elements = declarations[j].InternalVertexElements;
                for (int k = 0; k < elements.Length; k++)
                {
                    var element = elements[k];
                    if (element.VertexElementUsage == attr.usage && element.UsageIndex == attr.index)
                    {
                        layout.Attributes[i] = new EffectVertexAttribute
                        {
                            Location = i,
                            Binding = j,
                            Format = EffectPipelineUtil.ToVkFormat(element.VertexElementFormat),
                            Offset = element.Offset,
                        };
                        found = true;
                        break;
                    }
                }
            }

            if (!found)
            {
                var declarationElements = new List<string>();
                foreach (var d in declarations)
                    foreach (var e in d.InternalVertexElements)
                        declarationElements.Add($"{e.VertexElementUsage}{e.UsageIndex}");
                throw new InvalidOperationException(
                    $"OpenHarmony Effect 绘制失败：当前顶点声明缺少顶点着色器输入 {attr.ToShaderSemantic()}。" +
                    $"声明包含的元素: {string.Join(", ", declarationElements)}。");
            }
        }

        // FNV-1a 64 位哈希：用于 Vulkan 管线缓存键（布局相同的不同 VertexDeclaration 复用同一管线）。
        ulong hash = 14695981039346656037UL;
        static void Mix(ref ulong h, ulong value)
        {
            h ^= value;
            h *= 1099511628211UL;
        }
        foreach (var a in layout.Attributes)
        {
            Mix(ref hash, (ulong)a.Location);
            Mix(ref hash, (ulong)a.Binding);
            Mix(ref hash, (ulong)a.Format);
            Mix(ref hash, (ulong)a.Offset);
        }
        for (int j = 0; j < layout.Strides.Length; j++)
        {
            Mix(ref hash, (ulong)layout.Strides[j]);
            Mix(ref hash, layout.InputRates[j]);
        }
        layout.Hash = hash;
        return layout;
    }
}
