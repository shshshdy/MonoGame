using System;
using System.IO;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// OpenHarmony 着色器实现：读取 MonoGame 原版 MGFX（mgfxc /Profile:Vulkan 产出的 .mgfxo）。
/// 着色器块 = 反射信息（常量缓冲/纹理/采样槽位掩码、纹理类型、描述符绑定表）+ SPIR-V，
/// 由 <see cref="OpenHarmony.VulkanGame.Vulkan.VulkanContext"/> 直接创建 VkShaderModule / DescriptorSetLayout 并建管线。
/// </summary>
partial class Shader
{
    /// <summary>MGFX 头里的 profile 编号：Vulkan（对应编译器 ShaderProfile.Vulkan，0x50）。</summary>
    private const int VulkanShaderProfile = 80;

    private byte[] _bytecode;
    private EffectShaderBlob? _blob;
    private object? _backendShader;
    private bool _backendShaderFailed;

    /// <summary>
    /// 原版 MonoGame 内置 <see cref="SpriteEffect"/> 使用的着色器：SpriteBatch 默认路径仍走
    /// OHOSBridge 的 CPU 变换 + 专用 sprite 管线（支持离屏目标反预乘等既有行为），不走通用 Effect 管线。
    /// </summary>
    internal bool OHOSIsStockSpriteShader;

    internal EffectShaderBlob? OHOSBlob => _blob;

    /// <summary>常量缓冲槽位掩码（bit0 = $Globals 槽 0）。</summary>
    internal uint OHOSUniformSlots => _blob?.UniformSlots ?? 0;

    private static int PlatformProfile()
    {
        return VulkanShaderProfile;
    }

    private void PlatformConstruct(ShaderStage stage, byte[] shaderBytecode)
    {
        _bytecode = shaderBytecode;
        _blob = ParseVulkanBlob(shaderBytecode);
        if (_blob == null)
        {
            Log.Warn($"OpenHarmony Shader：字节码不是合法的 Vulkan profile MGFX 着色器（stage={stage}, length={shaderBytecode?.Length ?? 0}）；" +
                     "请用 mgfxc /Profile:Vulkan 重新编译 .fx 为 .mgfxo");
        }
    }

    /// <summary>获取后端 Effect 着色器资源（Vulkan 下为 VkEffectShader），首次绘制时惰性创建。</summary>
    internal object? OHOSGetBackendShader()
    {
        if (_backendShader != null)
            return _backendShader;
        if (_backendShaderFailed || _blob == null)
            return null;
        var device = GraphicsDevice;
        if (device?.Backend == null || !device.Backend.SupportsEffectPipeline)
            return null;
        _backendShader = device.Backend.CreateEffectShader(Stage, _blob);
        if (_backendShader == null)
            _backendShaderFailed = true;
        return _backendShader;
    }

    /// <summary>
    /// 解析 Vulkan profile 的 ShaderData 块（布局见 Tools/MonoGame.Effect.Compiler/Effect/ShaderProfile.Vulkan.cs）：
    /// int uniformCount; uint uniformSlots, textureSlots, samplerSlots; uint textureTypes[16];
    /// int bindingCount; { uint binding, descriptorType, descriptorCount, stageFlags; ulong pImmutableSamplers; }[bindingCount];
    /// byte spirv[...]
    /// </summary>
    private static EffectShaderBlob? ParseVulkanBlob(byte[]? bytecode)
    {
        const int HeaderBytes = 4 + 12 + 64 + 4;
        if (bytecode == null || bytecode.Length < HeaderBytes)
            return null;

        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytecode, writable: false));
            int uniformCount = reader.ReadInt32();
            uint uniformSlots = reader.ReadUInt32();
            uint textureSlots = reader.ReadUInt32();
            uint samplerSlots = reader.ReadUInt32();
            var textureTypes = new uint[16];
            for (int i = 0; i < 16; i++)
                textureTypes[i] = reader.ReadUInt32();

            int bindingCount = reader.ReadInt32();
            if (bindingCount < 0 || bindingCount > 64)
                return null;

            var bindings = new EffectShaderBinding[bindingCount];
            for (int i = 0; i < bindingCount; i++)
            {
                bindings[i] = new EffectShaderBinding
                {
                    Binding = reader.ReadUInt32(),
                    DescriptorType = reader.ReadUInt32(),
                    DescriptorCount = reader.ReadUInt32(),
                    StageFlags = reader.ReadUInt32(),
                };
                reader.ReadUInt64(); // pImmutableSamplers：编译期恒为 0
            }

            int position = (int)reader.BaseStream.Position;
            int remaining = bytecode.Length - position;
            if (remaining < 20) // SPIR-V 最少 5 个 word 的头部
                return null;
            var spirv = new byte[remaining];
            Buffer.BlockCopy(bytecode, position, spirv, 0, remaining);

            return new EffectShaderBlob
            {
                UniformCount = uniformCount,
                UniformSlots = uniformSlots,
                TextureSlots = textureSlots,
                SamplerSlots = samplerSlots,
                TextureTypes = textureTypes,
                Bindings = bindings,
                Spirv = spirv,
            };
        }
        catch (EndOfStreamException)
        {
            return null;
        }
    }

    private void PlatformGraphicsDeviceResetting()
    {
        if (_backendShader != null)
        {
            GraphicsDevice?.Backend?.DestroyEffectShader(_backendShader);
            _backendShader = null;
        }
        _backendShaderFailed = false;
        _bytecode = null;
        _blob = null;
    }

    protected override void Dispose(bool disposing)
    {
        PlatformGraphicsDeviceResetting();
        base.Dispose(disposing);
    }
}
