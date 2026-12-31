using System;
using System.Runtime.InteropServices;
using OpenHarmony.NDK.Bindings.Native;

namespace OpenHarmony.VulkanGame.Platform.OHOS;

/// <summary>
/// 鸿蒙设备信息查询（deviceinfo.h，libdeviceinfo_ndk.z.so）。
/// 非 OHOS 环境（桌面自检/控制台）或调用失败时返回空串 / false。
/// </summary>
public static class OHOSDeviceInfo
{
    /// <summary>
    /// 设备类型字符串：如 "phone" / "tablet" / "2in1" / "car" / "tv" / "default"（无法识别）。
    /// </summary>
    public static string DeviceType
    {
        get
        {
            try
            {
                unsafe
                {
                    var p = DeviceInfo.OH_GetDeviceType();
                    return p != null ? Marshal.PtrToStringUTF8((IntPtr)p) ?? string.Empty : string.Empty;
                }
            }
            catch
            {
                return string.Empty;
            }
        }
    }

    /// <summary>是否手机设备（设备类型为 "phone"）。</summary>
    public static bool IsPhone => DeviceType == "phone";
}
