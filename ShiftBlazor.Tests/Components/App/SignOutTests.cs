using System.Security.Claims;
using System.Text.Json;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using ShiftSoftware.ShiftIdentity.Blazor;
using ShiftSoftware.ShiftIdentity.Blazor.Extensions;
using ShiftSoftware.ShiftIdentity.Core;
using ShiftSoftware.ShiftIdentity.Core.DTOs;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.App;

/// <summary>Where the user lands after a sign-out, from the user menu and from the message about an ended session.</summary>
public class SignOutTests : ShiftBlazorTestContext
{
    private const string Page = "/test/no-rule/5";
    private const string LoginPage = "Identity/login";
    private const string PageOfIdentity = """[{"returnUrl":"/"}]""";

    public class MenuLayout : LayoutComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<IncludeMudProviders>(0);
            builder.CloseComponent();
            builder.OpenComponent<ShiftSoftware.ShiftBlazor.Components.UserAvatar>(1);
            builder.CloseComponent();
            builder.AddContent(2, Body);
        }
    }

    public class SignedIn : PageAuthorizationTests.SignInState
    {
        public SignedIn() => State = Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.Name, "jane")], "test"))));
    }

    private readonly Browser browser = new();
    private IRenderedComponent<SignedIn> shown = null!;
    private int opened;

    private void Open(string? signInFirst, ShiftIdentityHostingTypes hosting, string page = Page)
    {
        Services.AddSingleton<IIdentityTokenStorage>(browser.Session);
        Services.AddShiftIdentity("app", "http://localhost/api/", "http://localhost");
        Services.AddSingleton<IJSRuntime>(browser);
        var auth = this.AddAuthorization();
        auth.SetAuthorized("jane");
        if (signInFirst is not null)
            Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection([new("ShiftIdentity:SignInFirst", signInFirst)]).Build());
        Navigation.NavigateTo(page);

        shown = Render<SignedIn>(parameters => parameters.AddChildContent<DefaultApp>(app => app
            .Add(p => p.AppAssembly, typeof(PageAuthorizationTests).Assembly)
            .Add(p => p.IdentityHostingType, hosting)
            .Add(p => p.MainLayout, typeof(MenuLayout))));
        shown.WaitForAssertion(() => Assert.Single(shown.FindAll("#page")));
        opened = Navigation.History.Count;
        browser.SignedOut = () =>
        {
            auth.SetNotAuthorized();
            shown.Instance.Change(new ClaimsPrincipal(new ClaimsIdentity()));
        };
    }

    private BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    /// <summary>Every address that the app opened since the click, and every call that opens the page of Identity.</summary>
    private List<string> Opened =>
        [.. Navigation.History.Take(Navigation.History.Count - opened).Reverse().Select(visit => visit.Uri),
         .. browser.Calls.Where(call => call.Name == "shiftAuth.signInWithPage").Select(call => JsonSerializer.Serialize(call.Args))];

    private void EveryPageLoadsAgain() =>
        Assert.All(Navigation.History.Take(Navigation.History.Count - opened), visit => Assert.True(visit.Options.ForceLoad));

    private Task Logout() => shown.InvokeAsync(() => shown.FindComponent<ShiftSoftware.ShiftBlazor.Components.UserAvatar>().Instance.Logout());

    private async Task SignOutInTheMessage()
    {
        var session = Services.GetRequiredService<IdentitySession>();
        Assert.NotNull(session.GetToken());
        browser.Session.Token = null;
        await shown.InvokeAsync(() => session.SessionChanged(new("ended", "1", "invalidGrant")));
        await shown.WaitForElement("dialog button").ClickAsync(new());
    }

    // An app opens one page: not before the sign-out is done, because the page of Identity must end its session too, and
    // without the address of this page, because the next user can be another person.
    [Theory]
    [InlineData(ShiftIdentityHostingTypes.Internal, false, LoginPage)]
    [InlineData(ShiftIdentityHostingTypes.Internal, true, LoginPage)]
    [InlineData(ShiftIdentityHostingTypes.External, false, PageOfIdentity)]
    [InlineData(ShiftIdentityHostingTypes.External, true, PageOfIdentity)]
    public async Task WithTheSettingTheSignInPageOpensWhenTheSignOutIsDone(ShiftIdentityHostingTypes hosting, bool inTheMessage, string expected)
    {
        Open("True", hosting);
        browser.Server = new();

        var signOut = inTheMessage ? SignOutInTheMessage() : Logout();
        // main.js knows the page by this id, and loads it again when the user comes back to it.
        shown.WaitForAssertion(() => Assert.Contains("Redirecting", shown.Find("#shift-redirecting").TextContent));
        await Task.Delay(50); // Time for a second page, which must not come.

        Assert.DoesNotContain("Not Authorized", shown.Markup);
        Assert.Empty(Opened);

        browser.Server.SetResult();
        await signOut;

        Assert.Equal([expected], Opened);
        EveryPageLoadsAgain();
    }

    [Theory]
    [InlineData(ShiftIdentityHostingTypes.Internal, LoginPage)]
    [InlineData(ShiftIdentityHostingTypes.External, PageOfIdentity)]
    public async Task ASecondClickOpensNothingMore(ShiftIdentityHostingTypes hosting, string expected)
    {
        Open("true", hosting);
        browser.Server = new();

        var first = Logout();
        var second = Logout();
        await Task.Delay(50);
        Assert.Empty(Opened);
        browser.Server.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal([expected], Opened);
    }

    [Theory]
    [InlineData(ShiftIdentityHostingTypes.Internal, "shiftAuth.signOut")]
    [InlineData(ShiftIdentityHostingTypes.External, "shiftAuth.signOut")]
    [InlineData(ShiftIdentityHostingTypes.External, "shiftAuth.signInWithPage")]
    public async Task WhenAStepFailsTheStartPageOpens(ShiftIdentityHostingTypes hosting, string step)
    {
        Open("true", hosting);
        browser.Fails = step;

        await Logout();

        Assert.Equal("/", Navigation.History.First().Uri);
        Assert.True(Navigation.History.First().Options.ForceLoad);
    }

    [Fact]
    public async Task ASignOutOnAPublicPageOpensTheSignInPageToo()
    {
        Open("true", ShiftIdentityHostingTypes.Internal, "/test/public");

        await Logout();

        Assert.Equal([LoginPage], Opened);
    }

    // The start page of such an app can be open to everybody.
    [Theory]
    [InlineData(null, ShiftIdentityHostingTypes.Internal)]
    [InlineData("false", ShiftIdentityHostingTypes.Internal)]
    [InlineData(null, ShiftIdentityHostingTypes.External)]
    [InlineData("false", ShiftIdentityHostingTypes.External)]
    public async Task WithoutTheSettingTheStartPageOpens(string? signInFirst, ShiftIdentityHostingTypes hosting)
    {
        Open(signInFirst, hosting, "/test/public");

        await Logout();

        Assert.Equal(["/"], Opened);
        EveryPageLoadsAgain();
    }

    [Fact]
    public async Task WithoutTheSettingAnErrorComesOut()
    {
        Open(null, ShiftIdentityHostingTypes.External);
        browser.Fails = "shiftAuth.signOut";

        await Assert.ThrowsAsync<TaskCanceledException>(Logout);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WithoutTheSettingTheStartPageStillFollowsTheSignInPage(bool inTheMessage)
    {
        Open(null, ShiftIdentityHostingTypes.Internal);
        browser.Server = new();

        var signOut = inTheMessage ? SignOutInTheMessage() : Logout();
        shown.WaitForAssertion(() => Assert.Equal([$"{LoginPage}?ReturnUrl=test%2Fno-rule%2F5"], Opened));
        browser.Server.SetResult();
        await signOut;

        Assert.Equal([$"{LoginPage}?ReturnUrl=test%2Fno-rule%2F5", "/"], Opened);
        EveryPageLoadsAgain();
    }

    private sealed class Storage : IIdentityTokenStorage
    {
        public TokenDTO? Token { get; set; } = new() { Token = "saved", RefreshToken = "saved", UserData = new() { ID = "1", FullName = "Jane Doe" } };
        public TokenDTO? Read() => Token;
        public Task<TokenDTO?> ReadAsync() => Task.FromResult(Token);
        public Task WriteAsync(TokenDTO value) { Token = value; return Task.CompletedTask; }
        public Task RemoveAsync() { Token = null; return Task.CompletedTask; }
    }

    /// <summary>As Login JS does it, a sign-out removes the session and reports it at once, and then waits for the server.</summary>
    private sealed class Browser : IJSInProcessRuntime, IJSObjectReference
    {
        public Storage Session { get; } = new();
        public List<(string Name, object?[] Args)> Calls { get; } = [];
        public Action? SignedOut { get; set; }
        public TaskCompletionSource? Server { get; set; }
        public string? Fails { get; set; }

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (identifier == "import") return (TValue)(object)this;
            Calls.Add((identifier, args ?? []));
            if (identifier == "shiftAuth.signOut")
            {
                Session.Token = null;
                var report = SignedOut;
                SignedOut = null;
                report?.Invoke();
                await Task.Yield();
                if (report is not null && Server is not null) await Server.Task;
            }
            if (identifier == Fails) throw new TaskCanceledException();
            return identifier == "shiftAuth.getToken"
                ? JsonSerializer.Deserialize<TValue>(Session.Token is null ? """{"kind":"signInRequired"}""" : """{"kind":"tokenAvailable"}""", JsonSerializerOptions.Web)!
                : default!;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);

        // The settings read the browser's storage, which is empty here.
        public TResult Invoke<TResult>(string identifier, params object?[]? args) => default!;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
