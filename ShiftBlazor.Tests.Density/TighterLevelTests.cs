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
    private const double Minimum = 24;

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

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task ListToolbarIsTheBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.ListToolbar, Tokens.Bar, Baseline.ListToolbar);

    [Theory]
    [InlineData("balanced", Selectors.ListPage)]
    [InlineData("compact", Selectors.ListPage)]
    [InlineData("balanced", Selectors.ListWithButtonsPage)]
    [InlineData("compact", Selectors.ListWithButtonsPage)]
    public async Task EveryRowIsTheRowToken(string level, string path)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, level, Selectors.ListReady);
        var row = await page.TokenPixelsAsync(Tokens.Row);

        // The buttons page must really have its buttons, or this test would check plain rows twice.
        if (path == Selectors.ListWithButtonsPage)
            Assert.True(await page.Page.Locator(Selectors.RowButton).CountAsync() > 0, "The list has no View or Print buttons.");

        // Rows with chips must not grow: every row has the same height, so virtual scrolling can count rows.
        Assert.True(row < Baseline.ShortestRow, $"The row token is {row}px, not smaller than Comfortable.");
        Assert.Equal(row, await page.TallestRowAsync(), Tolerance);
        Assert.Equal(row, await page.ShortestRowAsync(), Tolerance);
        Assert.Equal(row, await page.HeightAsync(Selectors.HeaderRow), Tolerance);
    }

    // The demo list scrolls inside a box of 65% of the screen height, less the find bar: 463px at 1366 x 768 with
    // a 36px find bar. Under the header row, that box holds 17 rows of 25px in Compact, where Comfortable holds 9.
    // The Balanced values are not final (C0.A3), so Balanced only has to show more rows than Comfortable. The plan's
    // 17 and 20 rows were measured on a list without its own scroll box, where the whole screen height counts.
    [Fact]
    public async Task CompactShows17RowsInTheFold()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "compact", Selectors.ListReady);

        Assert.Equal(17, await page.RowsInFoldAsync());
    }

    [Fact]
    public async Task BalancedShowsMoreRowsInTheFold()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "balanced", Selectors.ListReady);

        Assert.True(await page.RowsInFoldAsync() > Baseline.RowsInFold);
    }

    // The column editor is a popover outside the list (plan step C2.B1). Every row of it is one row token tall.
    // Its switches stay 24px or more to click and stay inside their rows: a switch that reaches into the next row
    // can take that row's clicks, and one below the last row makes the column list scroll.
    [Theory]
    [InlineData("balanced", false)]
    [InlineData("compact", false)]
    [InlineData("balanced", true)]
    [InlineData("compact", true)]
    public async Task ColumnEditorRowsAreTheRowToken(string level, bool rightToLeft)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady, rightToLeft);
        var row = await page.TokenPixelsAsync(Tokens.Row);
        await page.OpenColumnEditorAsync();
        var rows = await page.HeightsAsync(Selectors.ColumnEditorRow);
        var switches = await page.HeightsAsync(Selectors.ColumnEditorSwitch);
        var outside = await page.OutsideContainerAsync(Selectors.ColumnEditorSwitch, ".d-flex.flex-row");

        // The header row, the selection row and at least one column row.
        Assert.True(rows.Length >= 3, $"The column editor has {rows.Length} rows.");
        Assert.True(row < Baseline.ColumnEditorRow, $"The row token is {row}px, not smaller than the editor's column rows in Comfortable.");
        Assert.All(rows, height => Assert.Equal(row, height, Tolerance));
        Assert.NotEmpty(switches);
        Assert.All(switches, height => Assert.True(height >= Minimum - Tolerance, $"A switch is {height}px tall, less than {Minimum}px to click."));
        Assert.True(outside.Length == 0, $"Switches reach outside their rows: {string.Join(", ", outside)}");
    }

    [Theory]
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

    // The plan measured a 14-field form at 708px today, 533px in Balanced and 501px in Compact. The demo form has a
    // different layout, so the test keeps the same shares of the Comfortable height, within 5% (milestone C3.M).
    [Theory(Skip = "C3.C adds the form rules")]
    [InlineData("balanced", 533.0 / 708)]
    [InlineData("compact", 501.0 / 708)]
    public async Task SampleFormShrinksAsPlanned(string level, double share)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, level, Selectors.FormReady);
        var expected = Baseline.SampleForm * share;

        Assert.InRange(await page.HeightAsync(Selectors.SampleForm), expected * 0.95, expected * 1.05);
    }

    private async Task AssertHeightIsToken(string level, string path, string ready, string selector, string token, double comfortable)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, level, ready);
        var height = await page.HeightAsync(selector);

        Assert.True(height < comfortable - Tolerance, $"{selector} is {height}px in {level}, not smaller than {comfortable}px in Comfortable.");
        Assert.Equal(await page.TokenPixelsAsync(token), height, Tolerance);
    }
}
