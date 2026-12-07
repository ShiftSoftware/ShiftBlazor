using Microsoft.AspNetCore.Components;

namespace ShiftBlazor.Tests.Viewer.Pages.Density;

public static class DensityLinks
{
    // The current page without its query string, with ?density=<level> added when a level is given.
    // A link to it must load the page again (Target="_self"), because index.html sets the level only when the page starts.
    public static string ForLevel(NavigationManager nav, string? level)
    {
        var path = new Uri(nav.Uri).AbsolutePath;
        return level == null ? path : $"{path}?density={level}";
    }

    // Another demo page with the same ?density= as the current page. The page loads without a reload and keeps
    // the level it started with, so the address must keep saying which level that is.
    public static string ForPage(NavigationManager nav, string page)
    {
        var level = System.Web.HttpUtility.ParseQueryString(new Uri(nav.Uri).Query)["density"];
        return level == null ? page : $"{page}?density={level}";
    }
}
