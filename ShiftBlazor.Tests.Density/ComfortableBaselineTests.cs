using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// Comfortable is today's look, and it must not change (plan rule 1, milestone C1.M). The numbers below were
/// measured on 7 Dec 2026 at 1366 × 768, on ShiftBlazor master d0e9bf9 with the density demo pages, before any
/// density rule existed. A test that fails here means a density rule reaches Comfortable.
/// </summary>
[Collection(ViewerCollection.Name)]
public class ComfortableBaselineTests(ViewerFixture viewer)
{
    private const double Tolerance = 0.5;

    [Theory]
    [InlineData(Selectors.AppBar, 64)]
    [InlineData(Selectors.ListToolbar, 48)]
    [InlineData(Selectors.FindBar, 41)]
    [InlineData(Selectors.HeaderRow, 39)]
    [InlineData(Selectors.Pager, 52)]
    [InlineData(Selectors.NavLink, 40)]
    public async Task ListPageSizes(string selector, double expected)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "comfortable", Selectors.ListReady);

        Assert.Equal(expected, await page.HeightAsync(selector), Tolerance);
    }

    [Fact]
    public async Task ListRows()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "comfortable", Selectors.ListReady);

        // A row with tag chips is 44.8px and a row without chips 36.8px: the chips make the row taller.
        Assert.Equal(44.8, await page.TallestRowAsync(), Tolerance);
        Assert.Equal(36.8, await page.ShortestRowAsync(), Tolerance);
        Assert.Equal(12, await page.RowsInFoldAsync());
    }

    [Theory]
    [InlineData("text-none", 48)]
    [InlineData("filled-none", 56)]
    [InlineData("outlined-none", 56)]
    [InlineData("outlined-dense", 40)]
    [InlineData("outlined-normal", 56)]
    public async Task FieldHeights(string group, double expected)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, "comfortable", Selectors.FormReady);

        Assert.Equal(expected, await page.HeightAsync(Selectors.Field(group)), Tolerance);
    }

    [Fact]
    public async Task TabHeight()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.SurfacesPage, "comfortable", Selectors.SurfacesReady);

        Assert.Equal(48, await page.HeightAsync(Selectors.Tab), Tolerance);
    }
}
