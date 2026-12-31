using System.Collections.Generic;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using OpenHarmony.NDK.Bindings.Native;

namespace OpenHarmony.VulkanGame.Platform.OHOS;

/// <summary>
/// HarmonyOS 平台入口（OpenHarmony.NDK.Bindings）。
/// <list type="bullet">
/// <item><c>Register</c>：由宿主程序集导出的 <c>RegisterEntryModule</c> 调用，登记游戏工厂并注册 NAPI 模块 "entry"
/// （由 ArkTS <c>XComponent(libraryname="entry")</c> 加载 libentry.so 后 dlopen 宿主库触发）</item>
/// <item><c>Init</c>：解包 <c>__NATIVE_XCOMPONENT_OBJ__</c>，注册 XComponent 表面/触摸/鼠标回调</item>
/// <item><c>OnSurfaceCreated</c>：拿到 OHNativeWindow*，用宿主登记的游戏工厂创建 Game + Vulkan 设备并注册帧回调</item>
/// <item><c>OnFrame</c>：驱动 <see cref="Game.Tick"/>（Update → Draw → Present）</item>
/// </list>
/// </summary>
public static unsafe class HarmonyEntry
{
    private static IntPtr s_moduleNamePtr;
    private static napi_module s_module;
    private static bool s_moduleRegistered;
    private static OH_NativeXComponent_Callback* s_componentCallback;
    private static OH_NativeXComponent_MouseEvent_Callback* s_mouseCallback;
    private static OH_NativeXComponent* s_component;
    private static Game? s_game;
    private static bool s_frameCallbackRegistered;
    private static bool s_insideCallback;
    private static long s_frameCounter;

    /// <summary>最近一次由 ArkTS <c>onForeground</c> / <c>onBackground</c> 注入的应用前后台状态（默认前台）。</summary>
    private static volatile bool s_isForeground = true;

    /// <summary>当前 XComponent 的 OHNativeWindow*（表面销毁后为 <see cref="IntPtr.Zero"/>）。</summary>
    public static IntPtr NativeWindow => PlatformHost.NativeWindow;

    /// <summary>宿主可设置：供 ArkTS 侧轮询当前是否有文本输入框获得焦点（用于显示安全粘贴按钮）。</summary>
    public static Func<bool>? TextInputActiveProbe { get; set; }

    /// <summary>宿主可设置：ArkTS PasteButton 临时授权读到剪贴板文本后回调到 C#。</summary>
    public static Action<string>? ExternalPasteHandler { get; set; }

