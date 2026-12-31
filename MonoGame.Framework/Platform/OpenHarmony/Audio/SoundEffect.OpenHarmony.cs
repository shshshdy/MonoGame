using System;
using System.IO;

namespace Microsoft.Xna.Framework.Audio
{
    /// <summary>
    /// OpenHarmony 音效平台实现：当前没有短音效播放后端，按静音处理。
    /// 构造/内容加载不抛异常；MAX_PLAYING_INSTANCES = 0 使 SoundEffect.Play() 直接返回 false，
    /// 不会创建播放实例（游戏逻辑可正常运行）。
    /// </summary>
    public sealed partial class SoundEffect : IDisposable
    {
        internal const int MAX_PLAYING_INSTANCES = 0;

        private void PlatformLoadAudioStream(Stream stream, out TimeSpan duration)
        {
            // WAV 流：跳过 RIFF 头估算时长（或返回 0）
            duration = TimeSpan.Zero;
        }

        private void PlatformInitializePcm(byte[] buffer, int offset, int count, int sampleBits, int sampleRate, AudioChannels channels, int loopStart, int loopLength)
        {
        }

        private void PlatformInitializeIeeeFloat(byte[] buffer, int offset, int count, int sampleRate, AudioChannels channels, int loopStart, int loopLength)
        {
        }

        private void PlatformInitializeAdpcm(byte[] buffer, int offset, int count, int sampleRate, AudioChannels channels, int blockAlignment, int loopStart, int loopLength)
        {
        }

        private void PlatformInitializeIma4(byte[] buffer, int offset, int count, int sampleRate, AudioChannels channels, int blockAlignment, int loopStart, int loopLength)
        {
        }

        private void PlatformInitializeFormat(byte[] header, byte[] buffer, int bufferSize, int loopStart, int loopLength)
        {
        }

        private void PlatformInitializeXact(MiniFormatTag codec, byte[] buffer, int channels, int sampleRate, int blockAlignment, int loopStart, int loopLength, out TimeSpan duration)
        {
            duration = TimeSpan.Zero;
        }

        private void PlatformSetupInstance(SoundEffectInstance inst)
        {
        }

        internal static void PlatformSetReverbSettings(ReverbSettings reverbSettings)
        {
        }

        private void PlatformDispose(bool disposing)
        {
        }

        internal static void PlatformInitialize()
        {
        }

        internal static void PlatformShutdown()
        {
        }
    }
}
