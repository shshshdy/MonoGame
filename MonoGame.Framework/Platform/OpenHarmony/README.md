# MonoGame.Framework.OpenHarmony

MonoGame 的 HarmonyOS（OpenHarmony / OHOS）平台工程：编译 `MonoGame.Framework` 共享核心源码 +
本目录的 C# 平台后端（Vulkan 图形 + XComponent/NDK 平台层），产出包 `MonoGame.Framework.OpenHarmony`。

- 工程文件：`MonoGame.Framework/MonoGame.Framework.OpenHarmony.csproj`
- 解决方案：`MonoGame.Framework.OpenHarmony.sln`
- 平台宏：`OPENHARMONY`、`NO_AUDIO`、`NETSTANDARD`、`STBSHARP_INTERNAL`
- NDK 绑定：`ThirdParty/OpenHarmony.NDK.Bindings`（由 `FantasyGame/3rd/OpenHarmony.NDK.Bindings` 复制入仓）

## 构建

```bash
dotnet build MonoGame.Framework.OpenHarmony.sln
dotnet build MonoGame.Framework/MonoGame.Framework.OpenHarmony.csproj
dotnet pack MonoGame.Framework/MonoGame.Framework.OpenHarmony.csproj -o out
```

## 目录

| 路径 | 说明 |
| --- | --- |
| `Platform/OpenHarmony/OHOS/` | HarmonyOS 入口与 NDK 桥接：`HarmonyEntry`（NAPI/XComponent 回调、前后台/文本输入导出）、`OHOSGameWindow`、`OHOSKeycodeMap`、`OHOSMusicPlayer`（OH_AVPlayer）、`OHOSSoftwareBackend`、`OHOSDeviceInfo` |
| `Platform/OpenHarmony/Vulkan/` | 原 `OpenHarmony.MonoGame` 的 Vulkan 后端：`Vk`、`VkFunctions`、`VulkanContext`（VK_OHOS_surface、SpriteBatch 管线、离屏目标） |
| `Platform/OpenHarmony/Graphics/` | `RenderBackend.cs`（`IGraphicsBackend`/`SpriteVertex`/`SpriteDrawCall` 后端抽象）、`SoftwareRasterizer.cs` |
| `Platform/OpenHarmony/shaders/`、`Shaders.g.cs`、`scripts/gen-shaders.py` | GLSL 源码、编译好的 SPIR-V 与生成的 C# 常量 |
| `Platform/OpenHarmony/*.OpenHarmony.cs` | 共享核心各 partial 类型的平台实现（`GraphicsDevice`/`Texture2D`/`RenderTarget2D`/`VertexBuffer`/`IndexBuffer`/状态对象/`GamePlatform`/`Keyboard`/`Mouse`/`MediaPlayer`/`Song` 等） |
| `Platform/OpenHarmony/scripts/musl-linker.sh` | NativeAOT（linux-musl-arm64）链接器包装脚本 |

旧 `FantasyGame/3rd/OpenHarmony.MonoGame` 中与 MonoGame 同名的自包含 API（`Game`、`GraphicsDevice`、
`SpriteBatch`、`Texture2D`…）已删除，这些类型由 MonoGame 共享核心提供；本目录只保留平台层与后端。

## 当前状态

已接通（可编译、可打包）：

- 工程/解决方案/打包规范与 DesktopGL、Native 等平台一致（`PackageId`、`Directory.Build.props` 输出到
  `Artifacts/MonoGame.Framework/OpenHarmony`）。
- `HarmonyEntry`：NAPI 模块注册、XComponent 表面/触摸/鼠标/按键/帧回调、前后台切换、文本输入导出；
  帧回调调用 `Game.Tick()` 驱动异步循环（`OHOSGamePlatform.DefaultRunBehavior = Asynchronous`）。
- `GamePlatform` / `GameWindow`：窗口尺寸、前后台 `IsActive`、尺寸变化触发 `GraphicsDeviceManager.ApplyChanges`。
- `GraphicsDevice`：后端选择（Vulkan → OHOS NativeWindow 软件回退 → Null）、Clear、Present（提交本帧
  `RenderFrame` 命令流）、Viewport/Scissor、RenderTarget 绑定记录；`GamePlatform.Present()` 转发到
  `GraphicsDevice.Present()`。
- 2D 绘制：`Graphics/OHOSBridge.cs` 桥接核心 `SpriteBatch`（`SpriteEffect` 矩阵取自顶点常量缓冲 0），输出
  `SpriteVertex`/索引/`SpriteDrawCall`/`FrameCommand`；`BlendState` 显式映射到 `VkBlendFactor` 与软件光栅化。
- 纹理/渲染目标/缓冲对象：`Texture2D` 支持 RGBA8（`Color`/`ColorSRgb`）与 `Alpha8` 字形纹理；DXT/S3TC 能力声明
  为 false，由共享 `Texture2DReader` 在加载时解压；`RenderTarget2D` 创建离屏资源；`VertexBuffer`/`IndexBuffer`
  保留 CPU 字节镜像。
- 输入：键盘（OH keycode → XNA `Keys` 映射）、鼠标（坐标/按键/滚轮注入）、触摸（写入核心 `TouchPanel`）。
- 媒体：`MediaPlayer`/`Song` 接到 `OHOSMusicPlayer`（OH_AVPlayer fd/URL 源、循环、音量、时长回填）；
  `SoundEffect`/`SoundEffectInstance` 为静音占位（加载不抛异常、`Play()` 返回 false）。
- `TitleContainer` 优先定位 HAP `resfile/Assets`，无窗口自检回退可执行目录；`ContentTypeReaderManager`
  支持 NativeAOT 下去程序集限定的类型名匹配。
- 手柄、游戏摇杆、MessageBox、KeyboardInput、摄像头、MediaLibrary、Video 使用 MonoGame 自带 `*.Default.cs`
  （未实现/不支持）。

尚未接通/未真机验证（占位，待后续补齐）：

- 真机 Vulkan 路径尚未运行验证；目前通过 `Platformer2D` 的 NativeAOT 无窗口软件光栅化自检验证了内容/绘制/字体/混合。
- 其他绘制入口（`DrawUserPrimitives`、`DrawIndexedPrimitives`、实例化、非 `VertexPositionColorTexture`）仍忽略。
- MGFX 字节码解析、3D 管线、Viewport/Scissor 下发、深度/光栅状态、RenderTarget 完整链路；
  3D/Cube 纹理/渲染目标、遮挡查询抛 `NotSupportedException` 或空实现。
- `TextureCube`/`Texture3D`/视频/音效发声等未实现能力按上表退化。
