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

    // A row without chips is 36.8px and a row with tag chips 44.8px. The tallest row, 53px, is the Russian name
    // "Анна Сергеевна Иванова": it wraps to two lines. Chips and wrapped text both make rows taller (C2.A1).
    public const double TallestRow = 53.0;
    public const double ShortestRow = 36.8;

    // The list has 50 rows a page, so it scrolls inside a box of 65% of the screen height. This many rows fit in it.
    public const int RowsInFold = 9;

    public const double TextField = 48;     // Text variant, margin None
    public const double FilledField = 56;   // Filled, margin None
    public const double OutlinedField = 56; // Outlined, margin None
    public const double OutlinedDense = 40; // Outlined, margin Dense
    public const double OutlinedNormal = 56;

    // The 14-field sample form on the form page, three fields a row.
    public const double SampleForm = 606;
}
