namespace MonoGame.Framework.Utilities;

public static partial class PlatformInfo
{
    private static MonoGamePlatform PlatformGetMonoGamePlatform()
    {
        return MonoGamePlatform.OpenHarmony;
    }

    private static GraphicsBackend PlatformGetGraphicsBackend()
    {
        return GraphicsBackend.Vulkan;
    }
}
