using System;

namespace Microsoft.Xna.Framework.Input;

public static partial class Mouse
{
    private static IntPtr PlatformGetWindowHandle()
    {
        return PrimaryWindow?.Handle ?? IntPtr.Zero;
    }

    private static void PlatformSetWindowHandle(IntPtr windowHandle)
    {
    }

    private static MouseState PlatformGetState(GameWindow window)
    {
        return window.MouseState;
    }

    private static void PlatformSetPosition(int x, int y)
    {
        if (PrimaryWindow == null)
            return;

        PrimaryWindow.MouseState.X = x;
        PrimaryWindow.MouseState.Y = y;
    }

    private static void PlatformSetCursor(MouseCursor cursor)
    {
        // 鸿蒙 XComponent 目前不提供光标样式切换能力。
    }

    /// <summary>
    /// 平台层写入鼠标按键事件（buttonMask 与 OH_NativeXComponent_MouseEvent.button 位定义一致：
    /// 1=左键、2=右键、4=中键、8/16=侧键），并同步坐标。
    /// </summary>
    internal static void InjectButton(bool down, int buttonMask, int x, int y)
    {
        var window = PrimaryWindow;
        if (window == null)
            return;

        if ((buttonMask & 1) != 0)
            window.MouseState.LeftButton = down ? ButtonState.Pressed : ButtonState.Released;
        if ((buttonMask & 4) != 0)
            window.MouseState.MiddleButton = down ? ButtonState.Pressed : ButtonState.Released;
        if ((buttonMask & 2) != 0)
            window.MouseState.RightButton = down ? ButtonState.Pressed : ButtonState.Released;
        if ((buttonMask & 8) != 0)
            window.MouseState.XButton1 = down ? ButtonState.Pressed : ButtonState.Released;
        if ((buttonMask & 16) != 0)
            window.MouseState.XButton2 = down ? ButtonState.Pressed : ButtonState.Released;

        window.MouseState.X = x;
        window.MouseState.Y = y;
    }

    internal static void InjectMove(int x, int y)
    {
        var window = PrimaryWindow;
        if (window == null)
            return;

        window.MouseState.X = x;
        window.MouseState.Y = y;
    }

    internal static void InjectWheel(int scrollDelta)
    {
        var window = PrimaryWindow;
        if (window == null)
            return;

        window.MouseState.ScrollWheelValue += scrollDelta;
    }

    internal static void Reset()
    {
        var window = PrimaryWindow;
        if (window == null)
            return;

        window.MouseState = default;
    }
}
