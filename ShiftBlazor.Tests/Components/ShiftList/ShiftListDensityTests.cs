using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftBlazor.Tests.Viewer.Components.ShiftList;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Services;
using System.Text.RegularExpressions;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

/// <summary>
/// The sizes ShiftList takes from the density level: the row height that virtual scrolling uses, and the icon size.
/// The browser tests (ShiftBlazor.Tests.Density) measure the rows themselves.
/// </summary>
public class ShiftListDensityTests : ShiftBlazorTestContext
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

    private ShiftList<User> RenderList() =>
        Render<ShiftListTestLocalData>().FindComponent<ShiftList<User>>().Instance;

    [Fact]
    public void ComfortableKeepsItsSizes()
    {
        PageShows(UiDensity.Comfortable);

        var list = RenderList();

        // The test list is not Dense, so these are the sizes from before density existed.
        Assert.Equal(50f, list.EffectiveItemSize);
        Assert.Equal(Size.Large, list.IconSize);
    }

    [Theory]
    [InlineData(UiDensity.Balanced, 33f)]
    [InlineData(UiDensity.Compact, 25f)]
    public void TighterLevelsUseTheRowHeightAndSmallIcons(UiDensity level, float row)
    {
        PageShows(level);

        var list = RenderList();

        Assert.Equal(row, list.EffectiveItemSize);
        Assert.Equal(Size.Small, list.IconSize);
    }

    // Virtual scrolling must use the same row height as the CSS, or a fast scroll shows blank space. The C# numbers
    // are the defaults of the --shift-density-row token, so this test reads density.css and compares.
    [Theory]
    [InlineData(UiDensity.Balanced)]
    [InlineData(UiDensity.Compact)]
    public void RowHeightsMatchDensityCss(UiDensity level)
    {
        var css = File.ReadAllText(FindDensityCss());
        var block = Regex.Match(css, $@"html\[data-shift-density=""{level.ToString().ToLowerInvariant()}""\]\s*\{{(?<body>[^}}]*)\}}");
        Assert.True(block.Success, $"density.css has no block for {level}.");

        var row = Regex.Match(block.Groups["body"].Value, @"--shift-density-row:\s*(?<px>[\d.]+)px");
        Assert.True(row.Success, $"density.css does not set --shift-density-row for {level}.");

        Assert.Equal(float.Parse(row.Groups["px"].Value, System.Globalization.CultureInfo.InvariantCulture),
            ShiftSoftware.ShiftBlazor.Components.ShiftList<User>.DensityRowHeight(level));
    }

    // density.css is in the ShiftBlazor project, next to this test project.
    private static string FindDensityCss()
    {
        for (var dir = new DirectoryInfo(System.AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "ShiftBlazor", "wwwroot", "density.css");
            if (File.Exists(path))
                return path;
        }

        throw new FileNotFoundException("ShiftBlazor/wwwroot/density.css was not found above " + System.AppContext.BaseDirectory);
    }
}
