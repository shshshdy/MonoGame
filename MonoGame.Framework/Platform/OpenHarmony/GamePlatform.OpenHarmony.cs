using System;
using System.Threading;
using Microsoft.Xna.Framework.Graphics;

namespace Microsoft.Xna.Framework;

partial class GamePlatform
{
    internal static GamePlatform PlatformCreate(Game game) => new OHOSGamePlatform(game);
}

/// <summary>
/// HarmonyOS 平台循环：不阻塞在 <c>RunLoop</c> 中，Update/Draw 由 ArkTS XComponent 的
/// 帧回调 <c>OnFrame</c>（<see cref="OpenHarmony.VulkanGame.Platform.OHOS.HarmonyEntry"/>）逐帧调用
/// <see cref="Game.Tick"/> 驱动；输入事件也由 XComponent 回调写入 <see cref="Microsoft.Xna.Framework.Input"/>。
/// </summary>
internal sealed class OHOSGamePlatform : GamePlatform
{
    private readonly OpenHarmony.VulkanGame.Platform.OHOS.OHOSGameWindow _window;
    private int _isExiting;

    /// <summary>应用请求退出（Game.Exit() / ArkTS 销毁）后置位，OnFrame 据此停止驱动并释放 Game。</summary>
    internal static volatile bool ExitRequested;

    internal static OHOSGamePlatform? Current;

    public OHOSGamePlatform(Game game) : base(game)
    {
        Current = this;
        ExitRequested = false;

        var width = OpenHarmony.VulkanGame.Platform.PlatformHost.WindowWidth;
        var height = OpenHarmony.VulkanGame.Platform.PlatformHost.WindowHeight;
        if (width <= 0 || height <= 0)
        {
            width = GraphicsDeviceManager.DefaultBackBufferWidth;
            height = GraphicsDeviceManager.DefaultBackBufferHeight;
        }

        _window = new OpenHarmony.VulkanGame.Platform.OHOS.OHOSGameWindow(width, height);
        Window = _window;

        Microsoft.Xna.Framework.Input.Mouse.WindowHandle = _window.Handle;

        IsActive = true;
    }

    public override GameRunBehavior DefaultRunBehavior => GameRunBehavior.Asynchronous;

    public override void Exit()
    {
        ExitRequested = true;
        Interlocked.Increment(ref _isExiting);
        // 异步帧驱动模式下由 HarmonyEntry.OnFrame 检测 ExitRequested 后释放 Game。
    }

    public override void RunLoop()
    {
        while (!ExitRequested)
        {
            Game.Tick();
            Threading.Run();
        }
    }

    public override void StartRunLoop()
    {
        // 帧循环由 XComponent OnFrame 驱动（见 HarmonyEntry.OnFrame），这里不另起线程。
    }

    public override bool BeforeUpdate(GameTime gameTime) => true;

    public override bool BeforeDraw(GameTime gameTime) => true;

    /// <summary>
    /// 核心 <c>Game.EndDraw()</c> → <c>Platform.Present()</c>；基类 GamePlatform.Present 为空实现，
    /// 这里转发给 GraphicsDevice.Present() 才会触发 PlatformPresent() 提交本帧的 backend.RenderFrame。
    /// </summary>
    public override void Present()
    {
        Game.GraphicsDevice?.Present();
    }

    public override void EnterFullScreen()
    {
    }

    public override void ExitFullScreen()
    {
    }

    public override void BeginScreenDeviceChange(bool willBeFullScreen)
    {
    }

    public override void EndScreenDeviceChange(string screenDeviceName, int clientWidth, int clientHeight)
    {
        _window.UpdateClientBounds(clientWidth, clientHeight);
    }

    internal override void OnPresentationChanged(PresentationParameters pp)
    {
        _window.UpdateClientBounds(pp.BackBufferWidth, pp.BackBufferHeight);
    }

    protected override void OnIsMouseVisibleChanged()
    {
    }

    /// <summary>XComponent 尺寸变化：更新窗口尺寸并触发 GraphicsDeviceManager 按新后备缓冲尺寸重建。</summary>
    internal void OnWindowResize(int width, int height)
    {
        OpenHarmony.VulkanGame.Platform.PlatformHost.WindowWidth = width;
        OpenHarmony.VulkanGame.Platform.PlatformHost.WindowHeight = height;
        _window.UpdateClientBounds(width, height);

        var manager = Game.graphicsDeviceManager;
        if (manager == null || Game.GraphicsDevice == null)
            return;

        // 走 GraphicsDeviceManager 的正式流程：改 PreferredBackBuffer 才会置 _shouldApplyChanges，
        // ApplyChanges() 才会真正 Reset 设备并让后端重建交换链（此前直接改 pp 再 ApplyChanges 会被直接 return 掉）。
        if (manager.PreferredBackBufferWidth != width || manager.PreferredBackBufferHeight != height)
        {
            manager.PreferredBackBufferWidth = width;
            manager.PreferredBackBufferHeight = height;
            manager.ApplyChanges();
        }
    }

    /// <summary>前后台切换（ArkTS onForeground / onBackground）。</summary>
    internal void SetActive(bool active)
    {
        if (IsActive == active)
            return;

        IsActive = active;
    }

    protected override void Dispose(bool disposing)
    {
        if (Current == this)
            Current = null;
        base.Dispose(disposing);
    }
}
