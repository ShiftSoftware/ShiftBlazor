using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace ShiftSoftware.ShiftBlazor.Components;

public partial class AuthorizedMudNavLink : MudNavLink
{
    [Inject] internal TypeAuth.Core.ITypeAuthService TypeAuthService { get; set; } = default!;
    /// <summary>
    /// The right that the user needs to see the link. For a normal action the user needs Read, Write or Delete.
    /// For a <see cref="TypeAuth.Core.Actions.BooleanAction"/> (a yes/no right) the user needs "yes", checked with CanAccess, the same as the server.
    /// </summary>
    [Parameter]
    public TypeAuth.Core.Actions.Action? TypeAuthAction { get; set; }
}
