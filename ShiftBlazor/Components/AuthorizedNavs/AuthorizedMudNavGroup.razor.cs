using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace ShiftSoftware.ShiftBlazor.Components;

public partial class AuthorizedMudNavGroup : MudNavGroup
{
    [Inject] internal TypeAuth.Core.ITypeAuthService TypeAuthService { get; set; } = default!;
    /// <summary>
    /// The right that the user needs to see the group (one of these rights is enough). For a normal action the user needs Read, Write or Delete.
    /// For a <see cref="TypeAuth.Core.Actions.BooleanAction"/> (a yes/no right) the user needs "yes", checked with CanAccess, the same as the server.
    /// </summary>
    [Parameter]
    public List<TypeAuth.Core.Actions.Action>? TypeAuthActions { get; set; }
}
