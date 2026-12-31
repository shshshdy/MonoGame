using System;

namespace Microsoft.Xna.Framework.Graphics;

/// <summary>遮挡查询：当前鸿蒙后端未实现 GPU 查询，直接报告“已完成且 0 像素通过”。</summary>
partial class OcclusionQuery
{
    private void PlatformConstruct()
    {
    }

    private void PlatformBegin()
    {
    }

    private void PlatformEnd()
    {
    }

    private bool PlatformGetResult(out int pixelCount)
    {
        pixelCount = 0;
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
    }
}
