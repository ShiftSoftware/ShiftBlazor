using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using ShiftSoftware.ShiftBlazor.Components;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Services;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Settings;

/// <summary>The Settings dialog has a density choice. It shows the current level and saves the user's pick.</summary>
public class SettingsDensityTests : ShiftBlazorTestContext
{
    private async Task<IRenderedComponent<IncludeMudProviders>> ShowAsync()
    {
        var host = Render<IncludeMudProviders>();
        var dialogService = Services.GetRequiredService<IDialogService>();
        await host.InvokeAsync(() => dialogService.ShowAsync<ShiftSoftware.ShiftBlazor.Components.Settings>());
        return host;
    }

    private static IRenderedComponent<MudSelect<UiDensity>> DensitySelect(IRenderedComponent<IncludeMudProviders> host) =>
        host.FindComponent<MudSelect<UiDensity>>();

    [Fact]
    public async Task ShowsTheCurrentLevel()
    {
        Services.GetRequiredService<SettingManager>().SetDensity(UiDensity.Balanced);

        var host = await ShowAsync();

        Assert.Equal(UiDensity.Balanced, DensitySelect(host).Instance.Value);
    }

    [Fact]
    public async Task PickingALevelSavesTheUserChoice()
    {
        var host = await ShowAsync();
        var settings = Services.GetRequiredService<SettingManager>();

        await host.InvokeAsync(() => DensitySelect(host).Instance.ValueChanged.InvokeAsync(UiDensity.Compact));

        Assert.Equal(UiDensity.Compact, settings.GetDensity());
        Assert.Equal(UiDensity.Compact, DensitySelect(host).Instance.Value);
        // Saved in the browser, not only in memory.
        var saved = (string)JSInterop.Invocations["localStorage.setItem"].Last().Arguments[1]!;
        Assert.Contains("\"Density\":2", saved);
    }

    [Fact]
    public async Task ExplainsTheTouchRule()
    {
        var host = await ShowAsync();

        // The note comes from the Blazor resource file (DensityTouchNote).
        Assert.Contains("Touch screens always use Comfortable.", host.Markup);
    }
}
