using System;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>
/// 常量缓冲在共享核心 Effect 管线上使用；当前鸿蒙后端还没有把 ConstantBuffer 数据接到 Vulkan push constant /
/// uniform buffer（Effect 管线未上钩），这里仅保留 CPU 侧生命周期与状态，不做 GPU 上传。
/// </summary>
internal partial class ConstantBuffer
{
    /// <summary>核心 ConstantBuffer 的 CPU 缓冲（EffectParameter 打包后的字节，供 OpenHarmony 绘制桥读取）。</summary>
    internal ReadOnlySpan<byte> OHOSRawData => _buffer;

    private void PlatformInitialize()
    {
    }

    private void PlatformClear()
    {
    }

    internal void PlatformApply(GraphicsDevice device, ShaderStage stage, int slot)
    {
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
    }
}
