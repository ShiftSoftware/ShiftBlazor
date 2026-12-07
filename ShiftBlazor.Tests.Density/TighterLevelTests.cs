using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// In Balanced and Compact, each part is as tall as its token and smaller than in Comfortable. The second check
/// matters: when a level does not set a token, the token falls back to the Comfortable value, and the part would
/// match it without anything getting smaller.
/// A test is skipped until the plan task that adds its rule; the skip reason names that task. Remove the skip in
/// the same change as the rule.
/// </summary>
[Collection(ViewerCollection.Name)]
public class TighterLevelTests(ViewerFixture viewer)
{
    private const double Tolerance = 0.5;

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task AppBarIsTheAppBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.AppBar, Tokens.AppBar, Baseline.AppBar);

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task FindBarIsTheFindBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.FindBar, Tokens.FindBar, Baseline.FindBar);

    [Theory(Skip = "C2.B adds the list toolbar rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task ListToolbarIsTheBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.ListToolbar, Tokens.Bar, Baseline.ListToolbar);

    [Theory(Skip = "C2.A1 adds the grid row rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task EveryRowIsTheRowToken(string level)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady);
        var row = await page.TokenPixelsAsync(Tokens.Row);

        // Rows with chips must not grow: every row has the same height, so virtual scrolling can count rows.
        Assert.True(row < Baseline.ShortestRow, $"The row token is {row}px, not smaller than Comfortable.");
        Assert.Equal(row, await page.TallestRowAsync(), Tolerance);
        Assert.Equal(row, await page.ShortestRowAsync(), Tolerance);
        Assert.Equal(row, await page.HeightAsync(Selectors.HeaderRow), Tolerance);
    }

    [Theory(Skip = "C2.A1 adds the grid row rule. Set the counts then: the plan's 17 and 20 were measured on a list without its own scroll box")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task MoreRowsInTheFold(string level)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady);

        Assert.True(await page.RowsInFoldAsync() > Baseline.RowsInFold);
    }

    [Theory(Skip = "C2.B adds the pager rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task PagerIsThePagerToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.Pager, Tokens.Pager, Baseline.Pager);

    [Theory(Skip = "C4.A3 adds the nav link rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task NavLinkIsTheNavLinkToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.NavLink, Tokens.NavLink, Baseline.NavLink);

    [Theory(Skip = "C4.C1 adds the tab rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task TabIsTheTabToken(string level) =>
        await AssertHeightIsToken(level, Selectors.SurfacesPage, Selectors.SurfacesReady, Selectors.Tab, Tokens.Tab, Baseline.Tab);

    [Theory(Skip = "C3.A1 adds the field rule")]
    [InlineData("balanced", "outlined-none", Baseline.OutlinedField)]
    [InlineData("balanced", "filled-none", Baseline.FilledField)]
    [InlineData("compact", "outlined-none", Baseline.OutlinedField)]
    [InlineData("compact", "filled-none", Baseline.FilledField)]
    public async Task FieldIsTheControlToken(string level, string group, double comfortable) =>
        await AssertHeightIsToken(level, Selectors.FormPage, Selectors.FormReady, Selectors.Field(group), Tokens.Control, comfortable);

    private async Task AssertHeightIsToken(string level, string path, string ready, string selector, string token, double comfortable)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, level, ready);
        var height = await page.HeightAsync(selector);

        Assert.True(height < comfortable - Tolerance, $"{selector} is {height}px in {level}, not smaller than {comfortable}px in Comfortable.");
        Assert.Equal(await page.TokenPixelsAsync(token), height, Tolerance);
    }
}
