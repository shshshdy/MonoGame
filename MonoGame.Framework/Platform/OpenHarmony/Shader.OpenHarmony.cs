using System;

namespace Microsoft.Xna.Framework.Graphics;

partial class Shader
{
    private byte[] _bytecode;

    private static int PlatformProfile()
    {
        // 不解析 MGFX/GLSL 字节码；保留 0 表示“未启用着色器编译配置”。
        return 0;
    }

    private void PlatformConstruct(ShaderStage stage, byte[] shaderBytecode)
    {
        _bytecode = shaderBytecode;
    }

    private void PlatformGraphicsDeviceResetting()
    {
        _bytecode = null;
    }

    protected override void Dispose(bool disposing)
    {
        PlatformGraphicsDeviceResetting();
        base.Dispose(disposing);
    }
}
