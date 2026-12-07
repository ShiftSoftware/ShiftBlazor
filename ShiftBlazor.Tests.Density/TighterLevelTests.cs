using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// In Balanced and Compact, each part is as tall as its token. A test is skipped until the plan task that adds
/// its rule; the skip reason names that task. Remove the skip in the same change as the rule.
/// </summary>
[Collection(ViewerCollection.Name)]
public class TighterLevelTests(ViewerFixture viewer)
{
    private const double Tolerance = 0.5;

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task AppBarIsTheAppBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.AppBar, Tokens.AppBar);

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task FindBarIsTheFindBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.FindBar, Tokens.FindBar);

    [Theory(Skip = "C2.B adds the list toolbar rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task ListToolbarIsTheBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.ListToolbar, Tokens.Bar);

    [Theory(Skip = "C2.A1 adds the grid row rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task EveryRowIsTheRowToken(string level)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady);
        var row = await page.TokenPixelsAsync(Tokens.Row);

        // Rows with chips must not grow: every row has the same height, so virtual scrolling can count rows.
        Assert.Equal(row, await page.TallestRowAsync(), Tolerance);
        Assert.Equal(row, await page.ShortestRowAsync(), Tolerance);
        Assert.Equal(row, await page.HeightAsync(Selectors.HeaderRow), Tolerance);
    }

    [Theory(Skip = "C2.A1 adds the grid row rule; the plan expects 17 rows in Balanced and 20 in Compact")]
    [InlineData("balanced", 17)]
    [InlineData("compact", 20)]
    public async Task RowsInTheFold(string level, int expected)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady);

        Assert.True(await page.RowsInFoldAsync() >= expected);
    }

    [Theory(Skip = "C2.B adds the pager rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task PagerIsThePagerToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.Pager, Tokens.Pager);

    [Theory(Skip = "C4.A3 adds the nav link rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task NavLinkIsTheNavLinkToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.NavLink, Tokens.NavLink);

    [Theory(Skip = "C4.C1 adds the tab rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task TabIsTheTabToken(string level) =>
        await AssertHeightIsToken(level, Selectors.SurfacesPage, Selectors.SurfacesReady, Selectors.Tab, Tokens.Tab);

    [Theory(Skip = "C3.A1 adds the field rule")]
    [InlineData("balanced", "outlined-none")]
    [InlineData("balanced", "filled-none")]
    [InlineData("compact", "outlined-none")]
    [InlineData("compact", "filled-none")]
    public async Task FieldIsTheControlToken(string level, string group) =>
        await AssertHeightIsToken(level, Selectors.FormPage, Selectors.FormReady, Selectors.Field(group), Tokens.Control);

    private async Task AssertHeightIsToken(string level, string path, string ready, string selector, string token)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, level, ready);

        Assert.Equal(await page.TokenPixelsAsync(token), await page.HeightAsync(selector), Tolerance);
    }
}
