using System;
using Microsoft.Xna.Framework.Audio;

namespace Microsoft.Xna.Framework.Media;

/// <summary>
/// 鸿蒙 Song 平台实现：歌曲本身只保存文件名/时长等元数据，实际解码播放由共享的
/// <see cref="MediaPlayer"/>（底层 NDK OH_AVPlayer，见 OpenHarmony/OHOS/OHOSMusicPlayer.cs）负责。
/// </summary>
public sealed partial class Song
{
    private float _ohosVolume = 1.0f;

    private void PlatformInitialize(string fileName)
    {
    }

    private void PlatformDispose(bool disposing)
    {
    }

    internal void OnFinishedPlaying(object sender, EventArgs args)
    {
        MediaPlayer.OnSongFinishedPlaying(sender, args);
    }

    internal void SetEventHandler(FinishedPlayingHandler handler)
    {
    }

    internal void Play(TimeSpan? startPosition)
    {
        MediaPlayer.OHOSPlaySong(this, startPosition);
    }

    private void PlatformPlay()
    {
    }

    internal void Resume()
    {
        MediaPlayer.OHOSResumeSong();
    }

    private void PlatformResume()
    {
    }

    internal void Pause()
    {
        MediaPlayer.OHOSPauseSong();
    }

    internal void Stop()
    {
        MediaPlayer.OHOSStopSong();
    }

    internal float Volume
    {
        get => _ohosVolume;
        set => _ohosVolume = Math.Clamp(value, 0f, 1f);
    }

    internal TimeSpan Position
    {
        get => MediaPlayer.PlayPosition;
        set
        {
        }
    }

    private Album PlatformGetAlbum() => null;

    private Artist PlatformGetArtist() => null;

    private Genre PlatformGetGenre() => null;

    private bool PlatformIsProtected() => false;

    private bool PlatformIsRated() => false;

    private string PlatformGetName() => _name;

    private int PlatformGetPlayCount() => _playCount;

    private int PlatformGetRating() => 0;

    private int PlatformGetTrackNumber() => 0;

    /// <summary>OHOSMusicPlayer Prepare 完成后回填真实时长（只增不减）。</summary>
    internal void OHOSUpdateDuration(TimeSpan duration)
    {
        if (duration > _duration)
            _duration = duration;
    }
}
