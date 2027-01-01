using System.Net;
using System.Text.Json;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftEntity.Core.Extensions;
using ShiftSoftware.ShiftIdentity.Blazor;
using ShiftSoftware.ShiftIdentity.Blazor.Extensions;
using ShiftSoftware.ShiftIdentity.Core.DTOs;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.App;

/// <summary>What the user sees over the page when their session ends.</summary>
public class SessionEndedTests : ShiftBlazorTestContext
{
    private readonly Browser browser = new();

    private IRenderedComponent<SessionEnded> Open(bool noNeedAuthCode = false, bool ownSignInPage = false)
    {
        Services.AddSingleton<IIdentityTokenStorage>(new Storage());
        Services.AddShiftIdentity("app", "http://localhost/api/", "http://localhost", noNeedAuthCode);
        Services.AddSingleton<IJSRuntime>(browser);
        this.AddAuthorization().SetAuthorized("jane");
        var shown = Render<SessionEnded>(parameters => parameters.Add(p => p.OwnSignInPage, ownSignInPage));
        Assert.NotNull(Session.GetToken());
        return shown;
    }

    private IdentitySession Session => Services.GetRequiredService<IdentitySession>();
    private void End() => Session.SessionChanged(new("ended", "1", "invalidGrant"));

    [Fact]
    public void TheMessageIsThereOnlyWhileTheSessionIsEnded()
    {
        var cut = Open();
        Assert.Empty(cut.FindAll("dialog"));

        End();

        cut.WaitForAssertion(() => Assert.Contains("Your session ended", cut.Find("dialog[open]").TextContent));
        cut.WaitForAssertion(() => Assert.Single(browser.Calls, call => call.Name == "showSessionEnded"));

        Session.SessionChanged(new("signedIn", "1"));

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("dialog")));
        cut.WaitForAssertion(() => Assert.Single(browser.Calls, call => call.Name == "afterSessionEnded"));

        End();

        cut.WaitForAssertion(() => Assert.Equal(2, browser.Calls.Count(call => call.Name == "showSessionEnded")));
    }

    [Theory]
    [InlineData("blocked", "Your browser blocked the sign-in window")]
    [InlineData("refused", "Sign-in could not be completed")]
    [InlineData("temporarilyUnavailable", "reach the sign-in service")]
    public async Task TheMessageStaysAndSaysWhyTheWindowGaveNoSession(string kind, string message)
    {
        var cut = Open();
        End();
        browser.Window.SetResult(kind);

        await cut.WaitForElement("dialog button:last-of-type").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.Contains(message, cut.Find("[role=alert]").TextContent));
        Assert.True(Session.Ended);
    }

    // Nobody can tell when the user closes the window.
    [Fact]
    public void TheButtonWorksAgainWhileAWindowIsOpen()
    {
        var cut = Open();
        End();

        _ = cut.WaitForElement("dialog button:last-of-type").ClickAsync(new());
        _ = cut.Find("dialog button:last-of-type").ClickAsync(new());

        Assert.Equal(2, browser.Calls.Count(call => call.Name == "shiftAuth.signInWithWindow"));
    }

    [Fact]
    public void IdentitysOwnAppOpensItsOwnSignInPage()
    {
        var cut = Open(noNeedAuthCode: true, ownSignInPage: true);
        End();

        _ = cut.WaitForElement("dialog button:last-of-type").ClickAsync(new());

        Assert.Contains("/Identity/login", JsonSerializer.Serialize(browser.Calls.Single(call => call.Name == "shiftAuth.signInWithWindow").Args));
    }

    [Fact]
    public async Task SignOutLeavesThePage()
    {
        var cut = Open();
        End();

        await cut.WaitForElement("dialog button").ClickAsync(new());

        Assert.Contains(browser.Calls, call => call.Name == "shiftAuth.signOut");
        Assert.False(Session.Ended);
        var visit = Assert.Single(Services.GetRequiredService<BunitNavigationManager>().History);
        Assert.Equal("/", visit.Uri);
        Assert.True(visit.Options.ForceLoad);
    }

    [Fact]
    public void AnAppThatCannotUseTheWindowIsSignedOut()
    {
        var cut = Open(noNeedAuthCode: true);

        End();

        Assert.False(Session.Ended);
        Assert.Empty(cut.FindAll("dialog"));
    }

    [Fact]
    public void AnAppWithoutShiftIdentityHasNoMessage() => Assert.Empty(Render<SessionEnded>().Markup.Trim());

    // The request handler refuses the first save, as it does when the session is over.
    private async Task SaveInAnEndedSession(Exception refusal, FormTasks task = FormTasks.Save, Action? before = null)
    {
        Open();
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Late")).Respond(_ => // Not async: the fake server never answers when its answer is a failed task.
        {
            if (sent++ > 0) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
            before?.Invoke();
            End();
            throw refusal;
        });
        form = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, "Late").Add(p => p.Value, new SampleDTO { Name = "Typed", LastName = "Typed" }));
        await Save(task);
    }

    private IRenderedComponent<ShiftEntityForm<SampleDTO>> form = null!;

    private int sent;
    private Task Save(FormTasks task = FormTasks.Save) =>
        form.InvokeAsync(() => task == FormTasks.Save
            ? form.Instance.HandleShortcut(KeyboardKeys.KeyS).AsTask()
            : form.Instance.SubmitHandler(form.Instance.EditContext, task));

    private int Errors => Services.GetRequiredService<ISnackbar>().ShownSnackbars.Count(x => x.Severity == Severity.Error);
    private const string Banner = ".shift-save-again";

    [Fact]
    public async Task ASaveThatFoundTheSessionOverSaysAfterTheSignInToSaveAgain()
    {
        await SaveInAnEndedSession(new SessionEndedException("The session has ended."));

        Assert.Equal(1, sent);
        Assert.Equal(0, Errors);
        Assert.Empty(form.FindAll(Banner)); // The message over the page is still there.
        Assert.Equal(FormTasks.None, form.Instance.TaskInProgress);

        Session.SessionChanged(new("signedIn", "1"));

        form.WaitForAssertion(() => Assert.Equal("You are signed in. Save again.", form.Find(Banner).TextContent.Trim()));
        Assert.Equal("Typed", form.Instance.Value.Name);
        Assert.Equal(1, sent);

        // The server refuses this one, and that is an error as always.
        await Save();

        Assert.Equal(2, sent);
        Assert.Equal(1, Errors);
        Assert.Empty(form.FindAll(Banner));
        Assert.False(form.FindAll("footer button").Last().HasAttribute("disabled")); // The user can correct it and save again.
    }

    [Fact]
    public async Task ASaveThatWasLostOnTheWayIsStillAnError()
    {
        await SaveInAnEndedSession(new HttpRequestException("The network is gone."));

        Session.SessionChanged(new("signedIn", "1"));

        Assert.Equal(1, Errors);
        Assert.Empty(form.FindAll(Banner));
    }

    [Fact]
    public async Task AFormThatIsNoLongerEditedDoesNotAskToSaveAgain()
    {
        await SaveInAnEndedSession(new SessionEndedException("The session has ended."));
        Session.SessionChanged(new("signedIn", "1"));
        form.WaitForElement(Banner);

        await form.InvokeAsync(() => form.Instance.SetMode(FormModes.View));
        await form.InvokeAsync(() => form.Instance.SetMode(FormModes.Edit));

        Assert.Empty(form.FindAll(Banner));
    }

    [Fact]
    public async Task APageThatStopsTheEditingByItselfHasNoBanner()
    {
        await SaveInAnEndedSession(new SessionEndedException("The session has ended."));
        Session.SessionChanged(new("signedIn", "1"));
        form.WaitForElement(Banner);

        form.Render(parameters => parameters.Add(p => p.Mode, FormModes.View));

        Assert.Empty(form.FindAll(Banner));
    }

    [Fact]
    public async Task TwoSavesAtOnceDoNotKeepAFormThatIsGone()
    {
        Open();
        var gate = new TaskCompletionSource();
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Late")).Respond(_ =>
        {
            sent++;
            End();
            throw new SessionEndedException("The session has ended.");
        });
        form = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, "Late").Add(p => p.Value, new SampleDTO { Name = "Typed", LastName = "Typed" })
            .Add(p => p.OnTaskStart, async (ShiftSoftware.ShiftBlazor.Utils.ShiftEvent<FormTasks> _) => await gate.Task));
        var listeners = Listeners;
        var saves = new[] { Save(), Save() };
        gate.SetResult();
        await Task.WhenAll(saves);
        Assert.Equal(2, sent);

        await form.InvokeAsync(() => form.Instance.Dispose());

        Assert.Equal(listeners, Listeners);
    }

    private int Listeners => ((Delegate?)typeof(IdentitySession)
        .GetField("EndedChanged", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(Session))?.GetInvocationList().Length ?? 0;

    // The save button would change the record that the user wanted to copy.
    [Fact]
    public async Task AfterSaveAsNewTheFormNamesThatButton()
    {
        await SaveInAnEndedSession(new SessionEndedException("The session has ended."), FormTasks.SaveAsNew);

        Session.SessionChanged(new("signedIn", "1"));

        form.WaitForAssertion(() => Assert.Equal("You are signed in. Press \"Save as New\" again.", form.Find(Banner).TextContent.Trim()));
    }

    [Fact]
    public async Task AfterASignOutTheFormDoesNotSayThatTheUserIsSignedIn()
    {
        await SaveInAnEndedSession(new SessionEndedException("The session has ended."));

        Session.SessionChanged(new("signedOut"));
        form.Render();

        Assert.False(Session.Ended);
        Assert.Empty(form.FindAll(Banner));
    }

    [Fact]
    public async Task ASaveThatWasPartlySentIsStillAnError()
    {
        await SaveInAnEndedSession(new SessionEndedException("The session has ended."), before: () => Session.BearerAsync().GetAwaiter().GetResult());

        Session.SessionChanged(new("signedIn", "1"));

        Assert.Equal(1, Errors);
        Assert.Empty(form.FindAll(Banner));
    }

    [Fact]
    public async Task ASaveOfAFormThatIsGoneIsStillAnError()
    {
        await SaveInAnEndedSession(new SessionEndedException("The session has ended."), before: () => form.Instance.Dispose());

        Assert.Equal(1, Errors);
    }

    private sealed class Storage : IIdentityTokenStorage
    {
        private TokenDTO? token = new() { Token = "saved", RefreshToken = "saved", UserData = new() { ID = "1" } };
        public TokenDTO? Read() => token;
        public Task<TokenDTO?> ReadAsync() => Task.FromResult(token);
        public Task WriteAsync(TokenDTO value) { token = value; return Task.CompletedTask; }
        public Task RemoveAsync() { token = null; return Task.CompletedTask; }
    }

    private sealed class Browser : IJSInProcessRuntime, IJSObjectReference
    {
        public List<(string Name, object?[] Args)> Calls { get; } = [];
        public TaskCompletionSource<string> Window { get; } = new();

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (identifier == "import") return (TValue)(object)this;
            Calls.Add((identifier, args ?? []));
            var kind = identifier switch
            {
                "shiftAuth.getToken" => "tokenAvailable",
                "shiftAuth.signInWithWindow" => await Window.Task,
                _ => null,
            };
            return kind is null ? default! : JsonSerializer.Deserialize<TValue>($$"""{"kind":"{{kind}}"}""", JsonSerializerOptions.Web)!;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);

        // The settings read the browser's storage, which is empty here.
        public TResult Invoke<TResult>(string identifier, params object?[]? args) => default!;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
