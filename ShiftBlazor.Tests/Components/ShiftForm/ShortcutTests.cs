using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftEntity.Core.Extensions;
using ShiftSoftware.ShiftEntity.Model;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

/// <summary>A key must do what the button with that key would do, and nothing when that button is disabled.</summary>
public class ShortcutTests : ShiftBlazorTestContext
{
    private IRenderedComponent<ShiftEntityForm<SampleDTO>> Open(string endpoint = "Product", bool disabled = false)
    {
        var form = Render<ShiftEntityForm<SampleDTO>>(p => p
            .Add(x => x.Endpoint, endpoint)
            .Add(x => x.Key, "1")
            .Add(x => x.DisableDelete, disabled)
            .Add(x => x.DisableEdit, disabled));
        form.WaitForAssertion(() => Assert.True(form.Instance.Value.ID != null && form.Instance.TaskInProgress == FormTasks.None));
        form.Render();
        return form;
    }

    private static Task Press(IRenderedComponent<ShiftEntityForm<SampleDTO>> form, KeyboardKeys key) =>
        form.InvokeAsync(async () => await form.Instance.HandleShortcut(key));

    /// <summary>The form decides what Escape and S do. A button that also claims the key is never asked.</summary>
    [Fact]
    public async Task ShouldLeaveEscapeAndSaveToTheForm()
    {
        Render<IncludeMudProviders>();
        var form = Open();
        await form.InvokeAsync(() => form.Instance.EditItem());

        Assert.Contains(form.FindAll("footer .shortcut-key"), x => x.TextContent.Trim() == "Escape");
        Assert.Contains(form.FindAll("footer .shortcut-key"), x => x.TextContent.Trim() == "S");

        Assert.Contains(KeyboardKeys.KeyE, form.Instance.Shortcuts.Keys);
        Assert.DoesNotContain(KeyboardKeys.Escape, form.Instance.Shortcuts.Keys);
        Assert.DoesNotContain(KeyboardKeys.KeyS, form.Instance.Shortcuts.Keys);
    }

    [Theory]
    [InlineData(FormModes.Edit)]
    [InlineData(FormModes.Archive)]
    public async Task ShouldGoBackToViewOnEscape(FormModes mode)
    {
        Render<IncludeMudProviders>();
        var form = Open();
        await form.InvokeAsync(() => form.Instance.SetMode(mode));

        await Press(form, KeyboardKeys.Escape);

        form.WaitForAssertion(() => Assert.Equal(FormModes.View, form.Instance.Mode));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    public async Task ShouldCloseTheDialogOnEscape(string? key)
    {
        var providers = Render<IncludeMudProviders>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        var dialog = await providers.InvokeAsync(() => dialogs.ShowAsync<ShiftEntityForm<SampleDTO>>("", new DialogParameters
        {
            { "Endpoint", "Product" },
            { "Key", key },
        }));
        var form = providers.FindComponent<ShiftEntityForm<SampleDTO>>();
        form.WaitForAssertion(() => Assert.Equal(FormTasks.None, form.Instance.TaskInProgress));

        await Press(form, KeyboardKeys.Escape);

        providers.WaitForAssertion(() => Assert.Empty(providers.FindComponents<ShiftEntityForm<SampleDTO>>()));
        Assert.True((await dialog.Result)!.Canceled);
    }

    [Fact]
    public async Task ShouldEditAndSaveWithTheKeyboard()
    {
        Render<IncludeMudProviders>();
        var answer = new ShiftEntityResponse<SampleDTO> { Entity = new() { ID = "1", Name = "Sara", LastName = "Ali" } };
        MockHttp.When(HttpMethod.Get, BaseUrl.AddUrlPath("Probe/1")).RespondJson(answer);
        var saves = MockHttp.When(HttpMethod.Put, BaseUrl.AddUrlPath("Probe/1"));
        saves.RespondJson(answer);
        var form = Open("Probe");

        await Press(form, KeyboardKeys.KeyS);
        Assert.Equal(0, MockHttp.GetMatchCount(saves));

        await Press(form, KeyboardKeys.KeyE);
        Assert.Equal(FormModes.Edit, form.Instance.Mode);

        await Press(form, KeyboardKeys.KeyS);

        form.WaitForAssertion(() => Assert.Equal(FormModes.View, form.Instance.Mode));
        Assert.Equal(1, MockHttp.GetMatchCount(saves));
    }

    [Fact]
    public async Task ShouldNotRunTheActionOfAButtonThatTheAppDisabled()
    {
        var providers = Render<IncludeMudProviders>();
        var form = Open(disabled: true);

        _ = Press(form, KeyboardKeys.KeyD);
        await Press(form, KeyboardKeys.KeyE);

        Assert.Empty(providers.FindComponents<PopupMessage>());
        Assert.Equal(FormModes.View, form.Instance.Mode);
    }

    /// <summary>Delete is disabled while the user edits. The key must follow the button as it is now, not as it was at first.</summary>
    [Fact]
    public async Task ShouldFollowTheButtonWhenItsStateChanges()
    {
        var providers = Render<IncludeMudProviders>();
        var form = Open();
        await form.InvokeAsync(() => form.Instance.EditItem());

        _ = Press(form, KeyboardKeys.KeyD);
        Assert.Empty(providers.FindComponents<PopupMessage>());

        await form.InvokeAsync(() => form.Instance.SetMode(FormModes.View));

        _ = Press(form, KeyboardKeys.KeyD);
        providers.WaitForAssertion(() => Assert.Single(providers.FindComponents<PopupMessage>()));
    }
}
