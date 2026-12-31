using System;
using Microsoft.Xna.Framework;

namespace OpenHarmony.VulkanGame.Platform.OHOS;

/// <summary>
/// 鸿蒙窗口实现：对应 ArkTS 侧 XComponent，<see cref="Handle"/> 即 OHNativeWindow*（由 OnSurfaceCreated 传入）。
/// </summary>
internal sealed class OHOSGameWindow : GameWindow
{
    private Rectangle _bounds;
    private Point _position;

    public OHOSGameWindow(int width, int height)
    {
        _bounds = new Rectangle(0, 0, Math.Max(1, width), Math.Max(1, height));
    }

    public override bool AllowUserResizing { get; set; }

    public override Rectangle ClientBounds => _bounds;

    public override Point Position
    {
        get => _position;
        set => _position = value;
    }

    public override DisplayOrientation CurrentOrientation => DisplayOrientation.Default;

    public override IntPtr Handle => PlatformHost.NativeWindow;

    public override string ScreenDeviceName => "HarmonyOS XComponent";

    public override void BeginScreenDeviceChange(bool willBeFullScreen)
    {
    }

    public override void EndScreenDeviceChange(string screenDeviceName, int clientWidth, int clientHeight)
    {
        UpdateClientBounds(clientWidth, clientHeight);
    }

    protected internal override void SetSupportedOrientations(DisplayOrientation orientations)
    {
    }

    protected override void SetTitle(string title)
    {
    }

    internal void UpdateClientBounds(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (_bounds.Width == width && _bounds.Height == height)
            return;
        _bounds.Width = width;
        _bounds.Height = height;
        OnClientSizeChanged();
    }
}
