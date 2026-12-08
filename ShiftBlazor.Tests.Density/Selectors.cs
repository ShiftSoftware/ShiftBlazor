namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>The demo pages and the elements the tests measure on them.</summary>
public static class Selectors
{
    public const string ListPage = "density/list";
    public const string FormPage = "density/form";
    public const string SurfacesPage = "density/surfaces";
    public const string ShellPage = "density/shell";

    // An element that each page has only after it has drawn its content.
    public const string ListReady = ".mud-table-body tr td";
    public const string FormReady = "[data-density-group] .mud-input-control";
    public const string SurfacesReady = ".mud-tab";
    public const string ShellReady = ".mud-nav-link";

    public const string AppBar = ".mud-appbar";
    public const string ListToolbar = ".shift-toolbar-header";
    public const string FindBar = ".shift-list-find-bar";
    public const string HeaderRow = ".mud-table-head tr";
    public const string Pager = ".mud-table-pagination";
    public const string NavLink = ".mud-nav-link";
    public const string Tab = ".mud-tab";

    /// <summary>The 14-field sample form at the top of the form page.</summary>
    public const string SampleForm = "[data-density-group='sample-form']";

    /// <summary>The first field of a group on the form page, for example "outlined-none".</summary>
    public static string Field(string group) => $"[data-density-group='{group}'] .mud-input-control";
}
