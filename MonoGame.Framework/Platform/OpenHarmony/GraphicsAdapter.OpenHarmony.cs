using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Microsoft.Xna.Framework.Graphics;

partial class GraphicsAdapter
{
    /// <summary>
    /// 鸿蒙只有一块逻辑显示适配器：尺寸取 XComponent 表面尺寸（<see cref="OpenHarmony.VulkanGame.Platform.PlatformHost"/>），
    /// 设备名 / VendorId 等在 Vulkan 设备创建后由 <see cref="GraphicsDevice"/> 侧回填。
    /// </summary>
    private static void PlatformInitializeAdapters(out ReadOnlyCollection<GraphicsAdapter> adapters)
    {
        var host = OpenHarmony.VulkanGame.Platform.PlatformHost.WindowWidth;
        var height = OpenHarmony.VulkanGame.Platform.PlatformHost.WindowHeight;
        if (host <= 0 || height <= 0)
        {
            host = 800;
            height = 480;
        }

        var adapter = new GraphicsAdapter
        {
            DeviceName = "OpenHarmony",
            Description = "OpenHarmony Vulkan",
            IsDefaultAdapter = true,
        };
        var mode = new DisplayMode(host, height, SurfaceFormat.Color);
        adapter._currentDisplayMode = mode;
        adapter._supportedDisplayModes = new DisplayModeCollection(new List<DisplayMode> { mode });

        adapters = new ReadOnlyCollection<GraphicsAdapter>(new[] { adapter });
    }

    private bool PlatformIsProfileSupported(GraphicsProfile graphicsProfile)
    {
        return true;
    }

    /// <summary>Vulkan 设备创建成功后由 GraphicsDevice 回填真实设备信息。</summary>
    internal void PlatformSetVulkanInfo(string deviceName, string description, int vendorId, int deviceId)
    {
        DeviceName = deviceName ?? DeviceName;
        Description = description ?? Description;
        VendorId = vendorId;
        DeviceId = deviceId;
    }
}
