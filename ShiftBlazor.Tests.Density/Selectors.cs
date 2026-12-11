namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>The demo pages and the elements the tests measure on them.</summary>
public static class Selectors
{
    public const string ListPage = "density/list";
    /// <summary>The same list with the View and Print buttons in every row. Not in the Comfortable baseline.</summary>
    public const string ListWithButtonsPage = "density/list/buttons";
    /// <summary>The same list with a fixed height: the screen height less 200px. Not in the Comfortable baseline.</summary>
    public const string ListWithHeightPage = "density/list/height";
    /// <summary>The same list with a State column: an icon, body2 and body1 text and a small button, with a spinner in
    /// every third row. Not in the Comfortable baseline.</summary>
    public const string ListWithContentPage = "density/list/content";
    public const string FormPage = "density/form";
    public const string SurfacesPage = "density/surfaces";
    public const string ShellPage = "density/shell";
    /// <summary>The file explorer in its detailed view, 300 files, 400px high (so its grid scrolls virtually).</summary>
    public const string FilesPage = "density/files";
    public const int FilesCount = 300;

    // An element that each page has only after it has drawn its content.
    public const string ListReady = ".mud-table-body tr td";
    public const string FilesReady = ".file-explorer .mud-table-body tr td";

    // The file explorer's parts: its title bar with the buttons, the bar with the folder path and the search box,
    // the bar at the bottom, the scroll box of its grid, and the icon in front of each file name.
    public const string FilesTitleBar = ".file-explorer > .mud-toolbar.shift-toolbar-header";
    public const string FilesPathBar = ".file-explorer .main-window > .mud-toolbar";
    public const string FilesBottomBar = ".file-explorer > .mud-toolbar:not(.shift-toolbar-header)";
    public const string FilesScrollBox = ".file-explorer .mud-table-container";
    public const string FileIcon = ".file-explorer .mud-table-body td:first-child .material-symbols-outlined";
    /// <summary>The footer of a MudDataGrid. It is always there, and empty unless the grid has a footer.</summary>
    public const string TableFoot = ".mud-table-foot";
    public const string FormReady = "[data-density-group] .mud-input-control";
    public const string SurfacesReady = ".mud-tab";
    public const string ShellReady = ".mud-nav-link";

    public const string AppBar = ".mud-appbar";
    public const string ListToolbar = ".shift-toolbar-header";
    public const string FindBar = ".shift-list-find-bar";
    /// <summary>The list's find box, inside the find bar. main.css gives it its own smaller size.</summary>
    public const string FindBox = ".shift-list-find .mud-input-control";
    public const string HeaderRow = ".mud-table-head tr";
    public const string Pager = ".mud-table-pagination";
    public const string NavLink = ".mud-nav-link";
    public const string Tab = ".mud-tab";
    public const string RowButton = ".mud-table-body .mud-table-cell .mud-button-root.mud-button";
    public const string RowBodyText = ".mud-table-body .mud-table-cell .mud-typography-body2";
    public const string RowBody1Text = ".mud-table-body .mud-table-cell .mud-typography-body1";
    public const string RowSpinner = ".mud-table-body .mud-table-cell .mud-progress-circular";

    /// <summary>The list toolbar's export button, and the spinner that replaces it while a file is made.</summary>
    public const string ExportButton = ".shift-toolbar-header button[aria-label='Export as CSV']";
    public const string ExportSpinner = ".shift-toolbar-header .mud-progress-circular";

    /// <summary>The list toolbar's button that opens the column editor.</summary>
    public const string ColumnEditorButton = ".shift-toolbar-header button[aria-label='Edit Columns']";
    /// <summary>The rows of the open column editor: its header row, the selection row and one row for each column.</summary>
    public const string ColumnEditorRow = ".mud-popover-open.shift-column-editor .d-flex.flex-row";
    /// <summary>The column rows only, inside the editor's drop zone. They render after the header row.</summary>
    public const string ColumnEditorColumnRow = ".mud-popover-open.shift-column-editor .mud-drop-item .d-flex.flex-row";
    /// <summary>The switches of the open column editor. The whole label is the area a click toggles.</summary>
    public const string ColumnEditorSwitch = ".mud-popover-open.shift-column-editor .mud-switch";

    /// <summary>The 14-field sample form at the top of the form page.</summary>
    public const string SampleForm = "[data-density-group='sample-form']";

    /// <summary>The first field of a group on the form page, for example "outlined-none".</summary>
    public static string Field(string group) => $"[data-density-group='{group}'] .mud-input-control";
}
