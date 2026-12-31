namespace BuildScripts;

[TaskName("Build OpenHarmony")]
public sealed class BuildOpenHarmonyTask : FrostingTask<BuildContext>
{
    public override void Run(BuildContext context)
    {
        context.DotNetPack(context.GetProjectPath(ProjectType.Framework, "OpenHarmony"), context.DotNetPackSettings);
    }
}
