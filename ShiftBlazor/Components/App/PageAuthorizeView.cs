using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Rendering;

namespace ShiftSoftware.ShiftBlazor.Components;

/// <summary>
/// Shows a page, and requires sign-in for every page that is not marked <c>[AllowAnonymous]</c>. The
/// framework's own <see cref="AuthorizeRouteView"/> checks only pages that have <c>[Authorize]</c>, so a
/// page where it was forgotten is open to everyone. Everything else is as in that component. Public only
/// because Razor does not find an internal component.
/// </summary>
public sealed class PageAuthorizeView : RouteView
{
    [Parameter]
    public RenderFragment? NotAuthorized { get; set; }

    // All three states start with the layout, so the layout stays when a session starts or comes back.
    protected override void Render(RenderTreeBuilder builder)
    {
        RenderFragment page = base.Render;

        builder.OpenComponent<Rules>(0);
        builder.AddComponentParameter(1, nameof(Rules.PageType), RouteData.PageType);
        builder.AddComponentParameter(2, nameof(Rules.Resource), RouteData);
        builder.AddComponentParameter(3, nameof(Rules.Authorized), (RenderFragment<AuthenticationState>)(_ => page));
        builder.AddComponentParameter(4, nameof(Rules.Authorizing), InLayout(content => content.AddContent(0, "Authorizing...")));
        builder.AddComponentParameter(5, nameof(Rules.NotAuthorized), (RenderFragment<AuthenticationState>)(_ => InLayout(NotAuthorized)));
        builder.CloseComponent();
    }

    private RenderFragment InLayout(RenderFragment? content) => builder =>
    {
        builder.OpenComponent<LayoutView>(0);
        builder.AddComponentParameter(1, nameof(LayoutView.Layout), DefaultLayout);
        builder.AddComponentParameter(2, nameof(LayoutView.ChildContent), content);
        builder.CloseComponent();
    };

    private sealed class Rules : AuthorizeViewCore
    {
        private static readonly IAuthorizeData[] SignedIn = [new AuthorizeAttribute()];

        [Parameter]
        public Type PageType { get; set; } = default!;

        protected override IAuthorizeData[]? GetAuthorizeData()
        {
            var attributes = PageType.GetCustomAttributes(inherit: true);

            if (attributes.OfType<IAllowAnonymous>().Any())
                return null;

            // The base class takes only IAuthorizeData. Without this, the rule would be ignored.
            if (attributes.FirstOrDefault(x => x is IAuthorizationRequirementData and not IAuthorizeData) is { } ignored)
                throw new NotSupportedException($"{ignored.GetType()} on {PageType} must derive from {nameof(AuthorizeAttribute)}.");

            var rules = attributes.OfType<IAuthorizeData>().ToArray();
            return rules.Length > 0 ? rules : SignedIn;
        }
    }
}
