using System.Collections.Generic;
using System.IO;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using OpenHarmony.NDK.Bindings;
using OpenHarmony.NDK.Bindings.libc;
using OpenHarmony.NDK.Bindings.Media_Kit.AVPlayer;

namespace OpenHarmony.VulkanGame.Platform.OHOS;

/// <summary>
/// 基于 NDK <c>OH_AVPlayer</c> 的音乐播放器后端。
/// 调用顺序与生命周期参考 Game.Core 的 SoundPlayer：打开 fd、设置 fd 源、
/// 游戏音频流类型、循环与音量、Prepare 后 Play；停止/换歌时关闭旧 fd，释放时 Release。
/// </summary>
internal sealed unsafe class OHOSMusicPlayer : IDisposable
{
    private static OHOSMusicPlayer? s_instance;

    private readonly object _gate = new();
    private OH_AVPlayer* _player;
    private int _fd = -1;
    private bool _loop;
    private float _volume = 0.5f;
    private AVPlayerState _state = AVPlayerState.AV_IDLE;
    private string? _currentSource;
    private Action<TimeSpan>? _durationCallback;
    private bool _disposed;

    public OHOSMusicPlayer()
    {
        _player = OH_AVPlayer.OH_AVPlayer_Create();
        if (_player == null)
        {
            throw new InvalidOperationException("OH_AVPlayer_Create 返回空指针。");
        }

        // 回调委托由静态方法承载，s_instance 保证 GC 不回收，也避免 GCHandle 生命周期问题。
        var error = OH_AVPlayer.OH_AVPlayer_SetOnErrorCallback(_player, &OnErrorCallback, IntPtr.Zero);
        if (error != OH_AVErrCode.AV_ERR_OK)
        {
            Log.Warn($"OH_AVPlayer SetOnErrorCallback 失败：{error}");
        }

        var info = OH_AVPlayer.OH_AVPlayer_SetOnInfoCallback(_player, &OnInfoCallback, IntPtr.Zero);
        if (info != OH_AVErrCode.AV_ERR_OK)
        {
            Log.Warn($"OH_AVPlayer SetOnInfoCallback 失败：{info}");
        }

        s_instance = this;
    }

    /// <summary>当前原生状态（已加锁快照）。</summary>
    public AVPlayerState NativeState
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    /// <summary>打开并播放一首歌曲。本地文件使用 fd 源，网络地址使用 URL 源。</summary>
    public void Play(string source, Action<TimeSpan>? durationCallback, bool loop, float volume)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            SyncStateLocked();

            // 复用时先停止并复位，再关闭上一首的 fd，避免旧源残留与 fd 泄漏。
            if (_state is not (AVPlayerState.AV_IDLE or AVPlayerState.AV_RELEASED))
            {
                TryIgnore(OH_AVPlayer.OH_AVPlayer_Stop(_player));
                TryIgnore(OH_AVPlayer.OH_AVPlayer_Reset(_player));
            }

            CloseFdLocked();

