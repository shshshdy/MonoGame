# MonoGame.Framework.OpenHarmony

MonoGame 的 HarmonyOS（OpenHarmony / OHOS）平台工程：编译 `MonoGame.Framework` 共享核心源码 +
本目录的 C# 平台后端（Vulkan 图形 + XComponent/NDK 平台层），产出 NuGet 包
`shshshdy.MonoGame.Framework.OpenHarmony`。

- 工程文件：`MonoGame.Framework/MonoGame.Framework.OpenHarmony.csproj`
- 解决方案：`MonoGame.Framework.OpenHarmony.sln`
- 平台宏：`OPENHARMONY`、`NO_AUDIO`、`NETSTANDARD`、`STBSHARP_INTERNAL`
- NDK 绑定：`ThirdParty/OpenHarmony.NDK.Bindings`（由 `FantasyGame/3rd/OpenHarmony.NDK.Bindings` 复制入仓）

## 构建与打包

```bash
dotnet build MonoGame.Framework.OpenHarmony.sln
dotnet build MonoGame.Framework/MonoGame.Framework.OpenHarmony.csproj

# Release 打包：必须关闭分析器，规避 OpenHarmony.NDK.Bindings 的 CA1041 告警按错误中断
dotnet pack MonoGame.Framework/MonoGame.Framework.OpenHarmony.csproj -c Release -o out -p:RunAnalyzers=false
```

本地测试包版本：不要用 `-p:Version=`（会污染依赖包版本），应临时修改 `MonoGame.props` 中的
`<Version>`（如 `3.8.3.2-local.3`），打包后还原；产物在 `out/`，客户端通过 `NuGet.config`
的本地源 `local-monogame` 引用（`../MonoGame/out`）。

## 目录

| 路径 | 说明 |
| --- | --- |
| `Platform/OpenHarmony/OHOS/` | HarmonyOS 入口与 NDK 桥接：`HarmonyEntry`（NAPI/XComponent 回调、前后台/文本输入导出）、`OHOSGameWindow`、`OHOSKeycodeMap`、`OHOSMusicPlayer`（OH_AVPlayer）、`OHOSSoftwareBackend`、`OHOSDeviceInfo` |
| `Platform/OpenHarmony/Vulkan/` | Vulkan 后端：`Vk`、`VkFunctions`、`VulkanContext`（VK_OHOS_surface、预旋转交换链、SpriteBatch 管线）、`VulkanContext.Effect.cs`（逻辑主目标合成、Effect 管线/渲染目标绘制） |
| `Platform/OpenHarmony/Graphics/` | `RenderBackend.cs`（`IGraphicsBackend`/`SpriteVertex`/`SpriteDrawCall` 后端抽象）、`SoftwareRasterizer.cs`、`EffectPipeline.cs` / `EffectPipeline.OpenHarmony.cs`（Effect 管线与常量缓冲） |
| `Platform/OpenHarmony/shaders/`、`Shaders.g.cs`、`scripts/gen-shaders.py` | GLSL 源码、编译好的 SPIR-V 与生成的 C# 常量 |
| `Platform/Graphics/Effect/EffectResource.OpenHarmony.cs`、`Platform/Graphics/Effect/Resources/*.vk.mgfxo` | 内嵌的 Vulkan MGFX Effect 资源（SpriteEffect / BasicEffect 等） |
| `Platform/OpenHarmony/*.OpenHarmony.cs` | 共享核心各 partial 类型的平台实现（`GraphicsDevice`/`Texture2D`/`RenderTarget2D`/`VertexBuffer`/`IndexBuffer`/状态对象/`GamePlatform`/`Keyboard`/`Mouse`/`MediaPlayer`/`Song` 等） |
| `Platform/OpenHarmony/scripts/musl-linker.sh` | NativeAOT（linux-musl-arm64）链接器包装脚本 |

旧 `FantasyGame/3rd/OpenHarmony.MonoGame` 中与 MonoGame 同名的自包含 API（`Game`、`GraphicsDevice`、
`SpriteBatch`、`Texture2D`…）已删除，这些类型由 MonoGame 共享核心提供；本目录只保留平台层与后端。

## 当前状态

已接通并在鸿蒙真机（Maleoon 910 · Vulkan 1.2.309，横屏 2720×1260）验证：

