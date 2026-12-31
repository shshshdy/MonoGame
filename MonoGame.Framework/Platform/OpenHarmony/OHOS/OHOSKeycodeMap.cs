using Microsoft.Xna.Framework.Input;
using OpenHarmony.NDK.Bindings.Native;

namespace OpenHarmony.VulkanGame.Platform.OHOS;

/// <summary>
/// 鸿蒙 OH_NativeXComponent_KeyCode（外接键盘经 XComponent 按键回调上报）到 XNA <see cref="Keys"/> 的映射。
/// 只映射常用键盘区；未收录的键码返回 <see cref="Keys.None"/>（由 <see cref="Keyboard.InjectKey"/> 忽略）。
/// </summary>
internal static class OHOSKeycodeMap
{
    internal static Keys ToKeys(OH_NativeXComponent_KeyCode code) => code switch
    {
        // 字母
        OH_NativeXComponent_KeyCode.KEY_A => Keys.A,
        OH_NativeXComponent_KeyCode.KEY_B => Keys.B,
        OH_NativeXComponent_KeyCode.KEY_C => Keys.C,
        OH_NativeXComponent_KeyCode.KEY_D => Keys.D,
        OH_NativeXComponent_KeyCode.KEY_E => Keys.E,
        OH_NativeXComponent_KeyCode.KEY_F => Keys.F,
        OH_NativeXComponent_KeyCode.KEY_G => Keys.G,
        OH_NativeXComponent_KeyCode.KEY_H => Keys.H,
        OH_NativeXComponent_KeyCode.KEY_I => Keys.I,
        OH_NativeXComponent_KeyCode.KEY_J => Keys.J,
        OH_NativeXComponent_KeyCode.KEY_K => Keys.K,
        OH_NativeXComponent_KeyCode.KEY_L => Keys.L,
        OH_NativeXComponent_KeyCode.KEY_M => Keys.M,
        OH_NativeXComponent_KeyCode.KEY_N => Keys.N,
        OH_NativeXComponent_KeyCode.KEY_O => Keys.O,
        OH_NativeXComponent_KeyCode.KEY_P => Keys.P,
        OH_NativeXComponent_KeyCode.KEY_Q => Keys.Q,
        OH_NativeXComponent_KeyCode.KEY_R => Keys.R,
        OH_NativeXComponent_KeyCode.KEY_S => Keys.S,
        OH_NativeXComponent_KeyCode.KEY_T => Keys.T,
        OH_NativeXComponent_KeyCode.KEY_U => Keys.U,
        OH_NativeXComponent_KeyCode.KEY_V => Keys.V,
        OH_NativeXComponent_KeyCode.KEY_W => Keys.W,
        OH_NativeXComponent_KeyCode.KEY_X => Keys.X,
        OH_NativeXComponent_KeyCode.KEY_Y => Keys.Y,
        OH_NativeXComponent_KeyCode.KEY_Z => Keys.Z,

        // 主键盘数字
        OH_NativeXComponent_KeyCode.KEY_0 => Keys.D0,
        OH_NativeXComponent_KeyCode.KEY_1 => Keys.D1,
        OH_NativeXComponent_KeyCode.KEY_2 => Keys.D2,
        OH_NativeXComponent_KeyCode.KEY_3 => Keys.D3,
        OH_NativeXComponent_KeyCode.KEY_4 => Keys.D4,
        OH_NativeXComponent_KeyCode.KEY_5 => Keys.D5,
        OH_NativeXComponent_KeyCode.KEY_6 => Keys.D6,
        OH_NativeXComponent_KeyCode.KEY_7 => Keys.D7,
        OH_NativeXComponent_KeyCode.KEY_8 => Keys.D8,
        OH_NativeXComponent_KeyCode.KEY_9 => Keys.D9,

        // 符号
        OH_NativeXComponent_KeyCode.KEY_GRAVE => Keys.OemTilde,
        OH_NativeXComponent_KeyCode.KEY_MINUS => Keys.OemMinus,
        OH_NativeXComponent_KeyCode.KEY_EQUALS => Keys.OemPlus,
        OH_NativeXComponent_KeyCode.KEY_LEFT_BRACKET => Keys.OemOpenBrackets,
        OH_NativeXComponent_KeyCode.KEY_RIGHT_BRACKET => Keys.OemCloseBrackets,
        OH_NativeXComponent_KeyCode.KEY_BACKSLASH => Keys.OemPipe,
        OH_NativeXComponent_KeyCode.KEY_SEMICOLON => Keys.OemSemicolon,
        OH_NativeXComponent_KeyCode.KEY_APOSTROPHE => Keys.OemQuotes,
        OH_NativeXComponent_KeyCode.KEY_SLASH => Keys.OemQuestion,
        OH_NativeXComponent_KeyCode.KEY_COMMA => Keys.OemComma,
        OH_NativeXComponent_KeyCode.KEY_PERIOD => Keys.OemPeriod,

        // 控制与编辑
        OH_NativeXComponent_KeyCode.KEY_ENTER => Keys.Enter,
        OH_NativeXComponent_KeyCode.KEY_TAB => Keys.Tab,
        OH_NativeXComponent_KeyCode.KEY_SPACE => Keys.Space,
        OH_NativeXComponent_KeyCode.KEY_ESCAPE => Keys.Escape,
        OH_NativeXComponent_KeyCode.KEY_DEL => Keys.Back,
        OH_NativeXComponent_KeyCode.KEY_FORWARD_DEL => Keys.Delete,
        OH_NativeXComponent_KeyCode.KEY_INSERT => Keys.Insert,
        OH_NativeXComponent_KeyCode.KEY_MOVE_HOME => Keys.Home,
        OH_NativeXComponent_KeyCode.KEY_MOVE_END => Keys.End,
        OH_NativeXComponent_KeyCode.KEY_PAGE_UP => Keys.PageUp,
        OH_NativeXComponent_KeyCode.KEY_PAGE_DOWN => Keys.PageDown,
        OH_NativeXComponent_KeyCode.KEY_CAPS_LOCK => Keys.CapsLock,
        OH_NativeXComponent_KeyCode.KEY_NUM_LOCK => Keys.NumLock,
        OH_NativeXComponent_KeyCode.KEY_SCROLL_LOCK => Keys.Scroll,
        OH_NativeXComponent_KeyCode.KEY_BREAK => Keys.Pause,
        OH_NativeXComponent_KeyCode.KEY_SYSRQ => Keys.PrintScreen,
        OH_NativeXComponent_KeyCode.KEY_MENU => Keys.Apps,

        // 方向键
        OH_NativeXComponent_KeyCode.KEY_DPAD_UP => Keys.Up,
        OH_NativeXComponent_KeyCode.KEY_DPAD_DOWN => Keys.Down,
        OH_NativeXComponent_KeyCode.KEY_DPAD_LEFT => Keys.Left,
        OH_NativeXComponent_KeyCode.KEY_DPAD_RIGHT => Keys.Right,

        // 修饰键
        OH_NativeXComponent_KeyCode.KEY_SHIFT_LEFT => Keys.LeftShift,
        OH_NativeXComponent_KeyCode.KEY_SHIFT_RIGHT => Keys.RightShift,
        OH_NativeXComponent_KeyCode.KEY_CTRL_LEFT => Keys.LeftControl,
        OH_NativeXComponent_KeyCode.KEY_CTRL_RIGHT => Keys.RightControl,
        OH_NativeXComponent_KeyCode.KEY_ALT_LEFT => Keys.LeftAlt,
        OH_NativeXComponent_KeyCode.KEY_ALT_RIGHT => Keys.RightAlt,
        OH_NativeXComponent_KeyCode.KEY_META_LEFT => Keys.LeftWindows,
        OH_NativeXComponent_KeyCode.KEY_META_RIGHT => Keys.RightWindows,

        // 功能键
        OH_NativeXComponent_KeyCode.KEY_F1 => Keys.F1,
        OH_NativeXComponent_KeyCode.KEY_F2 => Keys.F2,
        OH_NativeXComponent_KeyCode.KEY_F3 => Keys.F3,
        OH_NativeXComponent_KeyCode.KEY_F4 => Keys.F4,
        OH_NativeXComponent_KeyCode.KEY_F5 => Keys.F5,
        OH_NativeXComponent_KeyCode.KEY_F6 => Keys.F6,
        OH_NativeXComponent_KeyCode.KEY_F7 => Keys.F7,
        OH_NativeXComponent_KeyCode.KEY_F8 => Keys.F8,
        OH_NativeXComponent_KeyCode.KEY_F9 => Keys.F9,
        OH_NativeXComponent_KeyCode.KEY_F10 => Keys.F10,
        OH_NativeXComponent_KeyCode.KEY_F11 => Keys.F11,
        OH_NativeXComponent_KeyCode.KEY_F12 => Keys.F12,

        // 小键盘
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_0 => Keys.NumPad0,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_1 => Keys.NumPad1,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_2 => Keys.NumPad2,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_3 => Keys.NumPad3,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_4 => Keys.NumPad4,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_5 => Keys.NumPad5,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_6 => Keys.NumPad6,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_7 => Keys.NumPad7,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_8 => Keys.NumPad8,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_9 => Keys.NumPad9,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_DIVIDE => Keys.Divide,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_MULTIPLY => Keys.Multiply,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_SUBTRACT => Keys.Subtract,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_ADD => Keys.Add,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_DOT => Keys.Decimal,
        OH_NativeXComponent_KeyCode.KEY_NUMPAD_ENTER => Keys.Enter,

        _ => Keys.None,
    };
}
