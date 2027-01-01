using System.Collections.Generic;
using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace OpenHarmony.VulkanGame.Vulkan;

/// <summary>
/// VulkanContext 的通用 Effect 管线部分（读取 Vulkan profile mgfxo 的 SPIR-V + 反射绑定表）：
/// - 每个 Effect Shader → VkShaderModule + DescriptorSetLayout（set0=顶点阶段，set1=像素阶段）
/// - 着色器对 → PipelineLayout（2 个 set，无 push constant）
/// - 绘制时按 (顶点/像素着色器、顶点输入布局、拓扑、混合、光栅状态、目标 RenderPass) 缓存 VkPipeline
/// - 每帧重置的 DescriptorPool + 动态 Uniform 缓冲（常量缓冲槽 0 → binding 0 UNIFORM_BUFFER_DYNAMIC）
/// - 纹理/采样器：binding 32+ 与 mgfx 反射槽位一一对应；未绑定纹理用 1x1 白色占位
/// - 预旋转表面：主帧缓冲先画到逻辑尺寸离屏目标，帧末再旋转合成到交换链（见 CompositeLogicalMain）
/// </summary>
internal sealed unsafe partial class VulkanContext
{
    // ---------------------------------------------------------------- Effect 帧资源

    private const int EffectUniformCapacity = 512 * 1024;
    private const int EffectUniformAlignment = 256; // 常见设备 minUniformBufferOffsetAlignment 上限
    private const int EffectDescriptorPoolMaxSets = 512;
    private const int EffectBindingSlotOffset = 32; // ShaderProfile.Vulkan 中纹理/采样器描述符起始 binding

    private readonly ulong[] _effectPools = new ulong[MaxFramesInFlight];
    private readonly ulong[] _effectUniformBuffers = new ulong[MaxFramesInFlight];
    private readonly ulong[] _effectUniformMemories = new ulong[MaxFramesInFlight];
    private readonly IntPtr[] _effectUniformMapped = new IntPtr[MaxFramesInFlight];

    private ulong _effectVertexStagingBuffer;
    private ulong _effectVertexStagingMemory;
    private IntPtr _effectVertexStagingMapped;
    private int _effectVertexStagingCapacity;

    private ulong _effectIndexStagingBuffer;
    private ulong _effectIndexStagingMemory;
    private IntPtr _effectIndexStagingMapped;
    private int _effectIndexStagingCapacity;

    private readonly List<VkEffectShader> _effectShaders = new();
    private readonly Dictionary<EffectSamplerDesc, ulong> _effectSamplers = new();
    private readonly Dictionary<(VkEffectShader vertex, VkEffectShader pixel), ulong> _effectPipelineLayouts = new();
    private readonly Dictionary<EffectPipelineKey, ulong> _effectPipelines = new();
    private VkTexture? _effectNullTexture;
    private int _effectWarnCount;

    // 预旋转表面的逻辑尺寸主目标（旋转 90/180/270 时启用；帧末旋转合成到交换链）
    private VkRenderTarget? _logicalMainTarget;
    private ulong _targetLoadRenderPass;
    private bool _logicalMainWarned;

    public bool SupportsEffectPipeline => true;

    private struct EffectPreparedDraw
    {
        public int VertexOffset;
        public int IndexOffset;
        public int VertexUniformOffset;
        public int PixelUniformOffset;
    }

    private void WarnEffectThrottled(string message)
    {
        if (_effectWarnCount >= 8)
            return;
        _effectWarnCount++;
        Log.Warn(message);
    }

    // ---------------------------------------------------------------- 着色器资源

    public object? CreateEffectShader(ShaderStage stage, EffectShaderBlob blob)
    {
        if (_disposed)
            return null;
        if (blob == null || blob.Spirv.Length < 20 || (blob.Spirv.Length & 3) != 0)
        {
            WarnEffectThrottled($"Vulkan Effect 着色器创建失败：SPIR-V 数据无效（{blob?.Spirv.Length ?? 0} 字节）");
            return null;
        }

        ulong module = CreateEffectShaderModule(blob.Spirv);
        if (module == 0)
            return null;

