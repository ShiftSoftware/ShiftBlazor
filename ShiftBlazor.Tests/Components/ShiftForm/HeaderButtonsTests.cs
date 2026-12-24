using MudBlazor;
using ShiftSoftware.ShiftBlazor.Enums;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

/// <summary>A button with only an icon needs a name, and a disabled button must say why it is disabled.</summary>
public class HeaderButtonsTests : ShiftBlazorTestContext
{
    private IRenderedComponent<ShiftEntityForm<SampleDTO>> Open(bool disableDelete = false)
    {
        Render<IncludeMudProviders>();
        var form = Render<ShiftEntityForm<SampleDTO>>(p => p
            .Add(x => x.Endpoint, "Product")
            .Add(x => x.Key, "1")
            .Add(x => x.AllowSaveAsNew, true)
            .Add(x => x.ShowPrint, true)
            .Add(x => x.DisableDelete, disableDelete));
        form.WaitForAssertion(() => Assert.True(form.Instance.Value.ID != null && form.Instance.TaskInProgress == FormTasks.None));
        form.Render();
        return form;
    }

    private static string? Tooltip(IRenderedComponent<ShiftEntityForm<SampleDTO>> form, string button) =>
        form.FindComponents<MudTooltip>().First(x => x.FindAll($"button[aria-label={button}]").Count == 1).Instance.Text;

    [Fact]
    public async Task ShouldSayWhyAButtonIsDisabled()
    {
        var form = Open(disableDelete: true);

        Assert.Equal("Edit", Tooltip(form, "Edit"));
        Assert.Equal("Delete: not available for this record", Tooltip(form, "Delete"));

        await form.InvokeAsync(() => form.Instance.EditItem());

        Assert.Equal("Edit: save or cancel your changes first", Tooltip(form, "Edit"));
        Assert.Equal("Print: save or cancel your changes first", Tooltip(form, "Print"));
        Assert.Equal("Delete: not available for this record", Tooltip(form, "Delete"));

        await form.InvokeAsync(() => form.Instance.SetMode(FormModes.Archive));

        // An old version can be printed, but not edited.
        Assert.Equal("Edit: close the old version first", Tooltip(form, "Edit"));
        Assert.Equal("Print", Tooltip(form, "Print"));

        await form.InvokeAsync(() => form.Instance.SetMode(FormModes.Create));

        Assert.Equal("Edit: save the new record first", Tooltip(form, "Edit"));
    }

    [Fact]
    public async Task ShouldSayThatTheFormIsBusy()
    {
        var form = Open();

        await form.InvokeAsync(() => form.Instance.RunTask(FormTasks.Custom, () =>
        {
            Assert.Equal("Edit: please wait", form.Instance.ActionTooltip("Edit", false, FormModes.View));
            return ValueTask.CompletedTask;
        }));

        Assert.Equal("Edit", Tooltip(form, "Edit"));
    }

    [Fact]
    public async Task ShouldNameEveryIconButton()
    {
        var form = Open();
        await form.InvokeAsync(() => form.Instance.EditItem());

        Assert.All(form.FindAll("header button, footer button"), button =>
            Assert.True(!string.IsNullOrWhiteSpace(button.GetAttribute("aria-label")) || !string.IsNullOrWhiteSpace(button.TextContent), button.OuterHtml));
    }
}
