using System.Security.Claims;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using ShiftSoftware.ShiftIdentity.Core;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.App;

/// <summary>
/// Every page in <see cref="DefaultApp"/> needs a signed-in user, unless it is marked
/// <c>[AllowAnonymous]</c>.
/// </summary>
public class PageAuthorizationTests : ShiftBlazorTestContext
{
    public class PlainLayout : LayoutComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Body);
    }

    public abstract class TestPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddMarkupContent(0, "<p id=\"page\">page</p>");
    }

    [Route("/test/no-rule/{Key?}")]
    public class NoRulePage : TestPage
    {
        [Parameter] public string? Key { get; set; }
    }

    [Route("/test/signed-in")]
    [Authorize]
    public class SignedInPage : TestPage;

    [Route("/test/admin")]
    [Authorize(Roles = "admin")]
    public class AdminPage : TestPage;

    [Route("/test/public")]
    [AllowAnonymous]
    public class PublicPage : TestPage;

    private IRenderedComponent<DefaultApp> Open(string url)
    {
        Navigation.NavigateTo(url);
        return Render<DefaultApp>(parameters => parameters
            .Add(p => p.AppAssembly, typeof(PageAuthorizationTests).Assembly)
            .Add(p => p.IdentityHostingType, ShiftIdentityHostingTypes.Internal)
            .Add(p => p.MainLayout, typeof(PlainLayout)));
    }

    private BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    [Theory]
    [InlineData("/test/no-rule")]
    [InlineData("/test/no-rule/5")]
    [InlineData("/test/signed-in")]
    [InlineData("/test/admin")]
    public void SignedOutUserIsSentToSignIn(string url)
    {
        var cut = Open(url);

        cut.WaitForAssertion(() => Assert.Contains("/Identity/login?ReturnUrl=" + Uri.EscapeDataString(url[1..]), Navigation.Uri, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(cut.FindAll("#page"));
    }

    [Fact]
    public void SignedOutUserSeesAPublicPage()
    {
        var cut = Open("/test/public");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("#page")));
        Assert.EndsWith("/test/public", Navigation.Uri);
    }

    [Theory]
    [InlineData("/test/no-rule", true)]
    [InlineData("/test/signed-in", true)]
    [InlineData("/test/public", true)]
    [InlineData("/test/admin", false)]
    public void SignedInUserSeesThePagesTheirRulesAllow(string url, bool visible)
    {
        this.AddAuthorization().SetAuthorized("jane");

        var cut = Open(url);

        cut.WaitForAssertion(() => Assert.Equal(visible ? 1 : 0, cut.FindAll("#page").Count));
        Assert.EndsWith(url, Navigation.Uri);
        Assert.Single(cut.FindComponents<PlainLayout>());
    }

    // bUnit does not pass a later change of its sign-in state to the page, so the test passes the state itself.
    public class SignInState : ComponentBase
    {
        public Task<AuthenticationState> State { get; set; } = Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity())));

        [Parameter] public RenderFragment? ChildContent { get; set; }

        public void Change(ClaimsPrincipal user)
        {
            State = Task.FromResult(new AuthenticationState(user));
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<Task<AuthenticationState>>>(0);
            builder.AddComponentParameter(1, "Value", State);
            builder.AddComponentParameter(2, "ChildContent", ChildContent);
            builder.CloseComponent();
        }
    }

    [Fact]
    public async Task LayoutStaysWhenTheSessionComesBack()
    {
        var auth = this.AddAuthorization();
        Navigation.NavigateTo("/test/no-rule");
        // Without the sign-in service of ShiftIdentity.Blazor, the app stays on the page.
        var cut = Render<SignInState>(state => state.AddChildContent<DefaultApp>(parameters => parameters
            .Add(p => p.AppAssembly, typeof(PageAuthorizationTests).Assembly)
            .Add(p => p.IdentityHostingType, ShiftIdentityHostingTypes.External)
            .Add(p => p.MainLayout, typeof(PlainLayout))));
        Assert.Empty(cut.FindAll("#page"));
        var layout = cut.FindComponent<PlainLayout>().Instance;

        auth.SetAuthorized("jane");
        await cut.InvokeAsync(() => cut.Instance.Change(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "jane")], "test"))));

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("#page")));
        Assert.Same(layout, cut.FindComponent<PlainLayout>().Instance);
    }

    public class OwnRequirement : AuthorizationHandler<OwnRequirement>, IAuthorizationRequirement
    {
        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, OwnRequirement requirement) => Task.CompletedTask;
    }

    public class RequirementOnlyAttribute : Attribute, IAuthorizationRequirementData
    {
        public IEnumerable<IAuthorizationRequirement> GetRequirements() => [new OwnRequirement()];
    }

    [Route("/test/requirement-only")]
    [RequirementOnly]
    public class RequirementOnlyPage : TestPage;

    // The base component would ignore this rule and open the page for every signed-in user.
    [Fact]
    public void RuleThatCannotBeCheckedIsAnError()
    {
        this.AddAuthorization().SetAuthorized("jane");

        var error = Assert.ThrowsAny<Exception>(() => Open("/test/requirement-only"));

        Assert.Contains(nameof(RequirementOnlyAttribute), error.ToString());
    }

    // bUnit's own service answers from the test's settings. This is the real one.
    [Theory]
    [InlineData("/test/no-rule", "clerk", true)]
    [InlineData("/test/admin", "clerk", false)]
    [InlineData("/test/admin", "admin", true)]
    public void RealServiceChecksTheRoles(string url, string role, bool visible)
    {
        this.AddAuthorization().SetAuthorized("jane").SetRoles(role);
        Services.AddSingleton<IAuthorizationPolicyProvider, DefaultAuthorizationPolicyProvider>();
        Services.AddSingleton<IAuthorizationService, DefaultAuthorizationService>();
        Services.AddSingleton<IAuthorizationHandlerProvider, DefaultAuthorizationHandlerProvider>();
        Services.AddSingleton<IAuthorizationHandlerContextFactory, DefaultAuthorizationHandlerContextFactory>();
        Services.AddSingleton<IAuthorizationEvaluator, DefaultAuthorizationEvaluator>();
        Services.AddSingleton<IAuthorizationHandler, Microsoft.AspNetCore.Authorization.Infrastructure.PassThroughAuthorizationHandler>();

        var cut = Open(url);

        cut.WaitForAssertion(() => Assert.Equal(visible ? 1 : 0, cut.FindAll("#page").Count));
    }
}