        ulong setLayout = 0;
        var bindings = blob.Bindings;
        int bindingCount = bindings.Length;
        if (bindingCount > 0)
        {
            var nativeBindings = stackalloc VkDescriptorSetLayoutBinding[bindingCount];
            for (int i = 0; i < bindingCount; i++)
            {
                nativeBindings[i] = new VkDescriptorSetLayoutBinding
                {
                    binding = bindings[i].Binding,
                    descriptorType = bindings[i].DescriptorType,
                    descriptorCount = Math.Max(1u, bindings[i].DescriptorCount),
                    stageFlags = bindings[i].StageFlags,
                    pImmutableSamplers = IntPtr.Zero,
                };
            }
            var layoutInfo = new VkDescriptorSetLayoutCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_DESCRIPTOR_SET_LAYOUT_CREATE_INFO,
                pNext = IntPtr.Zero,
                flags = 0,
                bindingCount = (uint)bindingCount,
                pBindings = nativeBindings,
            };
            int res = _vk.CreateDescriptorSetLayout(_device, &layoutInfo, IntPtr.Zero, &setLayout);
            if (res != Vk.VK_SUCCESS)
            {
                _vk.DestroyShaderModule(_device, module, IntPtr.Zero);
                WarnEffectThrottled($"Vulkan Effect vkCreateDescriptorSetLayout 失败: {res}");
                return null;
            }
        }
        else
        {
            var layoutInfo = new VkDescriptorSetLayoutCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_DESCRIPTOR_SET_LAYOUT_CREATE_INFO,
                pNext = IntPtr.Zero,
                flags = 0,
                bindingCount = 0,
                pBindings = null,
            };
            int res = _vk.CreateDescriptorSetLayout(_device, &layoutInfo, IntPtr.Zero, &setLayout);
            if (res != Vk.VK_SUCCESS)
            {
                _vk.DestroyShaderModule(_device, module, IntPtr.Zero);
                WarnEffectThrottled($"Vulkan Effect vkCreateDescriptorSetLayout(空) 失败: {res}");
                return null;
            }
        }

        var shader = new VkEffectShader(this, stage, module, setLayout, blob);
        _effectShaders.Add(shader);
        return shader;
    }

    private ulong CreateEffectShaderModule(byte[] spirvBytes)
    {
        var words = new uint[spirvBytes.Length / 4];
        Buffer.BlockCopy(spirvBytes, 0, words, 0, spirvBytes.Length);
        fixed (uint* pCode = words)
        {
            var info = new VkShaderModuleCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_SHADER_MODULE_CREATE_INFO,
                pNext = IntPtr.Zero,
                flags = 0,
                codeSize = (nuint)spirvBytes.Length,
                pCode = pCode,
            };
            ulong module = 0;
            int res = _vk.CreateShaderModule(_device, &info, IntPtr.Zero, &module);
            if (res != Vk.VK_SUCCESS)
            {
                WarnEffectThrottled($"Vulkan Effect vkCreateShaderModule 失败: {res}");
                return 0;
            }
            return module;
        }
    }

    public void DestroyEffectShader(object shader)
    {
        if (_disposed || shader is not VkEffectShader s || s.Destroyed)
            return;
        s.Destroyed = true;
        _effectShaders.Remove(s);

        // 引用该着色器的管线 / PipelineLayout 必须先释放（它们引用 SetLayout）。
        var pipelineKeys = new List<EffectPipelineKey>();
        foreach (var pair in _effectPipelines)
        {
            if (ReferenceEquals(pair.Key.VertexShader, s) || ReferenceEquals(pair.Key.PixelShader, s))
            {
                _vk.DestroyPipeline(_device, pair.Value, IntPtr.Zero);
                pipelineKeys.Add(pair.Key);
            }
        }
        for (int i = 0; i < pipelineKeys.Count; i++)
            _effectPipelines.Remove(pipelineKeys[i]);

        var layoutKeys = new List<(VkEffectShader vertex, VkEffectShader pixel)>();
        foreach (var pair in _effectPipelineLayouts)
        {
            if (ReferenceEquals(pair.Key.vertex, s) || ReferenceEquals(pair.Key.pixel, s))
            {
                _vk.DestroyPipelineLayout(_device, pair.Value, IntPtr.Zero);
                layoutKeys.Add(pair.Key);
            }
        }
        for (int i = 0; i < layoutKeys.Count; i++)
            _effectPipelineLayouts.Remove(layoutKeys[i]);

        // 每帧 DescriptorPool 里可能还有用该 SetLayout 分配的 set：等 GPU 空闲后整池重置释放。
        _vk.DeviceWaitIdle(_device);
        for (int i = 0; i < MaxFramesInFlight; i++)
        {
            if (_effectPools[i] != 0)
                _vk.ResetDescriptorPool(_device, _effectPools[i], 0);
        }

        if (s.Module != 0)
            _vk.DestroyShaderModule(_device, s.Module, IntPtr.Zero);
        if (s.SetLayout != 0)
            _vk.DestroyDescriptorSetLayout(_device, s.SetLayout, IntPtr.Zero);
        s.Module = 0;
        s.SetLayout = 0;
    }

    private ulong GetOrCreateEffectPipelineLayout(VkEffectShader vertexShader, VkEffectShader pixelShader)
    {
        var key = (vertexShader, pixelShader);
        if (_effectPipelineLayouts.TryGetValue(key, out ulong cached))
            return cached;

        var layouts = stackalloc ulong[2];
        layouts[0] = vertexShader.SetLayout;
        layouts[1] = pixelShader.SetLayout;
        var info = new VkPipelineLayoutCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_LAYOUT_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            setLayoutCount = 2,
            pSetLayouts = layouts,
            pushConstantRangeCount = 0,
            pPushConstantRanges = null,
        };
        ulong layout = 0;
        int res = _vk.CreatePipelineLayout(_device, &info, IntPtr.Zero, &layout);
        if (res != Vk.VK_SUCCESS)
        {
            WarnEffectThrottled($"Vulkan Effect vkCreatePipelineLayout 失败: {res}");
            return 0;
        }
        _effectPipelineLayouts[key] = layout;
        return layout;
    }

    // ---------------------------------------------------------------- 管线缓存

    private readonly struct EffectPipelineKey : IEquatable<EffectPipelineKey>
    {
        public readonly VkEffectShader VertexShader;
        public readonly VkEffectShader PixelShader;
        public readonly ulong VertexLayoutHash;
        public readonly byte Topology;
        public readonly ulong BlendHash;
        public readonly ulong RasterHash;
        public readonly bool TargetPass;

        public EffectPipelineKey(VkEffectShader vertexShader, VkEffectShader pixelShader, ulong vertexLayoutHash,
            byte topology, ulong blendHash, ulong rasterHash, bool targetPass)
        {
            VertexShader = vertexShader;
            PixelShader = pixelShader;
            VertexLayoutHash = vertexLayoutHash;
            Topology = topology;
            BlendHash = blendHash;
            RasterHash = rasterHash;
            TargetPass = targetPass;
        }

        public bool Equals(EffectPipelineKey other)
        {
            return ReferenceEquals(VertexShader, other.VertexShader)
                && ReferenceEquals(PixelShader, other.PixelShader)
                && VertexLayoutHash == other.VertexLayoutHash
                && Topology == other.Topology
                && BlendHash == other.BlendHash
                && RasterHash == other.RasterHash
                && TargetPass == other.TargetPass;
        }

        public override bool Equals(object? obj) => obj is EffectPipelineKey other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(VertexShader);
            hash.Add(PixelShader);
            hash.Add(VertexLayoutHash);
            hash.Add(Topology);
            hash.Add(BlendHash);
            hash.Add(RasterHash);
            hash.Add(TargetPass);
            return hash.ToHashCode();
        }
    }

    private static ulong HashBlend(in EffectBlendDesc blend)
    {
        ulong h = 14695981039346656037UL;
        void Mix(ulong v)
        {
            h ^= v;
            h *= 1099511628211UL;
        }
        Mix(blend.SrcColor);
        Mix(blend.DstColor);
        Mix(blend.SrcAlpha);
        Mix(blend.DstAlpha);
        Mix(blend.ColorOp);
        Mix(blend.AlphaOp);
        Mix(blend.ColorWriteMask);
        Mix((ulong)BitConverter.SingleToInt32Bits(blend.FactorR));
        Mix((ulong)BitConverter.SingleToInt32Bits(blend.FactorG));
        Mix((ulong)BitConverter.SingleToInt32Bits(blend.FactorB));
        Mix((ulong)BitConverter.SingleToInt32Bits(blend.FactorA));
        return h;
    }

    private static ulong HashRasterizer(in EffectRasterizerDesc raster)
    {
        ulong h = 14695981039346656037UL;
        void Mix(ulong v)
        {
            h ^= v;
            h *= 1099511628211UL;
        }
        Mix(raster.CullMode);
        Mix(raster.FillMode);
        Mix(raster.DepthBiasEnable ? 1UL : 0UL);
        Mix((ulong)BitConverter.SingleToInt32Bits(raster.DepthBias));
        Mix((ulong)BitConverter.SingleToInt32Bits(raster.SlopeScaleDepthBias));
        return h;
    }

    private ulong GetEffectPipeline(bool targetPass, EffectDrawCall call, VkEffectShader vertexShader, VkEffectShader pixelShader)
    {
        ulong blendHash = HashBlend(call.Blend);
        ulong rasterHash = HashRasterizer(call.Rasterizer);
        var key = new EffectPipelineKey(vertexShader, pixelShader, call.VertexLayout.Hash,
            call.Topology, blendHash, rasterHash, targetPass);
        if (_effectPipelines.TryGetValue(key, out ulong cached))
            return cached;

        ulong renderPass;
        if (targetPass)
        {
            CreateTargetRenderPassIfNeeded();
            renderPass = _targetRenderPass;
        }
        else
        {
            renderPass = _renderPass;
            if (renderPass == 0)
                return 0;
        }

        ulong pipelineLayout = GetOrCreateEffectPipelineLayout(vertexShader, pixelShader);
        if (pipelineLayout == 0)
            return 0;

        ulong pipeline = CreateEffectGraphicsPipeline(renderPass, pipelineLayout, call, vertexShader, pixelShader);
        if (pipeline == 0)
            return 0;
        _effectPipelines[key] = pipeline;
        return pipeline;
    }

    private ulong CreateEffectGraphicsPipeline(ulong renderPass, ulong pipelineLayout, EffectDrawCall call,
        VkEffectShader vertexShader, VkEffectShader pixelShader)
    {
        IntPtr mainName = Marshal.StringToHGlobalAnsi("main");
        try
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new VkPipelineShaderStageCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO,
                stage = Vk.VK_SHADER_STAGE_VERTEX_BIT,
                module = vertexShader.Module,
                pName = mainName,
            };
            stages[1] = new VkPipelineShaderStageCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO,
                stage = Vk.VK_SHADER_STAGE_FRAGMENT_BIT,
                module = pixelShader.Module,
                pName = mainName,
            };

            var layout = call.VertexLayout;
            int bindingCount = layout.Strides.Length;
            int attributeCount = layout.Attributes.Length;
            var bindingDescs = stackalloc VkVertexInputBindingDescription[bindingCount];
            for (int i = 0; i < bindingCount; i++)
            {
                bindingDescs[i] = new VkVertexInputBindingDescription
                {
                    binding = (uint)i,
                    stride = (uint)layout.Strides[i],
                    inputRate = layout.InputRates[i] != 0 ? Vk.VK_VERTEX_INPUT_RATE_INSTANCE : Vk.VK_VERTEX_INPUT_RATE_VERTEX,
                };
            }
            var attributeDescs = stackalloc VkVertexInputAttributeDescription[attributeCount > 0 ? attributeCount : 1];
            for (int i = 0; i < attributeCount; i++)
            {
                var a = layout.Attributes[i];
                attributeDescs[i] = new VkVertexInputAttributeDescription
                {
                    location = (uint)a.Location,
                    binding = (uint)a.Binding,
                    format = (uint)a.Format,
                    offset = (uint)a.Offset,
                };
            }
            var vertexInput = new VkPipelineVertexInputStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_VERTEX_INPUT_STATE_CREATE_INFO,
                vertexBindingDescriptionCount = (uint)bindingCount,
                pVertexBindingDescriptions = bindingDescs,
                vertexAttributeDescriptionCount = (uint)attributeCount,
                pVertexAttributeDescriptions = attributeCount > 0 ? attributeDescs : null,
            };

            var inputAssembly = new VkPipelineInputAssemblyStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_INPUT_ASSEMBLY_STATE_CREATE_INFO,
                topology = (uint)EffectPipelineUtil.ToVkTopology((PrimitiveType)call.Topology),
                primitiveRestartEnable = Vk.VK_FALSE,
            };

            var viewportState = new VkPipelineViewportStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_VIEWPORT_STATE_CREATE_INFO,
                viewportCount = 1,
                pViewports = IntPtr.Zero,
                scissorCount = 1,
                pScissors = IntPtr.Zero,
            };

            var raster = call.Rasterizer;
            uint cullMode = raster.CullMode switch
            {
                (byte)CullMode.CullClockwiseFace => Vk.VK_CULL_MODE_FRONT_BIT,
                (byte)CullMode.CullCounterClockwiseFace => Vk.VK_CULL_MODE_BACK_BIT,
                _ => Vk.VK_CULL_MODE_NONE,
            };
            if (raster.FillMode == (byte)FillMode.WireFrame)
                WarnEffectThrottled("Vulkan Effect：FillMode.WireFrame 需要 device feature fillModeNonSolid（未启用），按 Solid 处理");
            var rasterState = new VkPipelineRasterizationStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_RASTERIZATION_STATE_CREATE_INFO,
                depthClampEnable = Vk.VK_FALSE,
                rasterizerDiscardEnable = Vk.VK_FALSE,
                polygonMode = Vk.VK_POLYGON_MODE_FILL,
                cullMode = cullMode,
                frontFace = Vk.VK_FRONT_FACE_CLOCKWISE,
                depthBiasEnable = raster.DepthBiasEnable ? Vk.VK_TRUE : Vk.VK_FALSE,
                depthBiasConstantFactor = raster.DepthBias * ((1 << 24) - 1),
                depthBiasClamp = 0f,
                depthBiasSlopeFactor = raster.SlopeScaleDepthBias,
                lineWidth = 1f,
            };

            var multisample = new VkPipelineMultisampleStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_MULTISAMPLE_STATE_CREATE_INFO,
                rasterizationSamples = Vk.VK_SAMPLE_COUNT_1_BIT,
                sampleShadingEnable = Vk.VK_FALSE,
            };

            var blend = call.Blend;
            bool blendDisabled = blend.SrcColor == (byte)Blend.One && blend.DstColor == (byte)Blend.Zero
                && blend.SrcAlpha == (byte)Blend.One && blend.DstAlpha == (byte)Blend.Zero;
            var colorBlendAttachment = new VkPipelineColorBlendAttachmentState
            {
                blendEnable = blendDisabled ? Vk.VK_FALSE : Vk.VK_TRUE,
                srcColorBlendFactor = ToVkBlendFactor(blend.SrcColor),
                dstColorBlendFactor = ToVkBlendFactor(blend.DstColor),
                colorBlendOp = ToVkBlendOp(blend.ColorOp),
                srcAlphaBlendFactor = ToVkBlendFactor(blend.SrcAlpha),
                dstAlphaBlendFactor = ToVkBlendFactor(blend.DstAlpha),
                alphaBlendOp = ToVkBlendOp(blend.AlphaOp),
                colorWriteMask = (uint)(blend.ColorWriteMask & 0xF),
            };
            var colorBlend = new VkPipelineColorBlendStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_COLOR_BLEND_STATE_CREATE_INFO,
                logicOpEnable = Vk.VK_FALSE,
                logicOp = Vk.VK_LOGIC_OP_COPY,
                attachmentCount = 1,
                pAttachments = &colorBlendAttachment,
            };

            var dynamicStates = stackalloc uint[3];
            dynamicStates[0] = Vk.VK_DYNAMIC_STATE_VIEWPORT;
            dynamicStates[1] = Vk.VK_DYNAMIC_STATE_SCISSOR;
            dynamicStates[2] = Vk.VK_DYNAMIC_STATE_BLEND_CONSTANTS;
            var dynamicState = new VkPipelineDynamicStateCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_PIPELINE_DYNAMIC_STATE_CREATE_INFO,
                dynamicStateCount = 3,
                pDynamicStates = dynamicStates,
            };

            var pipelineInfo = new VkGraphicsPipelineCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_GRAPHICS_PIPELINE_CREATE_INFO,
                stageCount = 2,
                pStages = stages,
                pVertexInputState = &vertexInput,
                pInputAssemblyState = &inputAssembly,
                pTessellationState = IntPtr.Zero,
                pViewportState = &viewportState,
                pRasterizationState = &rasterState,
                pMultisampleState = &multisample,
                pDepthStencilState = IntPtr.Zero, // 当前主/离屏 RenderPass 均无深度附件
                pColorBlendState = &colorBlend,
                pDynamicState = &dynamicState,
                layout = pipelineLayout,
                renderPass = renderPass,
                subpass = 0,
            };
            ulong pipeline = 0;
            int res = _vk.CreateGraphicsPipelines(_device, 0, 1, &pipelineInfo, IntPtr.Zero, &pipeline);
            if (res != Vk.VK_SUCCESS)
            {
                WarnEffectThrottled($"Vulkan Effect vkCreateGraphicsPipelines 失败: {res}");
                return 0;
            }
            return pipeline;
        }
        finally
        {
            Marshal.FreeHGlobal(mainName);
        }
    }

    private static uint ToVkBlendOp(byte blendFunction)
    {
        return blendFunction switch
        {
            (byte)BlendFunction.Add => Vk.VK_BLEND_OP_ADD,
            (byte)BlendFunction.Subtract => Vk.VK_BLEND_OP_SUBTRACT,
            (byte)BlendFunction.ReverseSubtract => Vk.VK_BLEND_OP_REVERSE_SUBTRACT,
            (byte)BlendFunction.Min => Vk.VK_BLEND_OP_MIN,
            (byte)BlendFunction.Max => Vk.VK_BLEND_OP_MAX,
            _ => Vk.VK_BLEND_OP_ADD,
        };
    }

    // ---------------------------------------------------------------- 采样器 / 空纹理

    private ulong GetOrCreateEffectSampler(in EffectSamplerDesc d)
    {
        if (_effectSamplers.TryGetValue(d, out ulong cached))
            return cached;

        // TextureFilter 枚举：Linear=0, Point=1, Anisotropic=2, LinearMipPoint=3, PointMipLinear=4,
        // MinLinearMagPointMipLinear=5, MinLinearMagPointMipPoint=6, MinPointMagLinearMipLinear=7, MinPointMagLinearMipPoint=8
        bool minLinear, magLinear, mipLinear;
        switch (d.Filter)
        {
            case (byte)TextureFilter.Linear:
            case (byte)TextureFilter.Anisotropic:
            case (byte)TextureFilter.LinearMipPoint:
                minLinear = true; magLinear = true; mipLinear = false; break;
            case (byte)TextureFilter.Point:
                minLinear = false; magLinear = false; mipLinear = false; break;
            case (byte)TextureFilter.PointMipLinear:
                minLinear = false; magLinear = false; mipLinear = true; break;
            case (byte)TextureFilter.MinLinearMagPointMipLinear:
                minLinear = true; magLinear = false; mipLinear = true; break;
            case (byte)TextureFilter.MinLinearMagPointMipPoint:
                minLinear = true; magLinear = false; mipLinear = false; break;
            case (byte)TextureFilter.MinPointMagLinearMipLinear:
                minLinear = false; magLinear = true; mipLinear = true; break;
            case (byte)TextureFilter.MinPointMagLinearMipPoint:
                minLinear = false; magLinear = true; mipLinear = false; break;
            default:
                minLinear = true; magLinear = true; mipLinear = false; break;
        }

        uint addressU = ToVkAddressMode(d.AddressU);
        uint addressV = ToVkAddressMode(d.AddressV);
        uint addressW = ToVkAddressMode(d.AddressW);
        uint borderColor = Vk.VK_BORDER_COLOR_FLOAT_OPAQUE_BLACK;
        if (d.BorderA == 0)
            borderColor = Vk.VK_BORDER_COLOR_FLOAT_TRANSPARENT_BLACK;
        else if (d.BorderR == 255 && d.BorderG == 255 && d.BorderB == 255 && d.BorderA == 255)
            borderColor = Vk.VK_BORDER_COLOR_FLOAT_OPAQUE_WHITE;

        bool anisotropic = d.Filter == (byte)TextureFilter.Anisotropic && d.MaxAnisotropy > 1;
        var info = new VkSamplerCreateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_SAMPLER_CREATE_INFO,
            pNext = IntPtr.Zero,
            flags = 0,
            magFilter = magLinear ? Vk.VK_FILTER_LINEAR : Vk.VK_FILTER_NEAREST,
            minFilter = minLinear ? Vk.VK_FILTER_LINEAR : Vk.VK_FILTER_NEAREST,
            mipmapMode = mipLinear ? Vk.VK_SAMPLER_MIPMAP_MODE_LINEAR : Vk.VK_SAMPLER_MIPMAP_MODE_NEAREST,
            addressModeU = addressU,
            addressModeV = addressV,
            addressModeW = addressW,
            mipLodBias = Math.Clamp(d.MipLodBias, -2f, 2f),
            anisotropyEnable = anisotropic ? Vk.VK_TRUE : Vk.VK_FALSE,
            maxAnisotropy = anisotropic ? Math.Clamp((float)d.MaxAnisotropy, 1f, 16f) : 1f,
            compareEnable = Vk.VK_FALSE,
            compareOp = Vk.VK_COMPARE_OP_ALWAYS,
            minLod = 0f,
            maxLod = 0f, // OHOS 纹理仅 level 0（无 mip）
            borderColor = borderColor,
            unnormalizedCoordinates = Vk.VK_FALSE,
        };
        ulong sampler = 0;
        int res = _vk.CreateSampler(_device, &info, IntPtr.Zero, &sampler);
        if (res != Vk.VK_SUCCESS)
        {
            WarnEffectThrottled($"Vulkan Effect vkCreateSampler 失败: {res}");
            return 0;
        }
        _effectSamplers[d] = sampler;
        return sampler;
    }

    private static uint ToVkAddressMode(byte mode)
    {
        return mode switch
        {
            (byte)TextureAddressMode.Wrap => Vk.VK_SAMPLER_ADDRESS_MODE_REPEAT,
            (byte)TextureAddressMode.Clamp => Vk.VK_SAMPLER_ADDRESS_MODE_CLAMP_TO_EDGE,
            (byte)TextureAddressMode.Mirror => Vk.VK_SAMPLER_ADDRESS_MODE_MIRRORED_REPEAT,
            (byte)TextureAddressMode.Border => Vk.VK_SAMPLER_ADDRESS_MODE_CLAMP_TO_BORDER,
            _ => Vk.VK_SAMPLER_ADDRESS_MODE_REPEAT,
        };
    }

    private ulong GetEffectNullTextureView()
    {
        if (_effectNullTexture == null)
        {
            ReadOnlySpan<byte> white = stackalloc byte[4] { 255, 255, 255, 255 };
            _effectNullTexture = CreateTexture(1, 1, white) as VkTexture;
        }
        return _effectNullTexture?.View ?? 0;
    }

    // ---------------------------------------------------------------- 每帧资源准备与提交

    private void EnsureEffectFrameResources(int frame)
    {
        if (_effectUniformBuffers[frame] == 0)
        {
            CreateHostBuffer(EffectUniformCapacity, Vk.VK_BUFFER_USAGE_UNIFORM_BUFFER_BIT,
                out _effectUniformBuffers[frame], out _effectUniformMemories[frame], out _effectUniformMapped[frame]);
        }
        if (_effectPools[frame] == 0)
        {
            var sizes = stackalloc VkDescriptorPoolSize[4];
            sizes[0] = new VkDescriptorPoolSize { type = Vk.VK_DESCRIPTOR_TYPE_UNIFORM_BUFFER_DYNAMIC, descriptorCount = EffectDescriptorPoolMaxSets };
            sizes[1] = new VkDescriptorPoolSize { type = Vk.VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER, descriptorCount = EffectDescriptorPoolMaxSets * 4 };
            sizes[2] = new VkDescriptorPoolSize { type = Vk.VK_DESCRIPTOR_TYPE_SAMPLED_IMAGE, descriptorCount = EffectDescriptorPoolMaxSets * 2 };
            sizes[3] = new VkDescriptorPoolSize { type = Vk.VK_DESCRIPTOR_TYPE_SAMPLER, descriptorCount = EffectDescriptorPoolMaxSets * 2 };
            var poolInfo = new VkDescriptorPoolCreateInfo
            {
                sType = Vk.VK_STRUCTURE_TYPE_DESCRIPTOR_POOL_CREATE_INFO,
                pNext = IntPtr.Zero,
                flags = 0,
                maxSets = EffectDescriptorPoolMaxSets,
                poolSizeCount = 4,
                pPoolSizes = sizes,
            };
            ulong pool = 0;
            int res = _vk.CreateDescriptorPool(_device, &poolInfo, IntPtr.Zero, &pool);
            if (res != Vk.VK_SUCCESS)
            {
                WarnEffectThrottled($"Vulkan Effect vkCreateDescriptorPool 失败: {res}");
                return;
            }
            _effectPools[frame] = pool;
        }
    }

    private static int AlignUp(int value, int alignment) => (value + alignment - 1) & ~(alignment - 1);

    /// <summary>等待该帧 fence 之后调用：重置本帧描述符池、上传 Effect 顶点/索引/常量缓冲数据，并回填各绘制的偏移。</summary>
    private void PrepareEffectFrame(int frame, IReadOnlyList<EffectDrawCall> effectCalls, out EffectPreparedDraw[] prepared)
    {
        int count = effectCalls.Count;
        prepared = count > 0 ? new EffectPreparedDraw[count] : Array.Empty<EffectPreparedDraw>();
        if (count == 0)
            return;

        EnsureEffectFrameResources(frame);
        if (_effectPools[frame] == 0 || _effectUniformBuffers[frame] == 0)
            return;
        _vk.ResetDescriptorPool(_device, _effectPools[frame], 0);

        // 常量缓冲偏移 0..EffectUniformAlignment 留作“零数据”兜底（未设置 ConstantBuffer 时绑定这段）
        new Span<byte>((void*)_effectUniformMapped[frame], EffectUniformAlignment).Clear();
        int uniformOffset = EffectUniformAlignment;

        int totalVertexBytes = 0;
        int totalIndexBytes = 0;
        for (int i = 0; i < count; i++)
        {
            var call = effectCalls[i];
            totalVertexBytes = AlignUp(totalVertexBytes + Math.Max(1, call.VertexBytes.Length), 16);
            if (call.IndexBytes != null)
                totalIndexBytes = AlignUp(totalIndexBytes + Math.Max(1, call.IndexBytes.Length), 16);
        }
        EnsureEffectStagingBuffers(totalVertexBytes, totalIndexBytes);

        int vertexCursor = 0;
        int indexCursor = 0;
        for (int i = 0; i < count; i++)
        {
            var call = effectCalls[i];
            var p = new EffectPreparedDraw();

            p.VertexOffset = vertexCursor;
            if (call.VertexBytes.Length > 0 && vertexCursor + call.VertexBytes.Length <= _effectVertexStagingCapacity)
            {
                fixed (byte* src = call.VertexBytes)
                    Buffer.MemoryCopy(src, (byte*)_effectVertexStagingMapped + vertexCursor, call.VertexBytes.Length, call.VertexBytes.Length);
            }
            vertexCursor = AlignUp(vertexCursor + Math.Max(1, call.VertexBytes.Length), 16);

            if (call.IndexBytes != null)
            {
                p.IndexOffset = indexCursor;
                if (indexCursor + call.IndexBytes.Length <= _effectIndexStagingCapacity)
                {
                    fixed (byte* src = call.IndexBytes)
                        Buffer.MemoryCopy(src, (byte*)_effectIndexStagingMapped + indexCursor, call.IndexBytes.Length, call.IndexBytes.Length);
                }
                indexCursor = AlignUp(indexCursor + Math.Max(1, call.IndexBytes.Length), 16);
            }

            p.VertexUniformOffset = CopyEffectUniform(frame, call.UniformVertex, ref uniformOffset);
            p.PixelUniformOffset = CopyEffectUniform(frame, call.UniformPixel, ref uniformOffset);
            prepared[i] = p;
        }
    }

    private int CopyEffectUniform(int frame, byte[]? data, ref int uniformOffset)
    {
        if (data == null || data.Length == 0)
            return 0; // 兜底零数据区（偏移 0）
        int aligned = AlignUp(data.Length, 16);
        if (uniformOffset + aligned > EffectUniformCapacity)
            return 0;
        int offset = uniformOffset;
        fixed (byte* src = data)
            Buffer.MemoryCopy(src, (byte*)_effectUniformMapped[frame] + offset, aligned, data.Length);
        uniformOffset = AlignUp(uniformOffset + aligned, EffectUniformAlignment);
        return offset;
    }

    private void EnsureEffectStagingBuffers(int vertexBytes, int indexBytes)
    {
        if (vertexBytes > _effectVertexStagingCapacity)
        {
            if (_effectVertexStagingBuffer != 0)
            {
                _vk.DeviceWaitIdle(_device);
                DestroyDynamicBuffer(ref _effectVertexStagingBuffer, ref _effectVertexStagingMemory, ref _effectVertexStagingMapped);
            }
            int capacity = Math.Max(vertexBytes, 64 * 1024);
            CreateHostBuffer((ulong)capacity, Vk.VK_BUFFER_USAGE_VERTEX_BUFFER_BIT,
                out _effectVertexStagingBuffer, out _effectVertexStagingMemory, out _effectVertexStagingMapped);
            _effectVertexStagingCapacity = capacity;
        }
        if (indexBytes > _effectIndexStagingCapacity)
        {
            if (_effectIndexStagingBuffer != 0)
            {
                _vk.DeviceWaitIdle(_device);
                DestroyDynamicBuffer(ref _effectIndexStagingBuffer, ref _effectIndexStagingMemory, ref _effectIndexStagingMapped);
            }
            int capacity = Math.Max(indexBytes, 64 * 1024);
            CreateHostBuffer((ulong)capacity, Vk.VK_BUFFER_USAGE_INDEX_BUFFER_BIT,
                out _effectIndexStagingBuffer, out _effectIndexStagingMemory, out _effectIndexStagingMapped);
            _effectIndexStagingCapacity = capacity;
        }
    }

    /// <summary>录制一次通用 Effect 绘制：选/建管线、写本帧描述符集、绑常量/纹理/采样器并提交 draw。</summary>
    private void ExecuteEffectDraw(ulong cmd, bool targetPass, EffectDrawCall call, in EffectPreparedDraw prepared,
        ref ulong activePipeline, ref GeometryBinding activeGeometry)
    {
        if (call.VertexShader is not VkEffectShader vertexShader || call.PixelShader is not VkEffectShader pixelShader)
            return;
        if (call.VertexLayout == null)
            return;
        if (call.IndexBytes != null ? call.IndexCount <= 0 : call.VertexCount <= 0)
            return;

        ulong pipeline = GetEffectPipeline(targetPass, call, vertexShader, pixelShader);
        if (pipeline == 0)
            return;
        if (pipeline != activePipeline)
        {
            _vk.CmdBindPipeline(cmd, Vk.VK_PIPELINE_BIND_POINT_GRAPHICS, pipeline);
            activePipeline = pipeline;
        }

        ulong pipelineLayout = GetOrCreateEffectPipelineLayout(vertexShader, pixelShader);
        if (!BindEffectDescriptors(cmd, pipelineLayout, call, vertexShader, pixelShader, prepared))
            return;

        // 混合常量（BlandFactor）动态状态：管线始终声明 BLEND_CONSTANTS 动态状态，这里必须下发
        float* blendConstants = stackalloc float[4];
        blendConstants[0] = call.Blend.FactorR;
        blendConstants[1] = call.Blend.FactorG;
        blendConstants[2] = call.Blend.FactorB;
        blendConstants[3] = call.Blend.FactorA;
        _vk.CmdSetBlendConstants(cmd, blendConstants);

        // 顶点/索引缓冲（Effect 专用帧暂存缓冲）
        ulong vertexBuffer = _effectVertexStagingBuffer;
        ulong vertexOffset = (ulong)(prepared.VertexOffset + call.VertexBufferOffset);
        _vk.CmdBindVertexBuffers(cmd, 0, 1, &vertexBuffer, &vertexOffset);
        if (call.IndexBytes != null)
        {
            _vk.CmdBindIndexBuffer(cmd, _effectIndexStagingBuffer, (ulong)prepared.IndexOffset,
                call.Index32 ? Vk.VK_INDEX_TYPE_UINT32 : 0 /* VK_INDEX_TYPE_UINT16 */);
        }
        activeGeometry = GeometryBinding.Effect;

        if (call.IndexBytes != null)
            _vk.CmdDrawIndexed(cmd, (uint)call.IndexCount, 1, (uint)call.StartIndex, call.BaseVertex, 0);
        else
            _vk.CmdDraw(cmd, (uint)call.VertexCount, 1, (uint)call.VertexStart);
    }

    private bool BindEffectDescriptors(ulong cmd, ulong pipelineLayout, EffectDrawCall call,
        VkEffectShader vertexShader, VkEffectShader pixelShader, in EffectPreparedDraw prepared)
    {
        int frame = _frameIndex;
        ulong pool = _effectPools[frame];
        if (pool == 0)
            return false;

        var setLayouts = stackalloc ulong[2];
        setLayouts[0] = vertexShader.SetLayout;
        setLayouts[1] = pixelShader.SetLayout;
        var allocInfo = new VkDescriptorSetAllocateInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_DESCRIPTOR_SET_ALLOCATE_INFO,
            pNext = IntPtr.Zero,
            descriptorPool = pool,
            descriptorSetCount = 2,
            pSetLayouts = setLayouts,
        };
        var sets = stackalloc ulong[2];
        int res = _vk.AllocateDescriptorSets(_device, &allocInfo, sets);
        if (res != Vk.VK_SUCCESS)
        {
            WarnEffectThrottled($"Vulkan Effect vkAllocateDescriptorSets 失败: {res}（本帧 Effect 绘制过多，已跳过该 draw）");
            return false;
        }

        const int MaxBindingsPerStage = 64;
        var writes = stackalloc VkWriteDescriptorSet[MaxBindingsPerStage * 2];
        var imageInfos = stackalloc VkDescriptorImageInfo[MaxBindingsPerStage * 2];
        var bufferInfos = stackalloc VkDescriptorBufferInfo[2];
        var dynamicOffsets = stackalloc uint[2];
        int writeCount = 0;
        int imageCount = 0;
        int dynamicCount = 0;

        for (int stage = 0; stage < 2; stage++)
        {
            VkEffectShader shader = stage == 0 ? vertexShader : pixelShader;
            var bindings = shader.Bindings;
            for (int i = 0; i < bindings.Length && writeCount < MaxBindingsPerStage * 2; i++)
            {
                var binding = bindings[i];
                if (binding.DescriptorType == Vk.VK_DESCRIPTOR_TYPE_UNIFORM_BUFFER_DYNAMIC)
                {
                    int uniformOffset = stage == 0 ? prepared.VertexUniformOffset : prepared.PixelUniformOffset;
                    byte[]? data = stage == 0 ? call.UniformVertex : call.UniformPixel;
                    int range = data != null && data.Length > 0 ? AlignUp(data.Length, 16) : EffectUniformAlignment;
                    bufferInfos[dynamicCount] = new VkDescriptorBufferInfo
                    {
                        buffer = _effectUniformBuffers[frame],
                        offset = 0,
                        range = (ulong)range,
                    };
                    dynamicOffsets[dynamicCount] = (uint)uniformOffset;
                    writes[writeCount] = new VkWriteDescriptorSet
                    {
                        sType = Vk.VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET,
                        pNext = IntPtr.Zero,
                        dstSet = sets[stage],
                        dstBinding = binding.Binding,
                        dstArrayElement = 0,
                        descriptorCount = 1,
                        descriptorType = binding.DescriptorType,
                        pImageInfo = null,
                        pBufferInfo = (IntPtr)(&bufferInfos[dynamicCount]),
                        pTexelBufferView = IntPtr.Zero,
                    };
                    dynamicCount++;
                    writeCount++;
                    continue;
                }

                if (binding.Binding < EffectBindingSlotOffset)
                {
                    WarnEffectThrottled($"Vulkan Effect 未识别的描述符绑定: binding={binding.Binding} type={binding.DescriptorType}");
                    continue;
                }
                int slot = (int)(binding.Binding - EffectBindingSlotOffset);
                if (slot >= 16)
                    continue;

                ulong sampler = 0;
                ulong imageView = 0;
                uint imageLayout = Vk.VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
                if (binding.DescriptorType == Vk.VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER)
                {
                    imageView = ResolveEffectTextureView(call, stage, slot);
                    if (!call.TryFindSampler(stage, slot, out var samplerDesc))
                        samplerDesc = DefaultEffectSampler;
                    sampler = GetOrCreateEffectSampler(samplerDesc);
                }
                else if (binding.DescriptorType == Vk.VK_DESCRIPTOR_TYPE_SAMPLED_IMAGE)
                {
                    imageView = ResolveEffectTextureView(call, stage, slot);
                }
                else if (binding.DescriptorType == Vk.VK_DESCRIPTOR_TYPE_SAMPLER)
                {
                    if (!call.TryFindSampler(stage, slot, out var samplerDesc))
                        samplerDesc = DefaultEffectSampler;
                    sampler = GetOrCreateEffectSampler(samplerDesc);
                    imageLayout = Vk.VK_IMAGE_LAYOUT_UNDEFINED;
                }
                else
                {
                    WarnEffectThrottled($"Vulkan Effect 不支持的描述符类型: binding={binding.Binding} type={binding.DescriptorType}");
                    continue;
                }

                if (imageView == 0)
                {
                    WarnEffectThrottled($"Vulkan Effect 纹理视图为空（stage={stage} slot={slot}），已跳过该 draw");
                    return false;
                }

                imageInfos[imageCount] = new VkDescriptorImageInfo
                {
                    sampler = sampler,
                    imageView = imageView,
                    imageLayout = imageLayout,
                };
                writes[writeCount] = new VkWriteDescriptorSet
                {
                    sType = Vk.VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET,
                    pNext = IntPtr.Zero,
                    dstSet = sets[stage],
                    dstBinding = binding.Binding,
                    dstArrayElement = 0,
                    descriptorCount = 1,
                    descriptorType = binding.DescriptorType,
                    pImageInfo = &imageInfos[imageCount],
                    pBufferInfo = IntPtr.Zero,
                    pTexelBufferView = IntPtr.Zero,
                };
                imageCount++;
                writeCount++;
            }
        }

        if (writeCount > 0)
            _vk.UpdateDescriptorSets(_device, (uint)writeCount, writes, 0, IntPtr.Zero);

        _vk.CmdBindDescriptorSets(cmd, Vk.VK_PIPELINE_BIND_POINT_GRAPHICS, pipelineLayout, 0, 2, sets,
            (uint)dynamicCount, dynamicCount > 0 ? dynamicOffsets : null);
        return true;
    }

    private static readonly EffectSamplerDesc DefaultEffectSampler = new()
    {
        Filter = (byte)TextureFilter.Linear,
        AddressU = (byte)TextureAddressMode.Wrap,
        AddressV = (byte)TextureAddressMode.Wrap,
        AddressW = (byte)TextureAddressMode.Wrap,
        MaxAnisotropy = 1,
    };

    private ulong ResolveEffectTextureView(EffectDrawCall call, int stage, int slot)
    {
        var texture = call.FindTexture(stage, slot);
        if (texture is VkTexture vkTexture && vkTexture.View != 0)
            return vkTexture.View;
        return GetEffectNullTextureView();
    }

    // ---------------------------------------------------------------- 预旋转表面的逻辑主目标与旋转合成

    /// <summary>非 Identity 表面旋转时创建逻辑尺寸主目标（与交换链资源同生命周期）。</summary>
    private void CreateLogicalMainTargetIfNeeded()
    {
        if (_surfaceTransform == Vk.VK_SURFACE_TRANSFORM_IDENTITY_BIT_KHR)
            return;
        if (_logicalMainTarget != null)
            return;
        if (_width <= 0 || _height <= 0)
            return;
        _logicalMainTarget = CreateRenderTarget(_width, _height) as VkRenderTarget;
    }

    /// <summary>帧末把逻辑主目标按表面旋转贴满交换链（所有主帧缓冲绘制都已完成）。</summary>
    private void CompositeLogicalMain(ulong cmd, uint imageIndex, int quadVertexIndex, int quadIndexIndex)
    {
        if (_logicalMainTarget == null)
            return;

        var clear = default(VkClearValue);
        var renderPassBegin = new VkRenderPassBeginInfo
        {
            sType = Vk.VK_STRUCTURE_TYPE_RENDER_PASS_BEGIN_INFO,
            pNext = IntPtr.Zero,
            renderPass = _renderPass,
            framebuffer = _framebuffers[imageIndex],
            renderArea = new VkRect2D { x = 0, y = 0, width = _extent.width, height = _extent.height },
            clearValueCount = 1,
            pClearValues = &clear,
        };
        _vk.CmdBeginRenderPass(cmd, &renderPassBegin, 1);
        SetPassViewport(cmd, _extent.width, _extent.height);

        var opaqueBlend = new SpriteBlendSetup
        {
            SrcColor = (byte)Blend.One,
            DstColor = (byte)Blend.Zero,
            SrcAlpha = (byte)Blend.One,
            DstAlpha = (byte)Blend.Zero,
        };
        ulong pipeline = GetPipeline(false, opaqueBlend, rtSource: false);
        if (pipeline != 0)
        {
            _vk.CmdBindPipeline(cmd, Vk.VK_PIPELINE_BIND_POINT_GRAPHICS, pipeline);
            ulong set = _logicalMainTarget.DescriptorSetLinear;
            _vk.CmdBindDescriptorSets(cmd, Vk.VK_PIPELINE_BIND_POINT_GRAPHICS, _pipelineLayout, 0, 1, &set, 0, null);

            ulong vertexBuffer = _vertexBuffer;
            ulong vertexOffset = (ulong)quadVertexIndex * 20UL;
            _vk.CmdBindVertexBuffers(cmd, 0, 1, &vertexBuffer, &vertexOffset);
            _vk.CmdBindIndexBuffer(cmd, _indexBuffer, (ulong)quadIndexIndex * sizeof(ushort), 0);
            _vk.CmdDrawIndexed(cmd, 6, 1, 0, 0, 0);
        }
        _vk.CmdEndRenderPass(cmd);
    }

    /// <summary>
    /// 把逻辑主目标按表面旋转写入帧末用于合成到交换链的 4 个顶点 + 6 个索引
    /// （位于 sprite 顶点/索引缓冲的 [vertexBase..]/[indexBase..)，使用局部索引 0..3）。
    /// </summary>
    private void WriteLogicalMainCompositeQuad(int vertexBase, int indexBase)
    {
        float lw = _width;
        float lh = _height;
        float bw = _extent.width;
        float bh = _extent.height;

        var dst = (SpriteVertex*)_vertexMapped + vertexBase;
        Span<(float lx, float ly)> corners = stackalloc (float, float)[4]
        {
            (0f, 0f), (lw, 0f), (lw, lh), (0f, lh),
        };
        for (int i = 0; i < 4; i++)
        {
            float lx = corners[i].lx;
            float ly = corners[i].ly;
            float px, py;
            if ((_surfaceTransform & Vk.VK_SURFACE_TRANSFORM_ROTATE_90_BIT_KHR) != 0)
            {
                px = bw - ly;
                py = lx;
            }
            else if ((_surfaceTransform & Vk.VK_SURFACE_TRANSFORM_ROTATE_180_BIT_KHR) != 0)
            {
                px = bw - lx;
                py = bh - ly;
            }
            else if ((_surfaceTransform & Vk.VK_SURFACE_TRANSFORM_ROTATE_270_BIT_KHR) != 0)
            {
                px = ly;
                py = bh - lx;
            }
            else
            {
                px = lx;
                py = ly;
            }
            dst[i] = new SpriteVertex
            {
                X = px,
                Y = py,
                U = lw > 0 ? lx / lw : 0f,
                V = lh > 0 ? ly / lh : 0f,
                R = 255,
                G = 255,
                B = 255,
                A = 255,
            };
        }

        var idx = (ushort*)_indexMapped + indexBase;
        idx[0] = 0; idx[1] = 1; idx[2] = 2;
        idx[3] = 0; idx[4] = 2; idx[5] = 3;
    }

    // ---------------------------------------------------------------- 释放

    private void DestroyEffectResources()
    {
        if (_device == 0)
            return;

        foreach (var pair in _effectPipelines)
            _vk.DestroyPipeline(_device, pair.Value, IntPtr.Zero);
        _effectPipelines.Clear();

        foreach (var pair in _effectPipelineLayouts)
            _vk.DestroyPipelineLayout(_device, pair.Value, IntPtr.Zero);
        _effectPipelineLayouts.Clear();

        foreach (var sampler in _effectSamplers.Values)
            _vk.DestroySampler(_device, sampler, IntPtr.Zero);
        _effectSamplers.Clear();

        foreach (var shader in _effectShaders)
        {
            if (shader.Module != 0)
                _vk.DestroyShaderModule(_device, shader.Module, IntPtr.Zero);
            if (shader.SetLayout != 0)
                _vk.DestroyDescriptorSetLayout(_device, shader.SetLayout, IntPtr.Zero);
            shader.Module = 0;
            shader.SetLayout = 0;
            shader.Destroyed = true;
        }
        _effectShaders.Clear();

        if (_effectNullTexture != null)
        {
            DestroyTexture(_effectNullTexture);
            _effectNullTexture = null;
        }

        for (int i = 0; i < MaxFramesInFlight; i++)
        {
            if (_effectPools[i] != 0)
            {
                _vk.DestroyDescriptorPool(_device, _effectPools[i], IntPtr.Zero);
                _effectPools[i] = 0;
            }
            if (_effectUniformBuffers[i] != 0)
            {
                DestroyDynamicBuffer(ref _effectUniformBuffers[i], ref _effectUniformMemories[i], ref _effectUniformMapped[i]);
            }
        }

        DestroyDynamicBuffer(ref _effectVertexStagingBuffer, ref _effectVertexStagingMemory, ref _effectVertexStagingMapped);
        DestroyDynamicBuffer(ref _effectIndexStagingBuffer, ref _effectIndexStagingMemory, ref _effectIndexStagingMapped);
        _effectVertexStagingCapacity = 0;
        _effectIndexStagingCapacity = 0;
    }

    /// <summary>交换链重建 / 销毁前调用：主 RenderPass 句柄即将失效，销毁引用它（TargetPass=false）的 Effect 管线。</summary>
    private void DestroyEffectPipelinesForMainRenderPass()
    {
        if (_effectPipelines.Count == 0)
            return;
        var keys = new List<EffectPipelineKey>();
        foreach (var pair in _effectPipelines)
        {
            if (!pair.Key.TargetPass)
            {
                _vk.DestroyPipeline(_device, pair.Value, IntPtr.Zero);
                keys.Add(pair.Key);
            }
        }
        for (int i = 0; i < keys.Count; i++)
            _effectPipelines.Remove(keys[i]);
    }

    private void DestroyLogicalMainTarget()
    {
        if (_logicalMainTarget != null)
        {
            _logicalMainTarget.Dispose();
            _logicalMainTarget = null;
        }
    }

    /// <summary>Vulkan 后端的 Effect 着色器资源：VkShaderModule + 描述符集布局 + 反射绑定表。</summary>
    internal sealed class VkEffectShader
    {
        private readonly VulkanContext _context;

        public ShaderStage Stage { get; }
        public ulong Module;
        public ulong SetLayout;
        public EffectShaderBinding[] Bindings { get; }
        public uint UniformSlots { get; }
        public uint TextureSlots { get; }
        public uint SamplerSlots { get; }
        public bool Destroyed;

        public VkEffectShader(VulkanContext context, ShaderStage stage, ulong module, ulong setLayout, EffectShaderBlob blob)
        {
            _context = context;
            Stage = stage;
            Module = module;
            SetLayout = setLayout;
            Bindings = blob.Bindings;
            UniformSlots = blob.UniformSlots;
            TextureSlots = blob.TextureSlots;
            SamplerSlots = blob.SamplerSlots;
        }

        public void Dispose()
        {
            if (Destroyed)
                return;
            _context.DestroyEffectShader(this);
        }
    }
}
