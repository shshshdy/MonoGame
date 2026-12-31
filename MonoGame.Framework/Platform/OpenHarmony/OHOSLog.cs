using System;
using System.Runtime.InteropServices;

namespace Microsoft.Xna.Framework;

/// <summary>
/// 日志输出：控制台 + HarmonyOS hilog（直接 P/Invoke libhilog_ndk.z.so 的 OH_LOG_Print，真机可在 hilog 中按 tag "VkGame" 过滤）。
/// </summary>
internal static partial class Log
{
    private const string Tag = "VkGame";
    // hilog 域：高 5 位为日志类型，低 20 位为业务域，0x3200 为应用自定义域（0xD001100 超出范围会被丢弃）
    private const uint Domain = 0x3200;

    private const int LogApp = 0;
    private const int LevelInfo = 4;
    private const int LevelWarn = 5;
    private const int LevelError = 6;

    [LibraryImport("libhilog_ndk.z.so", EntryPoint = "OH_LOG_Print", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int OH_LOG_Print(int type, int level, uint domain, string tag, string format, string message);

    public static void Info(string message) => Write(LevelInfo, "INFO", message);
    public static void Warn(string message) => Write(LevelWarn, "WARN", message);
    public static void Error(string message) => Write(LevelError, "ERROR", message);

    private static void Write(int level, string label, string message)
    {
        try
        {
            Console.WriteLine($"[{Tag}][{label}] {message}");
        }
        catch
        {
            // 真机进程 stdout 不可用时忽略
        }

        if (!OpenHarmony.VulkanGame.Platform.PlatformHost.IsHarmony)
            return;

        try
        {
            OH_LOG_Print(LogApp, level, Domain, Tag, "%{public}s", message);
        }
        catch
        {
            // hilog 不可用时忽略
        }
    }
}
