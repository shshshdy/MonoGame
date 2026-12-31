# HarmonyOS（OpenHarmony）平台接入说明与能力边界

本仓库在 `OH_3.8.5.1` 分支把原 `FantasyGame/3rd/OpenHarmony.MonoGame` 按 MonoGame 正式平台标准并入：

**编译 MonoGame 共享核心源码 + 平台 partial 后端**，工程与打包规范与 DesktopGL / Native 一致，不推上游。

原 `3rd/OpenHarmony.MonoGame` 中与 MonoGame 同名的自包含 API（`Game`、`GraphicsDevice`、`SpriteBatch`、

`Texture2D` 等）已丢弃，统一由共享核心提供。

## 工程与目录

| 项         | 位置                                                                                                                |
| ---------- | ------------------------------------------------------------------------------------------------------------------- |
| 平台工程   | `MonoGame.Framework/MonoGame.Framework.OpenHarmony.csproj`（`net10.0`，`PackageId=MonoGame.Framework.OpenHarmony`） |
| 解决方案   | `MonoGame.Framework.OpenHarmony.sln`                                                                                |
| 平台实现   | `MonoGame.Framework/Platform/OpenHarmony/`（说明见该目录 `README.md`）                                              |
| NDK 绑定   | `ThirdParty/OpenHarmony.NDK.Bindings/`（自包含副本）                                                                |
| 构建任务   | `build/BuildFrameworksTasks/BuildOpenHarmonyTask.cs`（已挂入 `build/Tasks.cs` 的 `BuildFrameworksTask`）            |
| 条件编译宏 | `OPENHARMONY;XNADESIGNPROVIDED;NETSTANDARD;STBSHARP_INTERNAL;NO_AUDIO`                                              |

共享核心最小改动：`MonoGamePlatform` 新增 `OpenHarmony`；`GameWindow` 的 TextInput/KeyDown/KeyUp 事件条件加

`OPENHARMONY`；`Song.cs` 的类型条件加 `OPENHARMONY`；`ContentTypeReaderManager` 对类型名去掉程序集限定后双 key

注册 / 查找（NativeAOT / 裁剪下 XNB 内容读取）；`build/Tasks.cs` 挂构建任务。

构建 / 打包：

```
dotnet build MonoGame.Framework.OpenHarmony.sln
dotnet pack MonoGame.Framework/MonoGame.Framework.OpenHarmony.csproj -o out
```

当前验证状态：`Build succeeded. 0 Error(s)`，平台目录 0 警告；`dotnet pack` 可产出 nupkg；

`MonoGame.Samples/Platformer2D` 的 `OHOS` 宿主已完成 NativeAOT（linux-musl-arm64）发布，在无窗口软件光栅化

自检中验证了内容加载（XNB / 纹理 / SpriteFont/SoundEffect/Song）、`SpriteBatch` 绘制提交、截图输出；

HAP 可由 DevEco `hvigorw assembleHap` 打包并包含 `libPlatformer2D.OHOS.so` 与内容。**尚未在鸿蒙真机 / 模拟器上**

**做 Vulkan 实机运行验证。**

## 架构分层

```
MonoGame 共享核心（Game / GameWindow / GraphicsDevice / SpriteBatch / Effect / Content / Input / Media …）
        │ partial 实现
MonoGame.Framework/Platform/OpenHarmony/*.OpenHarmony.cs
        │ 内部抽象 IGraphicsBackend（Graphics/RenderBackend.cs）
        ├── Vulkan/VulkanContext.cs        VK_OHOS_surface + C# Vulkan 绑定（SPIR-V 管线）
        ├── OHOS/OHOSSoftwareBackend.cs    OHNativeWindow 缓冲区 + CPU 软件光栅化（无 Vulkan 驱动时回退）
        └── NullGraphicsBackend            无原生窗口时（自检/控制台）仅计数，可开 CPU 软件帧
OHOS/HarmonyEntry.cs：ArkTS NAPI 入口 + XComponent 回调（表面/帧/触摸/鼠标/按键/前后台/文本输入）
Graphics/OHOSBridge.cs：核心 SpriteBatch（SpriteEffect + DrawUserIndexedPrimitives）→ 后端 SpriteDrawCall/FrameCommand
```

后端选择顺序：XComponent `OHNativeWindow*` 存在时先尝试 Vulkan，失败回退 `OHOSSoftwareBackend`，再失败用

`NullGraphicsBackend`。无窗口诊断环境变量：`MONOGAME_OHOS_SOFTWARE_RASTER=1` 打开软件光栅化，

`MONOGAME_OHOS_FRAME_DUMP=<绝对路径.ppm>` 在释放时导出帧。

## 能力边界

图例：✅ 已接通　⚠️ 部分接通 / 占位　❌ 未实现或不支持

### 平台与窗口

