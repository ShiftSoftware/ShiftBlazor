using ShiftSoftware.ShiftBlazor.Utils;

namespace ShiftSoftware.ShiftBlazor.Tests.Utils;

public class TagColorTests
{
    [Theory]
    [InlineData("#FFEB3B", "black")]
    [InlineData("#ff0", "black")]
    [InlineData("rgb(255, 235, 59)", "black")]
    [InlineData("#1565C0", "white")]
    [InlineData("#000000", "white")]
    [InlineData("var(--my-colour)", "white")]
    public void TheTextOfATagIsEasyToRead(string color, string text)
    {
        Assert.Equal($"background-color: {color}; color: {text};", ColorHelperClass.GetTagStyles(color));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void ATagWithoutAColourHasNoStyle(string? color) => Assert.Empty(ColorHelperClass.GetTagStyles(color));
}
