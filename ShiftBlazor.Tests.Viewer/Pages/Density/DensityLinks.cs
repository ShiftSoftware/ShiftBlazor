using Microsoft.AspNetCore.Components;

namespace ShiftBlazor.Tests.Viewer.Pages.Density;

public static class DensityLinks
{
    // The current page without its query string, with ?density=<level> added when a level is given.
    // A link to it must load the page again (Target="_self"), because index.html sets the level only when the page starts.
    public static string ForLevel(NavigationManager nav, string? level)
    {
        var path = new Uri(nav.Uri).AbsolutePath;
        return level == null ? path : $"{path}?density={Uri.EscapeDataString(level)}";
    }

    // Another page with the same ?density= as the current page, for example "density/list" or "density/shell#part".
    // The page loads without a reload and keeps the level it started with, so the address must keep saying which
    // level that is.
    public static string ForPage(NavigationManager nav, string page)
    {
        var level = System.Web.HttpUtility.ParseQueryString(new Uri(nav.Uri).Query)["density"];
        if (level == null)
            return page;

        var hash = page.IndexOf('#');
        var path = hash < 0 ? page : page[..hash];
        var fragment = hash < 0 ? "" : page[hash..];
        return $"{path}?density={Uri.EscapeDataString(level)}{fragment}";
    }
}
