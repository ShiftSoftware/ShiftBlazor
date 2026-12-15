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

        Assert.EndsWith("/done", Nav.Uri);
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
}
