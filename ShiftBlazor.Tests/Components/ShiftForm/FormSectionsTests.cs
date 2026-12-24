using System.Reflection;
using Microsoft.AspNetCore.Components.Forms;
using MudBlazor;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

/// <summary>
/// Panels, tabs and steps listen to the form's validation to mark the part that has an error. They must listen
/// once, stop when they are removed, and find the part by its id or by its text.
/// </summary>
public class FormSectionsTests : ShiftBlazorTestContext
{
    private static EditContext ContextOf(IRenderedComponent<FormWithSections> host) =>
        host.FindComponent<ShiftFormBasic<SampleDTO>>().Instance.EditContext;

    private static int Listeners(EditContext context)
    {
        var field = typeof(EditContext).GetField("OnValidationRequested", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        // The fields inside the parts listen too; they are not what this test is about.
        return (field.GetValue(context) as Delegate)?.GetInvocationList().Count(x => x.Method.DeclaringType?.Name.StartsWith("MudFormComponent") != true) ?? 0;
    }

    [Theory]
    [InlineData("panels")]
    [InlineData("tabs")]
    [InlineData("steps")]
    public void ShouldListenOnceAndStopWhenRemoved(string kind)
    {
        var host = Render<FormWithSections>(p => p.Add(x => x.Kind, kind).Add(x => x.Show, false));
        var context = ContextOf(host);
        var without = Listeners(context);

        host.Render(p => p.Add(x => x.Show, true));

        for (var i = 1; i <= 3; i++)
            host.Render(p => p.Add(x => x.Tick, i));

        Assert.Same(context, ContextOf(host));
        Assert.Equal(without + 1, Listeners(context));

        host.Render(p => p.Add(x => x.Show, false));

        host.WaitForAssertion(() => Assert.Equal(without, Listeners(context)));
    }

    [Theory]
    [InlineData("panels", "second")]
    [InlineData("panels", "Second")]
    [InlineData("tabs", "second")]
    [InlineData("tabs", "Second")]
    [InlineData("steps", "second")]
    [InlineData("steps", "Second")]
    public async Task ShouldShowThePartWithTheError(string kind, string sectionFor)
    {
        var host = Render<FormWithSections>(p => p.Add(x => x.Kind, kind).Add(x => x.SecondFor, sectionFor));

        await host.InvokeAsync(() => ContextOf(host).Validate());

        host.WaitForAssertion(() => Assert.Equal((true, true), Second(host, kind)));

        host.Instance.Value.Name = "Sara";
        await host.InvokeAsync(() => ContextOf(host).Validate());

        host.WaitForAssertion(() => Assert.False(Second(host, kind).Marked));
    }

    /// <summary>Whether the second part is on screen, and whether it is marked as wrong.</summary>
    private static (bool Open, bool Marked) Second(IRenderedComponent<FormWithSections> host, string kind)
    {
        switch (kind)
        {
            case "panels":
                var panel = host.FindComponents<MudExpansionPanel>().Single(x => x.Instance.Text == "Second");
                return (panel.Find(".mud-expand-panel").ClassList.Contains("mud-panel-expanded"), IsRed(panel.Instance.Style));
            case "tabs":
                var tabs = host.FindComponent<MudTabsExtended>().Instance;
                return (tabs.ActivePanel == tabs.Panels[1], IsRed(tabs.Panels[1].Style));
            default:
                IStepContext step = host.FindComponent<MudStep>().Instance;
                return (true, step.HasError);
        }
    }

    private static bool IsRed(string? style) => style?.Contains("--mud-palette-error-rgb") == true;
}
