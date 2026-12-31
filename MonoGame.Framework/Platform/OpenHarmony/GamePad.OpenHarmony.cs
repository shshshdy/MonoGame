using System;

namespace Microsoft.Xna.Framework.Input;

/// <summary>手柄：鸿蒙版当前不接手柄输入，始终报告 0 个手柄。</summary>
static partial class GamePad
{
    private static int PlatformGetMaxNumberOfGamePads() => 0;

    private static GamePadCapabilities PlatformGetCapabilities(int index) => new GamePadCapabilities { IsConnected = false };

    private static GamePadState PlatformGetState(int index, GamePadDeadZone leftDeadZoneMode, GamePadDeadZone rightDeadZoneMode) => new GamePadState();

    private static bool PlatformSetVibration(int index, float leftMotor, float rightMotor, float leftTrigger, float rightTrigger) => false;
}
