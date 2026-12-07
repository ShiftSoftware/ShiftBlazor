namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>The tokens in ShiftBlazor's density.css. Their names are public API: apps may override them.</summary>
public static class Tokens
{
    public const string Bar = "--shift-density-bar";
    public const string Row = "--shift-density-row";
    public const string CellBlock = "--shift-density-cell-block";
    public const string CellInline = "--shift-density-cell-inline";
    public const string DataFont = "--shift-density-data-font";
    public const string InputFont = "--shift-density-input-font";
    public const string Control = "--shift-density-control";
    public const string FieldGap = "--shift-density-field-gap";
    public const string FormPadBlock = "--shift-density-form-pad-block";
    public const string FormPadInline = "--shift-density-form-pad-inline";
    public const string PagePad = "--shift-density-page-pad";
    public const string Pager = "--shift-density-pager";
    public const string Tab = "--shift-density-tab";
    public const string NavLink = "--shift-density-nav-link";
    public const string TargetMin = "--shift-density-target-min";

    // Two tokens that existed before density.css. Each level sets them too.
    public const string FindBar = "--shift-list-find-bar-height";
    public const string AppBar = "--mud-appbar-height";

    /// <summary>The tokens that only density.css sets. Comfortable must leave all of them unset.</summary>
    public static readonly string[] DensityOnly =
    [
        Bar, Row, CellBlock, CellInline, DataFont, InputFont, Control, FieldGap,
        FormPadBlock, FormPadInline, PagePad, Pager, Tab, NavLink, TargetMin,
    ];

    /// <summary>Every token that each tighter level (Balanced, Compact) must set.</summary>
    public static readonly string[] All = [.. DensityOnly, FindBar, AppBar];
}