| 能力                                                        | 状态 | 说明                                                                        |
| ----------------------------------------------------------- | ---- | --------------------------------------------------------------------------- |
| NAPI 模块注册、`HarmonyEntry` 启动 `game.Run(Asynchronous)` | ✅   | ArkTS 侧加载 NDK 模块后由 XComponent 回调驱动                               |
| XComponent 表面创建 / 变化 / 销毁 → 重建或调整后端          | ✅   | `OnSurfaceCreated/Changed/Destroyed`                                        |
| 帧回调驱动 `Game.Tick()`                                    | ✅   | `OH_NativeXComponent_RegisterOnFrameCallback`                               |
| 前后台切换 → `IsActive`                                     | ✅   | 导出 `onForeground` / `onBackground`                                        |
| 游戏退出 `Exit()`                                           | ✅   | 置 `ExitRequested`，停止后续 Tick                                           |
| 文本输入（IME 激活探测 + 粘贴注入）                         | ✅   | 导出 `isTextInputActive` / `onPasteText`；`GameWindow.TextInput` 等事件可用 |
| 窗口尺寸变化                                                | ✅   | 更新 `OHOSGameWindow.ClientBounds` 并触发 `GraphicsDevice.Present` 尺寸适配 |
| `GamePlatform.Present()` → `GraphicsDevice.Present()`       | ✅   | 覆盖空实现，保证 `Game.EndDraw` 后提交本帧 `RenderFrame`                    |
| 全屏切换 / 窗口标题 / 拖拽调整大小 / 方向设置               | ⚠️   | 空实现（XComponent 尺寸由 ArkTS 布局决定）                                  |
| 多窗口 / 鼠标光标显隐                                       | ⚠️   | 空实现                                                                      |

### 图形（Graphics）

| 能力                                                                                                        | 状态 | 说明                                                                                                                                                                                      |
| ----------------------------------------------------------------------------------------------------------- | ---- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 后端创建 / 销毁、尺寸变化、Clear、Present                                                                   | ✅   | `Present` 调 `backend.RenderFrame` 提交本帧命令流；软件光栅化路径已自检通过                                                                                                               |
| `SpriteBatch` 2D 绘制（核心 `SpriteEffect` 路径）                                                           | ✅   | `OHOSBridge` 桥接 `VertexPositionColorTexture`：从顶点常量缓冲 0 读列主序矩阵变换到像素坐标，生成 `SpriteVertex`/ 索引 /`SpriteDrawCall`/`FrameCommand`；纹理、预乘 alpha、采样、混合可用 |
| 其他绘制入口（`DrawUserPrimitives`、`DrawIndexedPrimitives`、实例化、非 `VertexPositionColorTexture` 顶点） | ❌   | 记录警告并忽略                                                                                                                                                                            |
| `RenderTarget2D` 离屏目标                                                                                   | ⚠️   | 后端可创建离屏目标、软件光栅化支持按目标切换与叠加；Vulkan 路径未在真机验证，作为纹理采样 / 完整混合语义未全部验证                                                                        |
| Viewport / Scissor 下发                                                                                     | ⚠️   | 仅记录状态；`PlatformSetViewport` 等仍为空实现                                                                                                                                            |
| Effect / Shader / ConstantBuffer / SamplerState 管线                                                        | ⚠️   | 仅读取顶点常量缓冲 0 的 `SpriteEffect` 矩阵用于 2D 桥接；不解析 MGFX 字节码；`SamplerState` 点 / 线性过滤用于 2D，其余状态对象不生效                                                      |
| SPIR-V SpriteBatch 着色器                                                                                   | ✅   | 仅保留标准 `sprite.vert` / `sprite.frag` / `sprite_rt.frag`（离屏目标反预乘）；旧 `Grayscale`/`Invert`/预乘变体等自定义 shader 已移除，不解析 MGFX 字节码                                 |
| `Texture2D`：数据存取、`SetData`/`GetData`/`Reload`、创建后端纹理                                           | ✅   | 支持 level 0/slice 0 的 `Color`/`ColorSRgb`（RGBA8）与 `Alpha8`（扩展为白色 RGBA）；mipmap 忽略；资源随 `SetData` 重建并上传                                                              |
| DXT/S3TC 压缩纹理内容                                                                                       | ✅   | `GraphicsCapabilities` 声明 `SupportsDxt1 = false`、`SupportsS3tc = false`，由共享 `Texture2DReader` 在加载时用 `DxtUtil` 解压为 RGBA8（`Dxt3` 字体纹理已验证）                           |
| `BlendState` 混合                                                                                           | ✅   | `SpriteBlendSetup.From` 读取共享 `BlendState`，明确映射 `Blend` 枚举到 `VkBlendFactor` 与软件光栅化混合；深度 / 光栅状态对象尚未生效                                                      |
| `VertexBuffer` / `IndexBuffer`                                                                              | ⚠️   | 仅维护 CPU 字节镜像，未上传 GPU（2D 走 SpriteBatch 的 UserIndexed 桥接）                                                                                                                  |
| `Texture3D` / `TextureCube` / `RenderTarget3D` / `RenderTargetCube`                                         | ❌   | 抛 `NotSupportedException`                                                                                                                                                                |
| `OcclusionQuery`                                                                                            | ❌   | 空实现，总是返回 “已完成且 0 像素”                                                                                                                                                        |
| MSAA                                                                                                        | ❌   | `PlatformGetMaxMultiSampleCount` 恒返回 1                                                                                                                                                 |
| `GraphicsDevice.GetBackBufferData` 读回                                                                     | ❌   | 抛 `NotSupportedException`                                                                                                                                                                |
| `GraphicsCapabilities` 声明                                                                                 | ⚠️   | DXT/S3TC 已收紧为 false；3D、实例化、纹理数组、深度、浮点纹理等仍按 HiDef 口径乐观声明，随后端补齐再收紧                                                                                  |
| 图形配置档                                                                                                  | ✅   | 默认与核心一致（HiDef/Reach 取值由 `GraphicsDevice` 核心管理）                                                                                                                            |

