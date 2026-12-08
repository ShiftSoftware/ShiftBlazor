using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using ShiftSoftware.ShiftBlazor.Components;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Services;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Settings;

/// <summary>
/// The Settings dialog has a density choice: "App default", which follows the app's level, or one level, which the
/// user keeps even when the app's level changes later.
/// </summary>
public class SettingsDensityTests : ShiftBlazorTestContext
{
    private async Task<IRenderedComponent<IncludeMudProviders>> ShowAsync()
    {
        var host = Render<IncludeMudProviders>();
        var dialogService = Services.GetRequiredService<IDialogService>();
        await host.InvokeAsync(() => dialogService.ShowAsync<ShiftSoftware.ShiftBlazor.Components.Settings>());
        return host;
    }

    // The density select is the only string select whose value is "AppDefault" or a level name.
    private static readonly string[] DensityValues = ["AppDefault", .. Enum.GetNames<UiDensity>()];

    private static IRenderedComponent<MudSelect<string>> DensitySelect(IRenderedComponent<IncludeMudProviders> host) =>
        host.FindComponents<MudSelect<string>>().Single(select => DensityValues.Contains(select.Instance.Value));

    private string SavedSettings() => (string)JSInterop.Invocations["localStorage.setItem"].Last().Arguments[1]!;

    [Fact]
    public async Task WithoutAChoiceShowsAppDefault()
    {
        var host = await ShowAsync();

        Assert.Equal("AppDefault", DensitySelect(host).Instance.Value);
    }

    [Fact]
    public async Task ShowsTheUserChoice()
    {
        Services.GetRequiredService<SettingManager>().SetDensity(UiDensity.Balanced);

        var host = await ShowAsync();

        Assert.Equal(nameof(UiDensity.Balanced), DensitySelect(host).Instance.Value);
    }

    [Fact]
    public async Task PickingALevelSavesTheUserChoice()
    {
        var host = await ShowAsync();
        var settings = Services.GetRequiredService<SettingManager>();

        await host.InvokeAsync(() => DensitySelect(host).Instance.ValueChanged.InvokeAsync(nameof(UiDensity.Compact)));

        Assert.Equal(UiDensity.Compact, settings.GetUserDensity());
        Assert.Contains("\"Density\":2", SavedSettings());
    }

    [Fact]
    public async Task PickingAppDefaultRemovesTheChoice()
    {
        var settings = Services.GetRequiredService<SettingManager>();
        settings.SetDensity(UiDensity.Comfortable);
        var host = await ShowAsync();

        await host.InvokeAsync(() => DensitySelect(host).Instance.ValueChanged.InvokeAsync("AppDefault"));

        // No choice is stored, so the user follows the app's level, also when the app changes it later.
        Assert.Null(settings.GetUserDensity());
        Assert.Contains("\"Density\":null", SavedSettings());
    }

    [Fact]
    public async Task NamesTheAppLevelAndExplainsTheTouchRule()
    {
        var host = await ShowAsync();
        await host.InvokeAsync(() => DensitySelect(host).Instance.OpenMenu());

        // The texts come from the Blazor resource files (DensityAppDefault and DensityTouchNote).
        Assert.Contains("App default (Comfortable)", host.Markup);
        Assert.Contains("Touch screens always use Comfortable.", host.Markup);
    }
}