- 工程/解决方案/打包规范与 DesktopGL、Native 等平台一致（`PackageId`、`Directory.Build.props` 输出到
  `Artifacts/MonoGame.Framework/OpenHarmony`）；客户端以 `PackageReference` 引用本地 NuGet 包。
- `HarmonyEntry`：NAPI 模块注册、XComponent 表面/触摸/鼠标/按键/帧回调、前后台切换、文本输入导出；
  帧回调调用 `Game.Tick()` 驱动异步循环（`OHOSGamePlatform.DefaultRunBehavior = Asynchronous`）。
- 预旋转与尺寸同步：交换链按窗口逻辑方向计算 `logical` 尺寸（`ROTATE_90/270` 时缓冲 `extent` 为交换后的
  自然方向，冷启动窗口仍是面板竖向尺寸时也按横向逻辑处理）；`GraphicsDevice.PlatformSetup` / `PlatformPresent`
  把后端逻辑宽高同步回 `PresentationParameters` / `Viewport` / `ScissorRectangle` 并触发 `PresentationChanged`、
  `OnDeviceReset`；`GamePlatform.OnWindowResize` 走 `PreferredBackBufferWidth/Height` + `ApplyChanges()`。
  主画面先画到逻辑尺寸离屏目标，再按表面变换合成到交换链缓冲。
- `GraphicsDevice`：后端选择（Vulkan → OHOS NativeWindow 软件回退 → Null）、Clear、Present（提交本帧
  `RenderFrame` 命令流）、Viewport/Scissor、RenderTarget 绑定；`GamePlatform.Present()` 转发到
  `GraphicsDevice.Present()`。
- Shader / Effect：`SupportsShaders = true`，`Effect` 通过 `new Effect(_device, compiled)` 加载内嵌
  `*.vk.mgfxo` 并解析常量缓冲（含 `MatrixTransform`）；`SupportsRenderTarget = true`，`RenderTarget2D`
  创建离屏资源并可被 SpriteBatch/Effect 采样回读（预乘 alpha 混合状态已对齐）。
- 2D 绘制：`Graphics/OHOSBridge.cs` 桥接核心 `SpriteBatch`（`SpriteEffect` 矩阵取自顶点常量缓冲 0），输出
  `SpriteVertex`/索引/`SpriteDrawCall`/`FrameCommand`；`BlendState` 显式映射到 `VkBlendFactor` 与软件光栅化。
- 纹理/渲染目标/缓冲对象：`Texture2D` 支持 RGBA8（`Color`/`ColorSRgb`）与 `Alpha8` 字形纹理；DXT/S3TC 能力声明
  为 false，由共享 `Texture2DReader` 在加载时解压；`VertexBuffer`/`IndexBuffer` 保留 CPU 字节镜像。
- 输入：键盘（OH keycode → XNA `Keys` 映射）、鼠标（坐标/按键/滚轮注入）、触摸（写入核心 `TouchPanel`）。
- 媒体：`MediaPlayer`/`Song` 接到 `OHOSMusicPlayer`（OH_AVPlayer fd/URL 源、循环、音量、时长回填）；
  `SoundEffect`/`SoundEffectInstance` 为静音占位（加载不抛异常、`Play()` 返回 false）。
- `TitleContainer` 优先定位 HAP `resfile/Assets`，无窗口自检回退可执行目录；`ContentTypeReaderManager`
  支持 NativeAOT 下去程序集限定的类型名匹配。
- 日志统一走 `OHOSLog`（tag `VkGame`），真机可用 `hdc shell "hilog -x -T VkGame"` 过滤；交换链尺寸、
  GraphicsDevice 逻辑尺寸修正、`[Display]` 缩放与留边均有日志。
- 手柄、游戏摇杆、MessageBox、KeyboardInput、摄像头、MediaLibrary、Video 使用 MonoGame 自带 `*.Default.cs`
  （未实现/不支持）。

尚未接通/未覆盖：

- 无窗口自检可通过环境变量 `MONOGAME_OHOS_SOFTWARE_RASTER=1` 走 Null 后端 CPU 软件光栅化。
- 其他绘制入口（`DrawUserPrimitives`、`DrawIndexedPrimitives`、实例化、非 `VertexPositionColorTexture`）仍忽略。
- 3D 管线、深度/光栅状态、`TextureCube`/`Texture3D`/视频/音效发声等未实现能力按上表退化；
  遮挡查询抛 `NotSupportedException` 或空实现。
