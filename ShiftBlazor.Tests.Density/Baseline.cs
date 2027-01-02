namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// Comfortable sizes in px, measured on 7 Dec 2026 at 1366 × 768, on ShiftBlazor master d0e9bf9 with the density
/// demo pages and before any density rule existed. Comfortable must keep them (plan rule 1, milestone C1.M), and a
/// tighter level must be smaller.
/// </summary>
public static class Baseline
{
    public const double AppBar = 64;
    public const double ListToolbar = 48;
    public const double FindBar = 41;
    public const double HeaderRow = 39;
    public const double Pager = 52;
    public const double NavLink = 40;
    public const double Tab = 48;

    // A row without chips is 36.8px and a row with tag chips 44.8px: chips make rows taller (C2.A1). A long name
    // can wrap to two lines and make its row taller still, but whether it wraps depends on the fonts of the machine,
    // so no test depends on that row.
    public const double ChipRow = 44.8;
    public const double ShortestRow = 36.8;

    // The selection column and the ID column stay at the start side when the list scrolls sideways.
    public const int StickyColumns = 2;

    // The list has 50 rows a page, so it scrolls inside a box of 65% of the screen height. This many rows fit in it.
    public const int RowsInFold = 9;

    // The column editor (measured 9 Dec 2026, before its density rules): the header row is 33px, and the selection row
    // and the column rows are 39px, because each holds two MudSwitches of 38px. Each switch is 38px to click.
    public const double ColumnEditorHeaderRow = 33;
    public const double ColumnEditorRow = 39;
    public const double ColumnEditorSwitch = 38;

    // The spinner that replaces the list's export button while a file is made (measured 10 Dec 2026, before its
    // density rule): MudBlazor's medium spinner, 40px, with the "pa-2" class. The button is 48px, so the buttons
    // beside it move 8px while a file is made. That is how Comfortable has always looked, so it stays.
    public const double ExportSpinner = 40;

    // The file explorer (measured 10 Dec 2026, before its density rules). Its title bar is a normal toolbar (64px),
    // the path bar and the bottom bar are dense toolbars (48px). Its virtual scrolling expects 50px rows (MudBlazor's
    // default), although a file row is 38px once Google's icon stylesheet has loaded: the scroll area is too long.
    // Comfortable keeps this; a fix would change Comfortable (a question for the plan's owner).
    public const double FilesTitleBar = 64;
    public const double FilesPathBar = 48;
    public const double FilesBottomBar = 48;
    public const double FilesItemSize = 50;

    public const double TextField = 48;     // Text variant, margin None
    public const double FilledField = 56;   // Filled, margin None
    public const double OutlinedField = 56; // Outlined, margin None
    public const double OutlinedDense = 40; // Outlined, margin Dense
    public const double OutlinedNormal = 56;
    // Measured 11 Dec 2026, before the field rules (C3.A1).
    public const double TextDense = 45;     // Text, margin Dense
    public const double FilledDense = 48;   // Filled, margin Dense
    // The list's find box: main.css makes it 31px with 14px text in every level, smaller than its find bar.
    public const double FindBox = 31;

    // Measured 2 Jan 2027 on MudBlazor 9.16, before the rules for choices and icon buttons in fields (C3.A2).
    // Check boxes and radio buttons: a 24px icon with 12px padding, or 4px with Dense. A medium switch: 38 × 58px.
    // The icon buttons in fields (a picker's button, the autocomplete arrow): a 24px icon with 12px padding, so they
    // reach outside a field that is less than 48px tall.
    public const double Choice = 48;
    public const double DenseChoice = 32;
    public const double SwitchHeight = 38;
    public const double SwitchWidth = 58;
    public const double FieldButton = 48;

    // The 14-field sample form on the form page, three fields a row.
    public const double SampleForm = 606;
}
