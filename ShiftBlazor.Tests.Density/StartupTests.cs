using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// The level reaches the page through ShiftBlazor's SettingManager: the Viewer saves ?density= as the user's choice,
/// and SettingManager puts it on the html element when the app starts. Touch screens always get Comfortable.
/// </summary>
[Collection(ViewerCollection.Name)]
public class StartupTests(ViewerFixture viewer)
{
    [Theory]
    [InlineData("comfortable", null)]
    [InlineData("balanced", "balanced")]
    [InlineData("compact", "compact")]
    public async Task TheChosenLevelIsOnThePage(string level, string? expected)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ShellPage, level, Selectors.ShellReady);

        Assert.Equal(expected, await page.LevelOnPageAsync());
    }

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task ATouchScreenGetsComfortable(string level)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ShellPage, level, Selectors.ShellReady, touch: true);

        Assert.Null(await page.LevelOnPageAsync());
        Assert.Equal(Baseline.AppBar, await page.HeightAsync(Selectors.AppBar), 0.5);
    }

    [Fact]
    public async Task TheChoiceStaysForTheNextPage()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ShellPage, "compact", Selectors.ShellReady);

        // A full load of another page without ?density= keeps the saved choice.
        await page.Page.GotoAsync($"{viewer.BaseUrl}/{Selectors.SurfacesPage}");
        await page.Page.WaitForSelectorAsync(Selectors.SurfacesReady, new() { Timeout = 60_000 });

        Assert.Equal("compact", await page.LevelOnPageAsync());
    }

    // The "Density level" links in the demo menu. ShiftBlazor reads the level only when the app starts, so a click
    // must load the page again; a page change inside the app would only change the address.
    [Theory]
    [InlineData("compact", "Comfortable", null)]
    [InlineData("comfortable", "Compact", "compact")]
    [InlineData("comfortable", "Balanced", "balanced")]
    public async Task ALevelLinkInTheMenuSwitchesTheLevel(string from, string link, string? expected)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, from, Selectors.ListReady);

        await page.Page.Locator(".mud-nav-link", new() { HasTextString = link }).First.ClickAsync();
        await page.Page.WaitForFunctionAsync(
            "expected => document.documentElement.getAttribute('data-shift-density') === expected",
            expected, new() { Timeout = 15_000 });

        // The list is drawn again at the new level.
        await page.Page.WaitForSelectorAsync(Selectors.ListReady, new() { Timeout = 60_000 });
        Assert.Equal(expected, await page.LevelOnPageAsync());
    }

    // The same three buttons are on the Viewer's start page (DensitySwitch).
    [Fact]
    public async Task ALevelButtonOnTheStartPageSwitchesTheLevel()
    {
        await using var page = await DensityPage.OpenAsync(viewer, "", "comfortable", "a.mud-button-root[href*='density=compact']");

        await page.Page.Locator("a.mud-button-root[href*='density=compact']").First.ClickAsync();
        await page.Page.WaitForFunctionAsync(
            "() => document.documentElement.getAttribute('data-shift-density') === 'compact'", null, new() { Timeout = 15_000 });

        Assert.Equal("compact", await page.LevelOnPageAsync());
    }
}
