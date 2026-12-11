namespace ShiftSoftware.ShiftBlazor.Enums;

/// <summary>Sizes from density.css that C# code needs, for example to tell virtual scrolling how tall a row is.</summary>
internal static class UiDensitySizes
{
    /// <summary>
    /// The row height of a level in px: the default value of the --shift-density-row token in density.css.
    /// Every row of a Balanced or Compact list or file explorer is exactly this tall, so virtualization can count
    /// rows. A unit test (ShiftListDensityTests) reads density.css and checks that these numbers match it. A host
    /// that overrides the token does not change these numbers: virtualization then starts from this estimate and
    /// corrects it after it has measured the first rows. Comfortable has no row token: its rows are as tall as
    /// their content, as before density existed.
    /// </summary>
    internal static float? RowHeight(UiDensity density) => density switch
    {
        UiDensity.Balanced => 33f,
        UiDensity.Compact => 25f,
        _ => null,
    };
}
