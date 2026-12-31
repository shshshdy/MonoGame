using System;
using System.Collections.Generic;

namespace Microsoft.Xna.Framework.Input;

public static partial class Keyboard
{
    private static readonly object s_gate = new object();
    private static readonly List<Keys> s_keys = new List<Keys>(32);

    private static KeyboardState PlatformGetState()
    {
        lock (s_gate)
        {
            var capsLock = s_keys.Contains(Keys.CapsLock);
            var numLock = s_keys.Contains(Keys.NumLock);
            return new KeyboardState(new List<Keys>(s_keys), capsLock, numLock);
        }
    }

    /// <summary>
    /// 平台层写入按键（XComponent 按键回调 → <see cref="OpenHarmony.VulkanGame.Platform.OHOS.HarmonyEntry"/> 映射后的 XNA Keys）。
    /// </summary>
    internal static void InjectKey(Keys key, bool down)
    {
        if (key == Keys.None)
            return;

        lock (s_gate)
        {
            if (down)
            {
                if (!s_keys.Contains(key))
                    s_keys.Add(key);
            }
            else
            {
                s_keys.Remove(key);
            }
        }
    }

    internal static void Reset()
    {
        lock (s_gate)
        {
            s_keys.Clear();
        }
    }
}
