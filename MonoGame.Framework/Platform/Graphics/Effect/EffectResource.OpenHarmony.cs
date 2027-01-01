// MonoGame - Copyright (C) MonoGame Foundation, Inc
// This file is subject to the terms and conditions defined in
// file 'LICENSE.txt', which is part of this source code package.

namespace Microsoft.Xna.Framework.Graphics
{
    /// <summary>
    /// OpenHarmony 内置 Effect 资源：Vulkan profile MGFX（mgfxc /Profile:Vulkan 产出，内含 SPIR-V + 反射绑定表）。
    /// 与 Shader.OpenHarmony 的 PlatformProfile（80）一致；.fx 源在 Resources 目录，可重新用 mgfxc 生成。
    /// </summary>
    internal partial class EffectResource
    {
        const string AlphaTestEffectName = "Microsoft.Xna.Framework.Platform.Graphics.Effect.Resources.AlphaTestEffect.vk.mgfxo";
        const string BasicEffectName = "Microsoft.Xna.Framework.Platform.Graphics.Effect.Resources.BasicEffect.vk.mgfxo";
        const string DualTextureEffectName = "Microsoft.Xna.Framework.Platform.Graphics.Effect.Resources.DualTextureEffect.vk.mgfxo";
        const string EnvironmentMapEffectName = "Microsoft.Xna.Framework.Platform.Graphics.Effect.Resources.EnvironmentMapEffect.vk.mgfxo";
        const string SkinnedEffectName = "Microsoft.Xna.Framework.Platform.Graphics.Effect.Resources.SkinnedEffect.vk.mgfxo";
        const string SpriteEffectName = "Microsoft.Xna.Framework.Platform.Graphics.Effect.Resources.SpriteEffect.vk.mgfxo";
    }
}
