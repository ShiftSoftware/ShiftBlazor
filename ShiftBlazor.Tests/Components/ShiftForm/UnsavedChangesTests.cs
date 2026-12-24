using System.Net;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftEntity.Core.Extensions;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

/// <summary>
/// A form must not lose what the user typed without asking, and must not ask when nothing would be lost.
/// </summary>
public class UnsavedChangesTests : ShiftBlazorTestContext
{
    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private static void Type(IRenderedComponent<IComponent> host, int field, string text) => host.FindAll("input")[field].Change(text);

    private static bool IsMarked(IRenderedComponent<IComponent> host) => host.Find(".shift-unsaved-mark").ClassList.Contains("show");

    /// <summary>Answers the question on screen: true clicks Yes, false clicks No.</summary>
    private static async Task Answer(IRenderedComponent<IComponent> providers, bool yes)
    {
        providers.WaitForAssertion(() => Assert.Single(providers.FindComponents<PopupMessage>()));
        var text = yes ? "Yes" : "No";
        await providers.InvokeAsync(() => providers.FindComponent<PopupMessage>().FindAll("button").First(x => x.TextContent.Trim().StartsWith(text)).Click());
    }

    [Fact]
    public void ShouldMarkTheFormOnlyAfterAChange()
    {
        var host = Render<FormWithFields>();

        Assert.False(IsMarked(host));
        Assert.Empty(host.FindComponents<NavigationLock>());

        Type(host, 0, "Sara");

        host.WaitForAssertion(() => Assert.True(IsMarked(host)));
        Assert.True(host.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldAskBeforeLeavingWithUnsavedChanges(bool leave)
    {
        var providers = Render<IncludeMudProviders>();
        var host = Render<FormWithFields>();
        var before = Nav.Uri;
        Type(host, 0, "Sara");

        await host.InvokeAsync(() => Nav.NavigateTo("/somewhere-else"));

        Assert.Equal(before, Nav.Uri);

        await Answer(providers, leave);

        if (leave)
            host.WaitForAssertion(() => Assert.EndsWith("/somewhere-else", Nav.Uri));
        else
            Assert.Equal(before, Nav.Uri);

        // The question does not change what the user typed, and only staying keeps the warning on.
        Assert.Equal("Sara", host.Instance.Value.Name);
        host.WaitForAssertion(() => Assert.Equal(!leave, IsMarked(host)));
    }

    [Fact]
    public async Task ShouldAskOnceWhenTheUserClicksTwoLinks()
    {
        var providers = Render<IncludeMudProviders>();
        var host = Render<FormWithFields>();
        Type(host, 0, "Sara");

        await host.InvokeAsync(() => Nav.NavigateTo("/first"));
        await host.InvokeAsync(() => Nav.NavigateTo("/second"));
        providers.WaitForAssertion(() => Assert.Single(providers.FindComponents<PopupMessage>()));

        await Answer(providers, true);

        host.WaitForAssertion(() => Assert.EndsWith("/second", Nav.Uri));
    }

    [Fact]
    public async Task ShouldNotAskWhenNothingWouldBeLost()
    {
        var providers = Render<IncludeMudProviders>();
        var host = Render<FormWithFields>();

        await host.InvokeAsync(() => Nav.NavigateTo("/page"));
        Type(host, 0, "Sara");

        // The same page with another query keeps the form on screen.
        await host.InvokeAsync(() => Nav.NavigateTo("/page?tab=2"));

        Assert.EndsWith("/page?tab=2", Nav.Uri);
        Assert.Empty(providers.FindComponents<PopupMessage>());
        Assert.True(IsMarked(host));
    }

    [Fact]
    public async Task ShouldNotAskWhenTheWarningIsDisabled()
    {
        var providers = Render<IncludeMudProviders>();
        var host = Render<FormWithFields>(p => p.Add(x => x.DisableWarning, true));
        Type(host, 0, "Sara");

        await host.InvokeAsync(() => Nav.NavigateTo("/somewhere-else"));

        Assert.EndsWith("/somewhere-else", Nav.Uri);
        Assert.False(IsMarked(host));
        Assert.Empty(providers.FindComponents<PopupMessage>());
    }

    /// <summary>The app saves and navigates in OnValidSubmit, as a sign-in or a settings page does.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldNotAskWhenTheAppMovesOnAfterItsOwnSave(bool insideHandler)
    {
        var providers = Render<IncludeMudProviders>();
        var host = Render<FormWithFields>(p => p.Add(x => x.OnValidSubmit, (ShiftEvent<EditContext> _) =>
        {
            if (insideHandler) Nav.NavigateTo("/done");
        }));
        Type(host, 0, "Sara");
        Type(host, 1, "Ali");

        var form = host.FindComponent<ShiftFormBasic<SampleDTO>>();
        await host.InvokeAsync(() => form.Instance.SubmitHandler(form.Instance.EditContext));
        if (!insideHandler) await host.InvokeAsync(() => Nav.NavigateTo("/done"));

        host.WaitForAssertion(() => Assert.EndsWith("/done", Nav.Uri));
        Assert.Empty(providers.FindComponents<PopupMessage>());
    }

    [Theory]
    [InlineData(FormOnSaveAction.ViewFormOnSave)]
    [InlineData(FormOnSaveAction.ResetFormOnSave)]
    [InlineData(FormOnSaveAction.CloseFormOnSave)]
    public async Task ShouldNotAskAfterTheRecordIsSaved(FormOnSaveAction action)
    {
        var providers = Render<IncludeMudProviders>();
        var host = Render<EntityFormWithFields>(p => p.Add(x => x.OnSaveAction, action));
        Type(host, 0, "Sara");
        Type(host, 1, "Ali");
        host.WaitForAssertion(() => Assert.True(IsMarked(host)));

        var form = host.FindComponent<ShiftEntityForm<SampleDTO>>();
        await host.InvokeAsync(() => form.Instance.SubmitHandler(form.Instance.EditContext));

        Assert.Empty(providers.FindComponents<PopupMessage>());

        await host.InvokeAsync(() => Nav.NavigateTo("/somewhere-else"));

        Assert.EndsWith("/somewhere-else", Nav.Uri);
        Assert.Empty(providers.FindComponents<PopupMessage>());
    }

    /// <summary>City has no For, so the EditContext never hears about it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldNoticeAChangeInAFieldWithoutFor(bool entityForm)
    {
        var providers = Render<IncludeMudProviders>();
        IRenderedComponent<IComponent> host = entityForm ? Render<EntityFormWithFields>() : Render<FormWithFields>();

        host.FindAll("input")[2].KeyDown("E");
        Type(host, 2, "Erbil");

        host.WaitForAssertion(() => Assert.True(IsMarked(host)));

        var before = Nav.Uri;
        await host.InvokeAsync(() => Nav.NavigateTo("/somewhere-else"));
        await Answer(providers, false);

        Assert.Equal(before, Nav.Uri);
    }

    /// <summary>The user is faster than the comparison: types and presses Cancel at once.</summary>
    [Fact]
    public async Task ShouldAskOnCancelRightAfterAChangeWithoutFor()
    {
        var providers = Render<IncludeMudProviders>();
        var host = Render<EntityFormWithFields>(p => p.Add(x => x.Key, "1"));
        var form = host.FindComponent<ShiftEntityForm<SampleDTO>>();
        host.WaitForAssertion(() => Assert.True(form.Instance.Value.ID != null && form.Instance.TaskInProgress == FormTasks.None));
        await host.InvokeAsync(() => form.Instance.EditItem());
        host.FindAll("input")[2].KeyDown("E");
        Type(host, 2, "Erbil");

        var cancel = host.InvokeAsync(() => form.Instance.CancelChanges());
        await Answer(providers, true);
        await cancel;

        Assert.Equal(FormModes.View, form.Instance.Mode);
        Assert.Null(host.Instance.Value.City);
        Assert.False(IsMarked(host));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldAskBeforeADialogClosesWithUnsavedChanges(bool close)
    {
        var providers = Render<IncludeMudProviders>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        await providers.InvokeAsync(() => dialogs.ShowAsync<EntityFormWithFields>());
        var host = providers.FindComponent<EntityFormWithFields>();
        var form = host.FindComponent<ShiftEntityForm<SampleDTO>>();
        Type(host, 0, "Sara");

        var closing = host.InvokeAsync(async () => await form.Instance.HandleShortcut(KeyboardKeys.Escape));
        await Answer(providers, close);
        await closing;

        if (close)
        {
            providers.WaitForAssertion(() => Assert.Empty(providers.FindComponents<EntityFormWithFields>()));
            return;
        }

        Assert.Equal("Sara", host.Instance.Value.Name);
        Assert.True(IsMarked(host));
    }

    /// <summary>What the app fills in by itself is not a change by the user, and a click alone changes nothing.</summary>
    [Fact]
    public async Task ShouldNotMarkTheFormWithoutAChangeByTheUser()
    {
        var host = Render<FormWithFields>();

        host.Instance.Value.City = "filled in by the app";
        host.Render();
        host.FindAll("input")[2].PointerDown();
        host.FindAll("input")[2].FocusOut();
        await Task.Delay(400);

        Assert.False(IsMarked(host));
    }

    [Fact]
    public async Task ShouldForgetAChangeWithoutForAfterTheSave()
    {
        var host = Render<EntityFormWithFields>(p => p.Add(x => x.OnSaveAction, FormOnSaveAction.ViewFormOnSave));
        host.FindAll("input")[2].KeyDown("E");
        Type(host, 2, "Erbil");
        host.WaitForAssertion(() => Assert.True(IsMarked(host)));
        Type(host, 0, "Sara");
        Type(host, 1, "Ali");

        var form = host.FindComponent<ShiftEntityForm<SampleDTO>>();
        await host.InvokeAsync(() => form.Instance.SubmitHandler(form.Instance.EditContext));
        await Task.Delay(400);

        Assert.Equal(FormModes.View, form.Instance.Mode);
        Assert.False(form.Instance.HasChanges);
        Assert.False(IsMarked(host));
    }

    [Fact]
    public async Task ShouldStillAskAfterAFailedSave()
    {
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Broken")).Respond(HttpStatusCode.InternalServerError);
        var providers = Render<IncludeMudProviders>();
        var host = Render<EntityFormWithFields>(p => p.Add(x => x.Endpoint, "Broken"));
        Type(host, 0, "Sara");
        Type(host, 1, "Ali");

        var form = host.FindComponent<ShiftEntityForm<SampleDTO>>();
        await host.InvokeAsync(() => form.Instance.SubmitHandler(form.Instance.EditContext));

        Assert.Equal(FormModes.Create, form.Instance.Mode);
        Assert.Equal("Sara", host.Instance.Value.Name);
        host.WaitForAssertion(() => Assert.True(IsMarked(host)));

        var before = Nav.Uri;
        await host.InvokeAsync(() => Nav.NavigateTo("/somewhere-else"));
        await Answer(providers, false);

        Assert.Equal(before, Nav.Uri);
    }

    /// <summary>The app saves in OnValidSubmit, and the form stays open.</summary>
    private static async Task<IRenderedComponent<ShiftFormBasic<SampleDTO>>> SaveInTheApp(IRenderedComponent<FormWithFields> host)
    {
        Type(host, 0, "Sara");
        Type(host, 1, "Ali");

        var form = host.FindComponent<ShiftFormBasic<SampleDTO>>();
        await host.InvokeAsync(() => form.Instance.SubmitHandler(form.Instance.EditContext));
        host.WaitForAssertion(() => Assert.False(IsMarked(host)));

        return form;
    }

    [Fact]
    public async Task ShouldNoticeAChangeWithoutForAfterTheAppSaved()
    {
        var host = Render<FormWithFields>();
        var form = await SaveInTheApp(host);

        host.FindAll("input")[2].KeyDown("E");
        Type(host, 2, "Erbil");

        host.WaitForAssertion(() => Assert.True(IsMarked(host)));
        Assert.True(form.Instance.WarnsAboutUnsavedChanges);
    }

    [Fact]
    public async Task ShouldNotBeDirtyAfterTheAppSaved()
    {
        var host = Render<FormWithFields>();
        var form = await SaveInTheApp(host);

        Assert.False(new FormChildContext<SampleDTO>(form.Instance).IsDirty);

        Type(host, 0, "Lana");

        Assert.True(new FormChildContext<SampleDTO>(form.Instance).IsDirty);
    }

    /// <summary>The browser asks its own question on a full page load, so the lock must be gone before the app moves on.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldNotLetTheBrowserAskWhenTheAppMovesOnDuringItsSave(bool samePage)
    {
        var host = Render<FormWithFields>(p => p.Add(x => x.OnValidSubmit, (ShiftEvent<EditContext> e) =>
        {
            e.ShouldPreventDefault = true;
            Nav.NavigateTo(samePage ? "/?tab=2" : "/done");
        }));
        Type(host, 0, "Sara");
        Type(host, 1, "Ali");
        Assert.Single(host.FindComponents<NavigationLock>());

        var lockWhenMoving = new TaskCompletionSource<bool>();
        Nav.LocationChanged += (_, _) => lockWhenMoving.TrySetResult(host.FindComponents<NavigationLock>().Count > 0);

        var form = host.FindComponent<ShiftFormBasic<SampleDTO>>();
        await host.InvokeAsync(() => form.Instance.SubmitHandler(form.Instance.EditContext));

        // On the same page the form stays, and this save did not work.
        Assert.Equal(samePage, await lockWhenMoving.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.EndsWith(samePage ? "/?tab=2" : "/done", Nav.Uri);
        host.WaitForAssertion(() => Assert.Equal(samePage, IsMarked(host)));
    }

    /// <summary>During Save as New the form takes the ID out for a moment. That is not a change by the user.</summary>
    [Fact]
    public async Task ShouldNotMarkTheFormWhileItSavesACopy()
    {
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Slow")).Respond(async () =>
        {
            await Task.Delay(400);
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        });
        MockHttp.When(HttpMethod.Get, BaseUrl.AddUrlPath("Slow", "1")).Respond("application/json",
            """{"Entity":{"ID":"1","Name":"Sara","LastName":"Ali"}}""");

        var host = Render<EntityFormWithFields>(p => p.Add(x => x.Endpoint, "Slow").Add(x => x.Key, "1"));
        var form = host.FindComponent<ShiftEntityForm<SampleDTO>>();
        host.WaitForAssertion(() => Assert.True(form.Instance.Value.ID != null && form.Instance.TaskInProgress == FormTasks.None));
        await host.InvokeAsync(() => form.Instance.EditItem());

        // The Tab key starts the comparison without a change.
        host.FindAll("input")[2].KeyDown("Tab");
        host.FindAll("input")[2].FocusOut();
        await host.InvokeAsync(() => form.Instance.SubmitHandler(form.Instance.EditContext, FormTasks.SaveAsNew));
        await Task.Delay(400);

        Assert.Equal("1", form.Instance.Value.ID);
        Assert.False(IsMarked(host));
    }
}
