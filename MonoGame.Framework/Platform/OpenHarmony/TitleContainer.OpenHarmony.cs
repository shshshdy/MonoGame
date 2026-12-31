using System;
using System.IO;

namespace Microsoft.Xna.Framework;

/// <summary>
/// 鸿蒙标题存储区：优先指向 HAP 的 resfile/Assets 目录（打包进去的内容与素材），
/// 否则退回可执行文件目录/当前目录（控制台自检场景）。
/// </summary>
public static partial class TitleContainer
{
    /// <summary>OpenHarmony HAP 中 resfile 的默认安装路径（对应打包的 resources/resfile/Assets）。</summary>
    public const string OHOSResFilePath = "/data/storage/el1/bundle/entry/resources/resfile/Assets";

    static partial void PlatformInit()
    {
        Location = PickLocation();
    }

    private static string PickLocation()
    {
        if (Directory.Exists(OHOSResFilePath))
            return OHOSResFilePath;

        var baseDir = AppContext.BaseDirectory;
        if (!string.IsNullOrEmpty(baseDir) && Directory.Exists(baseDir))
            return baseDir;

        return Directory.GetCurrentDirectory();
    }

    private static Stream PlatformOpenStream(string safeName)
    {
        var absolutePath = Path.Combine(Location, safeName);
        if (File.Exists(absolutePath))
            return File.OpenRead(absolutePath);

        return null;
    }
}
