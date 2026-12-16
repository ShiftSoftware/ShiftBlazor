using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace ShiftSoftware.ShiftBlazor.Components;

/// <summary>
/// Shows its content, and stops updating it while <see cref="Hold"/> is set. What slides away keeps its last look,
/// although the data behind it is already gone.
/// </summary>
public class HeldContent : ComponentBase
{
    [Parameter]
    public bool Hold { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override bool ShouldRender() => !Hold;

    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
}

internal static class ShiftFormMotion
{
    /// <summary>The time of one movement. The same value is in main.css (.slide-down and .slide-aside).</summary>
    public const int SettleMilliseconds = 320;
}
