namespace Microsoft.Xna.Framework.Graphics;

public sealed partial class SamplerStateCollection
{
    private int _dirty;

    private void PlatformSetSamplerState(int index)
    {
        _dirty |= 1 << index;
    }

    private void PlatformClear()
    {
        _dirty = int.MaxValue;
    }

    private void PlatformDirty()
    {
        _dirty = int.MaxValue;
    }

    internal void PlatformSetSamplers(GraphicsDevice device)
    {
        if (_stage == ShaderStage.Vertex && !device.GraphicsCapabilities.SupportsVertexTextures)
            return;

        _dirty = 0;
    }
}
