using System;

namespace Microsoft.Xna.Framework.Audio
{
    /// <summary>OpenHarmony 音效实例：静音占位（无短音效后端）。</summary>
    public partial class SoundEffectInstance : IDisposable
    {
        internal void PlatformInitialize(byte[] buffer, int sampleRate, int channels)
        {
        }

        internal void InitializeSound()
        {
        }

        private void PlatformApply3D(AudioListener listener, AudioEmitter emitter)
        {
        }

        private void PlatformPause()
        {
        }

        private void PlatformPlay()
        {
        }

        private void PlatformResume()
        {
        }

        private void PlatformStop(bool immediate)
        {
        }

        private void FreeSource()
        {
        }

        private void PlatformSetIsLooped(bool value)
        {
        }

        private bool PlatformGetIsLooped()
        {
            return _isLooped;
        }

        private void PlatformSetPan(float value)
        {
        }

        private void PlatformSetPitch(float value)
        {
        }

        private SoundState PlatformGetState()
        {
            return SoundState.Stopped;
        }

        private void PlatformSetVolume(float value)
        {
        }

        internal void PlatformSetReverbMix(float mix)
        {
        }

        void ApplyReverb()
        {
        }

        void ApplyFilter()
        {
        }

        internal void PlatformSetFilter(FilterMode mode, float filterQ, float frequency)
        {
        }

        internal void PlatformClearFilter()
        {
        }

        internal void PlatformClearBuffer()
        {
        }

        private void PlatformDispose(bool disposing)
        {
        }
    }
}
