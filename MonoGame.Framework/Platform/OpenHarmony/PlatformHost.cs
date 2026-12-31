using System;
using Microsoft.Xna.Framework;

namespace OpenHarmony.VulkanGame.Platform;

/// <summary>
/// 平台宿主状态：HarmonyOS 入口在 NAPI 初始化 / XComponent 回调里写入原生窗口指针与窗口尺寸，
/// 平台层（GamePlatform / GraphicsDevice / GameWindow）通过这些静态状态在控制台与鸿蒙真机之间切换。
/// </summary>
internal static class PlatformHost
{
    /// <summary>是否运行在 HarmonyOS（ArkTS NAPI 模块）进程内。</summary>
    public static volatile bool IsHarmony;

    /// <summary>OHNativeWindow*（XComponent OnSurfaceCreated 传入）。</summary>
    public static IntPtr NativeWindow;

    public static int WindowWidth;
    public static int WindowHeight;
    public static bool HasWindowSize => WindowWidth > 0 && WindowHeight > 0;

    /// <summary>由宿主注册的游戏工厂（HarmonyEntry.Register 时注入，鸿蒙入口创建 Game 时使用）。</summary>
    public static Func<Game>? GameFactory;
}