    /// <summary>
    /// 登记游戏工厂并注册 NAPI 模块 "entry"。
    /// 宿主程序集（如 Client.OHOS）导出 <c>RegisterEntryModule</c>，在此传入自己的 <see cref="Game"/> 工厂。
    /// </summary>
    public static void Register(Func<Game> gameFactory)
    {
        PlatformHost.GameFactory = gameFactory;
        try
        {
            if (s_moduleNamePtr == IntPtr.Zero)
                s_moduleNamePtr = Marshal.StringToHGlobalAnsi("entry");

            // napi_module 必须是静态生命周期：Node-API 会保存该结构指针，后续按 modname 查找注册函数
            fixed (napi_module* module = &s_module)
            {
                module->nm_version = 1;
                module->nm_flags = 0;
                module->nm_filename = null;
                module->nm_modname = (sbyte*)s_moduleNamePtr;
                module->nm_priv = null;
                module->napi_addon_register_func = &Init;
                if (!s_moduleRegistered)
                {
                    node_api.napi_module_register(module);
                    s_moduleRegistered = true;
                }
            }
            Log.Info("Register: NAPI 模块 \"entry\" 已注册");
        }
        catch (Exception ex)
        {
            Log.Error($"Register 异常: {ex}");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static napi_value Init(napi_env env, napi_value exports)
    {
        try
        {
            PlatformHost.IsHarmony = true;
            // 该模块可能先被 ArkTS import 加载（exports 里还没有 XComponent 对象），再被 XComponent 加载；
            // 因此必须先导出文本输入 / 应用前后台桥接函数，再做 XComponent 回调注册。
            RegisterTextInputExports(env, exports);
            RegisterLifecycleExports(env, exports);

            IntPtr namePtr = Marshal.StringToHGlobalAnsi("__NATIVE_XCOMPONENT_OBJ__");
            try
            {
                napi_value exportInstance = default;
                if (node_api.napi_get_named_property(env, exports, (sbyte*)namePtr, &exportInstance) != napi_status.napi_ok)
                {
                    Log.Warn("exports 中没有 __NATIVE_XCOMPONENT_OBJ__（需要由 ArkTS XComponent 以 libraryname 加载本模块）");
                    return exports;
                }

                OH_NativeXComponent* nativeXComponent = null;
                if (node_api.napi_unwrap(env, exportInstance, (void**)&nativeXComponent) != napi_status.napi_ok || nativeXComponent == null)
                {
                    Log.Warn("napi_unwrap 获取 OH_NativeXComponent 失败");
                    return exports;
                }

                if (s_componentCallback == null)
                    s_componentCallback = (OH_NativeXComponent_Callback*)NativeMemory.AllocZeroed((nuint)sizeof(OH_NativeXComponent_Callback));
                s_componentCallback->OnSurfaceCreated = &OnSurfaceCreated;
                s_componentCallback->OnSurfaceChanged = &OnSurfaceChanged;
                s_componentCallback->OnSurfaceDestroyed = &OnSurfaceDestroyed;
                s_componentCallback->DispatchTouchEvent = &DispatchTouchEvent;
                int regCb = Ace.OH_NativeXComponent_RegisterCallback(nativeXComponent, s_componentCallback);
                if (regCb != 0)
                    Log.Error($"OH_NativeXComponent_RegisterCallback 失败: {regCb}");

                if (s_mouseCallback == null)
                    s_mouseCallback = (OH_NativeXComponent_MouseEvent_Callback*)NativeMemory.AllocZeroed((nuint)sizeof(OH_NativeXComponent_MouseEvent_Callback));
                s_mouseCallback->DispatchMouseEvent = &DispatchMouseEvent;
                s_mouseCallback->DispatchHoverEvent = &DispatchHoverEvent;
                Ace.OH_NativeXComponent_RegisterMouseEventCallback(nativeXComponent, s_mouseCallback);
                int keyCb = Ace.OH_NativeXComponent_RegisterKeyEventCallback(nativeXComponent, &DispatchKeyEvent);
                if (keyCb != 0)
                    Log.Error($"OH_NativeXComponent_RegisterKeyEventCallback 失败: {keyCb}");
                Log.Info($"HarmonyOS XComponent 回调已注册 (component=0x{(ulong)nativeXComponent:X}, ret={regCb}, keyRet={keyCb})");
            }
            finally
            {
                Marshal.FreeHGlobal(namePtr);
            }
        }
        catch (Exception ex)
        {
            Log.Error($"Init 异常: {ex}");
        }
        return exports;
    }

    private static unsafe void RegisterTextInputExports(napi_env env, napi_value exports)
    {
        ExportFunction(env, exports, "isTextInputActive", &JsIsTextInputActive);
        ExportFunction(env, exports, "onPasteText", &JsOnPasteText);
    }

    private static unsafe void RegisterLifecycleExports(napi_env env, napi_value exports)
    {
        ExportFunction(env, exports, "onForeground", &JsOnForeground);
        ExportFunction(env, exports, "onBackground", &JsOnBackground);
    }

    /// <summary>
    /// ArkTS <c>UIAbility.onForeground</c> 注入入口：记录前台状态并通知当前 <see cref="Game"/>
    /// （<c>IsActive = true</c>，触发 <see cref="Game.Activated"/> / <see cref="Game.OnActivated"/>）。
    /// Game 尚未创建时只记录状态，创建后由 <see cref="OnSurfaceCreated"/> 补齐。
    /// </summary>
    public static void OnForeground()
    {
        s_isForeground = true;
        var game = s_game;
        Log.Info($"onForeground 注入（game={(game != null ? "已创建" : "未创建")}）");
        if (game == null)
            return;
        try
        {
            (game.Platform as OHOSGamePlatform)?.SetActive(true);
        }
        catch (Exception ex)
        {
            Log.Error($"onForeground 异常: {ex}");
        }
    }

    /// <summary>
    /// ArkTS <c>UIAbility.onBackground</c> 注入入口：记录后台状态并通知当前 <see cref="Game"/>
    /// （<c>IsActive = false</c>，触发 <see cref="Game.Deactivated"/> / <see cref="Game.OnDeactivated"/>）。
    /// </summary>
    public static void OnBackground()
    {
        s_isForeground = false;
        var game = s_game;
        Log.Info($"onBackground 注入（game={(game != null ? "已创建" : "未创建")}）");
        if (game == null)
            return;
        try
        {
            (game.Platform as OHOSGamePlatform)?.SetActive(false);
        }
        catch (Exception ex)
        {
            Log.Error($"onBackground 异常: {ex}");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static napi_value JsOnForeground(napi_env env, napi_callback_info info)
    {
        OnForeground();
        napi_value undefined = default;
        node_api.napi_get_undefined(env, &undefined);
        return undefined;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static napi_value JsOnBackground(napi_env env, napi_callback_info info)
    {
        OnBackground();
        napi_value undefined = default;
        node_api.napi_get_undefined(env, &undefined);
        return undefined;
    }

    private static unsafe void ExportFunction(napi_env env, napi_value exports, string name,
        delegate* unmanaged[Cdecl]<napi_env, napi_callback_info, napi_value> callback)
    {
        var bytes = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* namePtr = bytes)
        {
            napi_value fn = default;
            if (node_api.napi_create_function(env, (sbyte*)namePtr, (ulong)(bytes.Length - 1), callback, null, &fn) !=
                napi_status.napi_ok)
                return;
            node_api.napi_set_named_property(env, exports, (sbyte*)namePtr, fn);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static napi_value JsIsTextInputActive(napi_env env, napi_callback_info info)
    {
        napi_value result = default;
        bool active = false;
        try
        {
            active = TextInputActiveProbe?.Invoke() == true;
        }
        catch
        {
        }

        node_api.napi_get_boolean(env, active, &result);
        return result;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static napi_value JsOnPasteText(napi_env env, napi_callback_info info)
    {
        try
        {
            ulong argc = 1;
            napi_value* argv = stackalloc napi_value[1];
            if (node_api.napi_get_cb_info(env, info, &argc, argv, null, null) == napi_status.napi_ok && argc >= 1)
            {
                ulong length = 0;
                if (node_api.napi_get_value_string_utf8(env, argv[0], null, 0, &length) == napi_status.napi_ok)
                {
                    var buffer = (sbyte*)Marshal.AllocHGlobal((int)length + 1);
                    try
                    {
                        ulong copied = 0;
                        if (node_api.napi_get_value_string_utf8(env, argv[0], buffer, length + 1, &copied) ==
                            napi_status.napi_ok)
                        {
                            var text = Marshal.PtrToStringUTF8((IntPtr)buffer);
                            if (!string.IsNullOrEmpty(text)) ExternalPasteHandler?.Invoke(text);
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal((IntPtr)buffer);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error($"onPasteText 异常: {ex}");
        }

        napi_value undefined = default;
        node_api.napi_get_undefined(env, &undefined);
        return undefined;
    }

    // ================================================================ XComponent 表面回调

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void OnSurfaceCreated(OH_NativeXComponent* component, void* window)
    {
        if (s_insideCallback)
        {
            Log.Warn("OnSurfaceCreated 重入，忽略");
            return;
        }
        s_insideCallback = true;
        try
        {
            if (component == null || window == null)
            {
                Log.Error("OnSurfaceCreated 参数为空");
                return;
            }

            s_component = component;
            ulong width = 0, height = 0;
            Ace.OH_NativeXComponent_GetXComponentSize(component, window, &width, &height);
            int w = (int)Math.Max(1, (long)width);
            int h = (int)Math.Max(1, (long)height);

            PlatformHost.IsHarmony = true;
            PlatformHost.NativeWindow = (IntPtr)window;
            PlatformHost.WindowWidth = w;
            PlatformHost.WindowHeight = h;
            ResetTouch();
            Mouse.Reset();
            Keyboard.Reset();
            Log.Info($"OnSurfaceCreated: window=0x{(ulong)window:X}, size={w}x{h}");

            if (!s_frameCallbackRegistered || s_component != component)
            {
                int regResult = Ace.OH_NativeXComponent_RegisterOnFrameCallback(component, &OnFrame);
                s_frameCallbackRegistered = regResult == 0;
                if (!s_frameCallbackRegistered)
                    Log.Error($"OH_NativeXComponent_RegisterOnFrameCallback 失败: {regResult}");
            }
            DisposeGame();

            var factory = PlatformHost.GameFactory;
            if (factory == null)
            {
                Log.Error("OnSurfaceCreated: 未登记游戏工厂（宿主需导出 RegisterEntryModule 并调用 HarmonyEntry.Register）");
                return;
            }
            var game = factory();
            s_game = game;
            (game.Window as OHOSGameWindow)?.UpdateClientBounds(w, h);
            // Game 尚未创建期间收到的 onBackground（例如启动即被切到后台）在这里补齐，避免后台仍按活跃态跑
            if (!s_isForeground)
                (game.Platform as OHOSGamePlatform)?.SetActive(false);
            game.Run(GameRunBehavior.Asynchronous);
            Log.Info("Game 初始化完成，等待帧回调");
        }
        catch (Exception ex)
        {
            Log.Error($"OnSurfaceCreated 异常: {ex}");
            DisposeGame();
        }
        finally
        {
            s_insideCallback = false;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void OnSurfaceChanged(OH_NativeXComponent* component, void* window)
    {
        try
        {
            var game = s_game;
            if (game == null || component == null || window == null)
                return;
            ulong width = 0, height = 0;
            Ace.OH_NativeXComponent_GetXComponentSize(component, window, &width, &height);
            int w = (int)Math.Max(1, (long)width);
            int h = (int)Math.Max(1, (long)height);
            PlatformHost.WindowWidth = w;
            PlatformHost.WindowHeight = h;
            (game.Window as OHOSGameWindow)?.UpdateClientBounds(w, h);
            (game.Platform as OHOSGamePlatform)?.OnWindowResize(w, h);
            Log.Info($"OnSurfaceChanged: size={w}x{h}");
        }
        catch (Exception ex)
        {
            Log.Error($"OnSurfaceChanged 异常: {ex}");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void OnSurfaceDestroyed(OH_NativeXComponent* component, void* window)
    {
        try
        {
            Log.Info("OnSurfaceDestroyed");
            DisposeGame();
            PlatformHost.NativeWindow = IntPtr.Zero;
            ResetTouch();
            Mouse.Reset();
            Keyboard.Reset();
        }
        catch (Exception ex)
        {
            Log.Error($"OnSurfaceDestroyed 异常: {ex}");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void OnFrame(OH_NativeXComponent* component, ulong timestamp, ulong targetTimestamp)
    {
        if (s_insideCallback)
            return;
        s_insideCallback = true;
        try
        {
            var game = s_game;
            if (game == null)
                return;
            if (OHOSGamePlatform.ExitRequested)
            {
                DisposeGame();
                return;
            }

            game.Tick();
            s_frameCounter++;
            if (s_frameCounter == 1 || s_frameCounter % 600 == 0)
                Log.Info($"OnFrame: 第 {s_frameCounter} 帧");
        }
        catch (Exception ex)
        {
            Log.Error($"OnFrame 异常: {ex}");
            DisposeGame();
        }
        finally
        {
            s_insideCallback = false;
        }
    }

    // ================================================================ 输入回调

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void DispatchTouchEvent(OH_NativeXComponent* component, void* window)
    {
        try
        {
            if (component == null || window == null)
                return;
            OH_NativeXComponent_TouchEvent touchEvent = default;
            int res = Ace.OH_NativeXComponent_GetTouchEvent(component, window, &touchEvent);
            if (res != (int)OH_NATIVEXCOMPONENT_RESULT.SUCCESS)
                return;

            uint pointCount = touchEvent.numPoints;
            if (pointCount > 10)
                pointCount = 10;
            for (uint i = 0; i < pointCount; i++)
            {
                var point = touchEvent.touchPoints[(int)i];
                var state = point.type switch
                {
                    OH_NativeXComponent_TouchEventType.OH_NATIVEXCOMPONENT_DOWN => TouchLocationState.Pressed,
                    OH_NativeXComponent_TouchEventType.OH_NATIVEXCOMPONENT_MOVE => TouchLocationState.Moved,
                    OH_NativeXComponent_TouchEventType.OH_NATIVEXCOMPONENT_UP => TouchLocationState.Released,
                    OH_NativeXComponent_TouchEventType.OH_NATIVEXCOMPONENT_CANCEL => TouchLocationState.Released,
                    _ => TouchLocationState.Invalid,
                };
                if (state != TouchLocationState.Invalid)
                    TouchPanel.AddEvent((int)point.id, state, new Vector2(point.x, point.y));
            }
        }
        catch (Exception ex)
        {
            Log.Error($"DispatchTouchEvent 异常: {ex.Message}");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void DispatchMouseEvent(OH_NativeXComponent* component, void* window)
    {
        try
        {
            if (component == null || window == null)
                return;
            OH_NativeXComponent_MouseEvent mouseEvent = default;
            if (Ace.OH_NativeXComponent_GetMouseEvent(component, window, &mouseEvent) != (int)OH_NATIVEXCOMPONENT_RESULT.SUCCESS)
                return;
            int x = (int)mouseEvent.x;
            int y = (int)mouseEvent.y;
            switch (mouseEvent.action)
            {
                case OH_NativeXComponent_MouseEventAction.OH_NATIVEXCOMPONENT_MOUSE_PRESS:
                    Mouse.InjectButton(true, (int)mouseEvent.button, x, y);
                    break;
                case OH_NativeXComponent_MouseEventAction.OH_NATIVEXCOMPONENT_MOUSE_RELEASE:
                    Mouse.InjectButton(false, (int)mouseEvent.button, x, y);
                    break;
                case OH_NativeXComponent_MouseEventAction.OH_NATIVEXCOMPONENT_MOUSE_MOVE:
                    Mouse.InjectMove(x, y);
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Error($"DispatchMouseEvent 异常: {ex.Message}");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void DispatchHoverEvent(OH_NativeXComponent* component, [MarshalAs(UnmanagedType.U1)] bool isHover)
    {
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    public static void DispatchKeyEvent(OH_NativeXComponent* component, void* window)
    {
        try
        {
            if (component == null)
                return;
            OH_NativeXComponent_KeyEvent* keyEvent = null;
            if (Ace.OH_NativeXComponent_GetKeyEvent(component, &keyEvent) != (int)OH_NATIVEXCOMPONENT_RESULT.SUCCESS || keyEvent == null)
                return;
            OH_NativeXComponent_KeyCode code = OH_NativeXComponent_KeyCode.KEY_UNKNOWN;
            OH_NativeXComponent_KeyAction action = OH_NativeXComponent_KeyAction.OH_NATIVEXCOMPONENT_KEY_ACTION_UNKNOWN;
            if (Ace.OH_NativeXComponent_GetKeyEventCode(keyEvent, &code) != (int)OH_NATIVEXCOMPONENT_RESULT.SUCCESS)
                return;
            if (Ace.OH_NativeXComponent_GetKeyEventAction(keyEvent, &action) != (int)OH_NATIVEXCOMPONENT_RESULT.SUCCESS)
                return;
            if (action == OH_NativeXComponent_KeyAction.OH_NATIVEXCOMPONENT_KEY_ACTION_DOWN)
                Keyboard.InjectKey(OHOSKeycodeMap.ToKeys(code), true);
            else if (action == OH_NativeXComponent_KeyAction.OH_NATIVEXCOMPONENT_KEY_ACTION_UP)
                Keyboard.InjectKey(OHOSKeycodeMap.ToKeys(code), false);
        }
        catch (Exception ex)
        {
            Log.Error($"DispatchKeyEvent 异常：{ex.Message}");
        }
    }

    // ================================================================ 内部

    /// <summary>清空共享核心 TouchPanel 的触摸状态（Surface 创建/销毁时调用）。</summary>
    private static void ResetTouch()
    {
        TouchPanel.PrimaryWindow?.TouchPanelState?.ReleaseAllTouches();
    }


    private static void DisposeGame()
    {
        var game = s_game;
        s_game = null;
        if (game == null)
            return;
        try
        {
            Log.Info($"释放 Game（共 {s_frameCounter} 帧）");
            game.Dispose();
        }
        catch (Exception ex)
        {
            Log.Error($"释放 Game 异常: {ex.Message}");
        }
    }
}