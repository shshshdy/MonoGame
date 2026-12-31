using System;
using Microsoft.Xna.Framework;
using OpenHarmony.NDK.Bindings.Media_Kit.AVPlayer;
using OpenHarmony.VulkanGame.Platform.OHOS;

namespace Microsoft.Xna.Framework.Media;

/// <summary>
/// 鸿蒙 <see cref="MediaPlayer"/> 平台实现：底层为 NDK OH_AVPlayer（<see cref="OHOSMusicPlayer"/>，
/// fd/URL 源、游戏音频流、循环、音量）。非鸿蒙环境或原生库不可用时退化为逻辑状态模拟。
/// </summary>
public static partial class MediaPlayer
{
    private static OHOSMusicPlayer? s_native;
    private static bool s_nativeUnavailable;

    private static void PlatformInitialize()
    {
    }

    private static bool PlatformGetIsMuted()
    {
        return _isMuted;
    }

    private static void PlatformSetIsMuted(bool muted)
    {
        _isMuted = muted;
        ApplyNativeVolume();
    }

    private static bool PlatformGetIsRepeating()
    {
        return _isRepeating;
    }

    private static void PlatformSetIsRepeating(bool repeating)
    {
        _isRepeating = repeating;
        s_native?.SetLooping(repeating);
    }

    private static bool PlatformGetIsShuffled()
    {
        return _isShuffled;
    }

    private static void PlatformSetIsShuffled(bool shuffled)
    {
        _isShuffled = shuffled;
    }

    private static TimeSpan PlatformGetPlayPosition()
    {
        return s_native?.GetPosition() ?? TimeSpan.Zero;
    }

    private static void PlatformSetPlayPosition(TimeSpan playPosition)
    {
        // OH_AVPlayer 的 seek 尚未接入。
    }

    private static MediaState PlatformGetState()
    {
        if (s_native == null)
            return _state;

        return s_native.NativeState switch
        {
            AVPlayerState.AV_PLAYING => MediaState.Playing,
            AVPlayerState.AV_PAUSED => MediaState.Paused,
            _ => MediaState.Stopped,
        };
    }

    private static float PlatformGetVolume()
    {
        return _volume;
    }

    private static void PlatformSetVolume(float volume)
    {
        _volume = Math.Clamp(volume, 0f, 1f);
        ApplyNativeVolume();
    }

    private static bool PlatformGetGameHasControl()
    {
        return true;
    }

    private static void PlatformPause()
    {
        s_native?.Pause();
    }

    private static void PlatformPlaySong(Song song, TimeSpan? startPosition)
    {
        ArgumentNullException.ThrowIfNull(song);

        if (!TryEnsureNative())
        {
            _state = MediaState.Playing;
            return;
        }

        var source = NormalizeSource(song.FilePath);
        s_native!.SetLooping(IsRepeating);
        s_native.SetVolume(EffectiveVolume());
        s_native.Play(source, song.OHOSUpdateDuration, IsRepeating, EffectiveVolume());
        _state = MediaState.Playing;

        var duration = s_native.GetDuration();
        if (duration > TimeSpan.Zero)
            song.OHOSUpdateDuration(duration);
    }

    private static void PlatformResume()
    {
        s_native?.Resume();
    }

    private static void PlatformStop()
    {
        s_native?.Stop();
    }

    // ================================================================ 供 Song 平台部分复用

    internal static void OHOSPlaySong(Song song, TimeSpan? startPosition)
    {
        PlatformPlaySong(song, startPosition);
    }

    internal static void OHOSResumeSong()
    {
        PlatformResume();
    }

    internal static void OHOSPauseSong()
    {
        PlatformPause();
    }

    internal static void OHOSStopSong()
    {
        PlatformStop();
    }

    private static void ApplyNativeVolume()
    {
        s_native?.SetVolume(EffectiveVolume());
    }

    private static float EffectiveVolume() => _isMuted ? 0f : _volume;

    private static string NormalizeSource(string path)
    {
        if (string.IsNullOrEmpty(path))
            return path;

        if (path.StartsWith("file://", StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.IsFile)
        {
            return uri.LocalPath;
        }

        return path;
    }

    private static bool TryEnsureNative()
    {
        if (s_native != null)
            return true;

        if (s_nativeUnavailable)
            return false;

        try
        {
            s_native = new OHOSMusicPlayer();
            return true;
        }
        catch (Exception ex) when (ex is DllNotFoundException
            or EntryPointNotFoundException
            or BadImageFormatException
            or InvalidOperationException)
        {
            Log.Warn($"OHOS 音频后端不可用（{ex.GetType().Name}），MediaPlayer 使用逻辑模拟：{ex.Message}");
            s_nativeUnavailable = true;
            s_native = null;
            return false;
        }
    }
}
