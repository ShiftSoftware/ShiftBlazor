using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Services;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.FileExplorer;

/// <summary>
/// The sizes FileExplorer takes from the density level: the row height that virtual scrolling uses, and the button
/// size. The browser tests (ShiftBlazor.Tests.Density) measure the rows themselves. They cannot check the row height
/// for virtual scrolling well: after each scroll, Blazor's Virtualize measures the drawn rows and uses that instead.
/// </summary>
public class FileExplorerDensityTests : ShiftBlazorTestContext
{
    // Makes the page show this level: the app's level is set, and shiftSetDensity in main.js answers with it.
    private void PageShows(UiDensity level)
    {
        JSInterop.Setup<string?>("shiftSetDensity", _ => true).SetResult(level.ToString().ToLowerInvariant());

        // A factory: bUnit accepts no new service after the first one has been read.
        Services.AddScoped(services => new SettingManager(
            services.GetRequiredService<ISyncLocalStorageService>(),
            services.GetRequiredService<NavigationManager>(),
            null,
            JSInterop.JSRuntime,
            config =>
            {
                config.BaseAddress = BaseUrl;
                config.Density = level;
            }));
    }

    private ShiftSoftware.ShiftBlazor.Components.FileExplorer RenderExplorer() =>
        Render<ShiftSoftware.ShiftBlazor.Components.FileExplorer>(p => p.Add(x => x.BaseUrl, BaseUrl)).Instance;

    [Fact]
    public void ComfortableKeepsItsSizes()
    {
        PageShows(UiDensity.Comfortable);

        var explorer = RenderExplorer();

        // MudBlazor's default row height for virtual scrolling, and large buttons (the explorer is not Dense): the
        // sizes from before density existed.
        Assert.Equal(50f, explorer.ItemSize);
        Assert.Equal(Size.Large, explorer.IconSize);
    }

    [Theory]
    [InlineData(UiDensity.Balanced, 33f)]
    [InlineData(UiDensity.Compact, 25f)]
    public void TighterLevelsUseTheRowHeightAndSmallButtons(UiDensity level, float row)
    {
        PageShows(level);

        var explorer = RenderExplorer();

        Assert.Equal(row, explorer.ItemSize);
        Assert.Equal(Size.Small, explorer.IconSize);
    }
}
