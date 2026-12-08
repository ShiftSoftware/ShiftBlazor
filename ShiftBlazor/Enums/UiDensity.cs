namespace ShiftSoftware.ShiftBlazor.Enums;

/// <summary>
/// How tightly the UI is laid out. The level is set on the html element as data-shift-density, and density.css
/// reads it. The numbers are stored in the user's settings, so they must not change.
/// </summary>
public enum UiDensity
{
    /// <summary>The look before density levels existed. No density rule applies.</summary>
    Comfortable = 0,

    /// <summary>A little tighter than Comfortable.</summary>
    Balanced = 1,

    /// <summary>The tightest level, for dashboards with many rows and fields.</summary>
    Compact = 2,
}
