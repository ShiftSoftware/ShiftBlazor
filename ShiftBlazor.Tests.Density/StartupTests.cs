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
}
