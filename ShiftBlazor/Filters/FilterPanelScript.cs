using Microsoft.JSInterop;
using System.Reflection;

namespace ShiftSoftware.ShiftBlazor.Filters;

/// <summary>
/// Loads wwwroot/filterPanel.js. Its address carries the package version ("?v=..."), so after an update every browser
/// fetches the new file instead of reusing an old copy from its cache. (main.js has one fixed address, set by each app,
/// so a browser can keep an old copy of it after an update.)
/// </summary>
internal static class FilterPanelScript
{
    private static readonly string Version =
        typeof(FilterPanelScript).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(FilterPanelScript).Assembly.GetName().Version?.ToString()
        ?? "0";

    /// <summary>Relative to the page's base address, like the apps' own "_content/ShiftSoftware.ShiftBlazor/main.js".</summary>
    internal static readonly string Path = "./_content/ShiftSoftware.ShiftBlazor/filterPanel.js?v=" + Uri.EscapeDataString(Version);

    /// <summary>The loaded file, or null when it can't be loaded (the panel then works without it: rows of chips are
    /// cut off at their end instead of ending in "+N").</summary>
    internal static async Task<IJSObjectReference?> ImportAsync(IJSRuntime js)
    {
        try
        {
            return await js.InvokeAsync<IJSObjectReference>("import", Path);
        }
        catch (Exception e) when (e is JSException or JSDisconnectedException or TaskCanceledException or InvalidOperationException)
        {
            return null;
        }
    }
}
