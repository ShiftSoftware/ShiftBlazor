using Microsoft.AspNetCore.Components;

namespace ShiftBlazor.Tests.Viewer.Pages.Density;

public static class DensityLinks
{
    // The current page with ?density=<level>, which saves the level as the user's choice. A link to it must load the
    // page again, because ShiftBlazor reads the level only when the app starts. Give the link Target="_top": Blazor
    // handles every click on a link without a target or with "_self" inside the app, which changes only the address.
    // It leaves "_top" to the browser, and in a normal tab "_top" is the same tab, so the browser loads the page.
    public static string ForLevel(NavigationManager nav, string level)
    {
        var path = new Uri(nav.Uri).AbsolutePath;
        return $"{path}?density={Uri.EscapeDataString(level)}";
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