### 输入

| 能力                              | 状态 | 说明                                                                                |
| --------------------------------- | ---- | ----------------------------------------------------------------------------------- |
| 键盘                              | ✅   | `OH_NativeXComponent` KeyEvent → `OHOSKeycodeMap` → XNA `Keys`，写入核心 `Keyboard` |
| 鼠标（移动 / 按键 / 滚轮 / 悬停） | ✅   | XComponent 鼠标回调 → 核心 `Mouse`（`PrimaryWindow.MouseState`）                    |
| 触摸                              | ✅   | 单点 DOWN/MOVE/UP/CANCEL → `TouchPanel`（暂只处理首指，无多点）                     |
| 手柄 / 游戏摇杆                   | ❌   | `GamePad` 恒报告 0 个手柄；`Joystick` 使用核心 `Default` 实现                       |
| 震动                              | ❌   | 恒返回 `false`                                                                      |

### 音频与媒体

| 能力                                                      | 状态 | 说明                                                                                                                                |
| --------------------------------------------------------- | ---- | ----------------------------------------------------------------------------------------------------------------------------------- |
| `MediaPlayer` / `Song` 播放、暂停、停止、进度、音量、循环 | ✅   | 接 `OHOSMusicPlayer`（OH_AVPlayer，fd 源 /http (s) URL 源、游戏音频流参数、循环、音量、时长回填）；原生层不可用时退化为逻辑状态模拟 |
| 音效（`SoundEffect` / `SoundEffectInstance`）             | ⚠️   | 平台静音占位：构造 / 内容加载不抛异常，`MAX_PLAYING_INSTANCES = 0`，`Play()` 返回 `false`，不实际发声                               |
| 视频（`Video` / `VideoPlayer`）                           | ❌   | 使用核心 `Default` 实现（不支持）                                                                                                   |
| `MediaLibrary`                                            | ❌   | 使用核心 `Default` 实现（不支持）                                                                                                   |

### 存储与其他服务

| 能力                                         | 状态 | 说明                                                                                                                                                                                |
| -------------------------------------------- | ---- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `TitleContainer`                             | ✅   | 优先 HAP `resfile/Assets`（`/data/storage/el1/bundle/entry/resources/resfile/Assets`），否则回退 `AppContext.BaseDirectory`/ 当前目录；可经 `TitleContainer.ContentProvider` 重定向 |
| `PlatformInfo`                               | ✅   | `MonoGamePlatform.OpenHarmony`，`GraphicsBackend.Vulkan`                                                                                                                            |
| 传感器（加速度计 / 罗盘）                    | ⚠️   | 仅对象存在，不采集数据                                                                                                                                                              |
| `MessageBox` / `KeyboardInput`（系统对话框） | ❌   | 核心 `Default` 实现（不支持）                                                                                                                                                       |
| 内容管线（ContentPipeline / MGCB）           | ✅   | 使用桌面 MGCB 标准 XNB 产物（`mgcb` 生成）；`TitleContainer` 解析 `Content/...`；NativeAOT 下类型名去程序集限定匹配已修复                                                           |

## 当前主要缺口（下一步）

1. **状态对象补齐**：Viewport/Scissor、深度 / 光栅状态。

2. **音效播放**：接入 OHOS 原生 AVPlayer / 音频流实现真实 `SoundEffect` 播放（当前静音占位）。

3. **3D / 手柄 / 视频 / 系统对话框**：按需补齐；`GraphicsCapabilities` 其余乐观声明随后端补齐收紧。

4. **构建体系**：`BuildOpenHarmonyTask` 目前仅构建工程，尚未接入 `PublishBinaries`/NuGet 发布流水线。