            try
            {
                var isRemote = source.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    || source.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                if (!isRemote)
                {
                    _fd = LibcFile.Open(source, OpenFlags.Read);
                    if (_fd < 0)
                    {
                        var errno = Marshal.GetLastWin32Error();
                        throw new IOException($"无法打开音频文件：{source}（errno={errno}）");
                    }

                    Check(OH_AVPlayer.OH_AVPlayer_SetFDSource(_player, _fd, 0, -1), "SetFDSource");
                }
                else
                {
                    Check(OH_AVPlayer.OH_AVPlayer_SetURLSource(_player, source), "SetURLSource");
                }

                _loop = loop;
                _volume = volume;
                _currentSource = source;
                _durationCallback = durationCallback;

                Check(OH_AVPlayer.OH_AVPlayer_SetLooping(_player, loop ? OH_Bool.True : OH_Bool.False), "SetLooping");
                Check(OH_AVPlayer.OH_AVPlayer_SetVolume(_player, volume, volume), "SetVolume");
                Check(OH_AVPlayer.OH_AVPlayer_SetAudioRendererInfo(_player, OH_AudioStream_Usage.AUDIOSTREAM_USAGE_GAME), "SetAudioRendererInfo");
                Check(OH_AVPlayer.OH_AVPlayer_Prepare(_player), "Prepare");
                Check(OH_AVPlayer.OH_AVPlayer_Play(_player), "Play");

                _state = AVPlayerState.AV_PLAYING;
                TryUpdateDurationLocked();
            }
            catch
            {
                // 源设置/Prepare/Play 失败时回收本次 fd，并把播放器复位，避免下次播放复用残留源。
                CloseFdLocked();
                TryIgnore(OH_AVPlayer.OH_AVPlayer_Reset(_player));
                _state = AVPlayerState.AV_IDLE;
                _currentSource = null;
                _durationCallback = null;
                throw;
            }
        }
    }

    /// <summary>暂停；先按原生实际状态对账（切后台时系统可能已先暂停，影子状态会过期）。</summary>
    public void Pause()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            SyncStateLocked();
            if (_state != AVPlayerState.AV_PLAYING)
            {
                return;
            }

            var error = OH_AVPlayer.OH_AVPlayer_Pause(_player);
            if (error != OH_AVErrCode.AV_ERR_OK)
            {
                Log.Warn($"OH_AVPlayer Pause 失败：{error}");
                SyncStateLocked();
                return;
            }

            _state = AVPlayerState.AV_PAUSED;
        }
    }

    /// <summary>
    /// 续播：暂停/准备态直接 Play；被系统停止或播完（循环曲目异常）时用当前歌曲重新打开播放（从头开始）。
    /// </summary>
    public void Resume()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            SyncStateLocked();
            switch (_state)
            {
                case AVPlayerState.AV_PLAYING:
                    return;
                case AVPlayerState.AV_PAUSED:
                case AVPlayerState.AV_PREPARED:
                {
                    var error = OH_AVPlayer.OH_AVPlayer_Play(_player);
                    if (error != OH_AVErrCode.AV_ERR_OK)
                    {
                        Log.Warn($"OH_AVPlayer Resume 失败：{error}");
                        SyncStateLocked();
                        return;
                    }

                    _state = AVPlayerState.AV_PLAYING;
                    return;
                }
                case AVPlayerState.AV_IDLE:
                case AVPlayerState.AV_STOPPED:
                case AVPlayerState.AV_COMPLETED:
                {
                    var source = _currentSource;
                    if (source != null)
                    {
                        Play(source, _durationCallback, _loop, _volume);
                    }

                    return;
                }
            }
        }
    }

    /// <summary>停止播放，保留 fd 直到下一次 Play 或 Dispose。</summary>
    public void Stop()
    {
        lock (_gate)
        {
            if (_disposed || _state is AVPlayerState.AV_IDLE or AVPlayerState.AV_RELEASED)
            {
                return;
            }

            TryIgnore(OH_AVPlayer.OH_AVPlayer_Stop(_player));
            _state = AVPlayerState.AV_STOPPED;
        }
    }

    /// <summary>设置左右声道音量（0~1）。</summary>
    public void SetVolume(float volume)
    {
        lock (_gate)
        {
            _volume = volume;
            if (!_disposed)
            {
                TryIgnore(OH_AVPlayer.OH_AVPlayer_SetVolume(_player, volume, volume));
            }
        }
    }

    /// <summary>设置是否循环。</summary>
    public void SetLooping(bool loop)
    {
        lock (_gate)
        {
            _loop = loop;
            if (!_disposed)
            {
                TryIgnore(OH_AVPlayer.OH_AVPlayer_SetLooping(_player, loop ? OH_Bool.True : OH_Bool.False));
            }
        }
    }

    /// <summary>当前播放位置（毫秒）。</summary>
    public TimeSpan GetPosition()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return TimeSpan.Zero;
            }

            int ms = 0;
            if (OH_AVPlayer.OH_AVPlayer_GetCurrentTime(_player, &ms) == OH_AVErrCode.AV_ERR_OK && ms >= 0)
            {
                return TimeSpan.FromMilliseconds(ms);
            }

            return TimeSpan.Zero;
        }
    }

    /// <summary>总时长。Prepare 未完成时可能返回 Zero。</summary>
    public TimeSpan GetDuration()
    {
        lock (_gate)
        {
            return _disposed ? TimeSpan.Zero : QueryDurationLocked();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            TryIgnore(OH_AVPlayer.OH_AVPlayer_Stop(_player));
            TryIgnore(OH_AVPlayer.OH_AVPlayer_Release(_player));
            CloseFdLocked();

            if (s_instance == this)
            {
                s_instance = null;
            }
        }
    }

    private TimeSpan QueryDurationLocked()
    {
        int ms = 0;
        if (OH_AVPlayer.OH_AVPlayer_GetDuration(_player, &ms) == OH_AVErrCode.AV_ERR_OK && ms > 0)
        {
            return TimeSpan.FromMilliseconds(ms);
        }

        return TimeSpan.Zero;
    }

    private void TryUpdateDurationLocked()
    {
        var duration = QueryDurationLocked();
        if (duration > TimeSpan.Zero)
        {
            _durationCallback?.Invoke(duration);
        }
    }

    private void CloseFdLocked()
    {
        if (_fd >= 0)
        {
            LibcFile.Close(_fd);
            _fd = -1;
        }
    }

    /// <summary>按原生 OH_AVPlayer 实际状态刷新影子状态（不加锁，调用方需已持有 _gate）。</summary>
    private void SyncStateLocked()
    {
        if (_disposed)
        {
            return;
        }

        AVPlayerState native;
        if (OH_AVPlayer.OH_AVPlayer_GetState(_player, &native) != OH_AVErrCode.AV_ERR_OK)
        {
            return;
        }

        // 循环播放时 EOS/COMPLETED 会被播放器自动续播，不能据此改成停止态。
        if (native == AVPlayerState.AV_COMPLETED && _loop)
        {
            return;
        }

        _state = native;
    }

    private void RefreshStateFromNative()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            SyncStateLocked();
            if (_state is AVPlayerState.AV_PREPARED or AVPlayerState.AV_PLAYING)
            {
                TryUpdateDurationLocked();
            }
        }
    }

    private void OnEos()
    {
        lock (_gate)
        {
            if (_disposed || _loop)
            {
                return;
            }

            _state = AVPlayerState.AV_COMPLETED;
        }
    }

    private static void Check(OH_AVErrCode code, string operation)
    {
        if (code != OH_AVErrCode.AV_ERR_OK)
        {
            throw new InvalidOperationException($"OH_AVPlayer {operation} 失败，错误码 {code}。");
        }
    }

    private static void TryIgnore(OH_AVErrCode code)
    {
        if (code != OH_AVErrCode.AV_ERR_OK)
        {
            Log.Warn($"OH_AVPlayer 忽略非致命错误：{code}");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnErrorCallback(OH_AVPlayer* player, int error, nint msg, void* userData)
    {
        string? message = null;
        if (msg != nint.Zero)
        {
            try
            {
                message = Marshal.PtrToStringAnsi(msg);
            }
            catch
            {
                // 忽略消息字符串读取异常
            }
        }

        Log.Error($"OH_AVPlayer 播放错误 code={error} msg={message}");

        var instance = s_instance;
        if (instance != null)
        {
            lock (instance._gate)
            {
                if (!instance._disposed)
                {
                    instance._state = AVPlayerState.AV_ERROR;
                }
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnInfoCallback(OH_AVPlayer* player, AVPlayerOnInfoType type, OH_AVFormat* body, void* userData)
    {
        var instance = s_instance;
        if (instance == null)
        {
            return;
        }

        switch (type)
        {
            case AVPlayerOnInfoType.AV_INFO_TYPE_EOS:
                instance.OnEos();
                break;
            case AVPlayerOnInfoType.AV_INFO_TYPE_STATE_CHANGE:
            case AVPlayerOnInfoType.AV_INFO_TYPE_INTERRUPT_EVENT:
                // 音频焦点打断（如切后台）后原生状态可能改变，立即对账
                instance.RefreshStateFromNative();
                break;
            case AVPlayerOnInfoType.AV_INFO_TYPE_DURATION_UPDATE:
                lock (instance._gate)
                {
                    instance.TryUpdateDurationLocked();
                }

                break;
        }
    }
}
