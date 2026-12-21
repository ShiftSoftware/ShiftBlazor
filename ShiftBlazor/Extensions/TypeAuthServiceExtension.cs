using ShiftSoftware.TypeAuth.Core;
using ShiftSoftware.TypeAuth.Core.Actions;

namespace ShiftSoftware.ShiftBlazor.Extensions;

internal static class TypeAuthServiceExtension
{
    /// <summary>
    /// "May the user see this?" for a list, a menu link or a menu group.
    /// A <see cref="BooleanAction"/> is a yes/no right. TypeAuth stores "yes" as Maximum, and the server
    /// checks it with <see cref="ITypeAuthService.CanAccess(BooleanAction)"/>. So for a boolean action only
    /// CanAccess counts: Read, Write or Delete copied from a parent node do not count.
    /// For every other action, the user may see it when they have one of <paramref name="otherAccess"/>.
    /// </summary>
    internal static bool CanSee(this ITypeAuthService typeAuthService, TypeAuth.Core.Actions.Action action, params Access[] otherAccess)
    {
        if (action is BooleanAction booleanAction)
            return typeAuthService.CanAccess(booleanAction);

        return otherAccess.Any(access => typeAuthService.Can(action, access));
    }
}
