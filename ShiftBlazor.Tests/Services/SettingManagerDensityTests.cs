using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Services;

namespace ShiftSoftware.ShiftBlazor.Tests.Services;

/// <summary>The density level: the app's level, the user's choice, the touch rule and the call that sets it on the page.</summary>
public class SettingManagerDensityTests : ShiftBlazorTestContext
{
    // Builds a SettingManager the way AddShiftBlazor does, with the app's level set to appDensity.
    private SettingManager Create(UiDensity appDensity = UiDensity.Comfortable) =>
        new(Services.GetRequiredService<ISyncLocalStorageService>(),
            Services.GetRequiredService<NavigationManager>(),
            null,
            JSInterop.JSRuntime,
            config =>
            {
                config.BaseAddress = BaseUrl;
                config.Density = appDensity;
            });

    // What the browser has stored under ShiftSettings.
    private void StoredSettings(string json) =>
        JSInterop.Setup<string>("localStorage.getItem", "ShiftSettings").SetResult(json);

    // What shiftSetDensity in main.js answers: the level the page shows.
    private void PageShows(string level) =>
        JSInterop.Setup<string?>("shiftSetDensity", _ => true).SetResult(level);

    private string LevelSentToThePage() =>
        (string)JSInterop.Invocations["shiftSetDensity"].Single().Arguments[0]!;

    [Fact]
    public void WithoutAChoiceTheAppLevelIsUsed()
    {
        PageShows("compact");

        var settings = Create(UiDensity.Compact);

        Assert.Equal(UiDensity.Compact, settings.GetDensity());
        Assert.Equal(UiDensity.Compact, settings.EffectiveDensity);
        Assert.Equal("compact", LevelSentToThePage());
    }

    [Fact]
    public void TheDefaultAppLevelIsComfortable()
    {
        PageShows("comfortable");

        var settings = Create();

        Assert.Equal(UiDensity.Comfortable, settings.GetDensity());
        Assert.Equal("comfortable", LevelSentToThePage());
    }

    [Fact]
    public void TheUserChoiceWinsOverTheAppLevel()
    {
        StoredSettings("""{"Density":1}""");
        PageShows("balanced");

        var settings = Create(UiDensity.Compact);

        Assert.Equal(UiDensity.Balanced, settings.GetDensity());
        Assert.Equal(UiDensity.Balanced, settings.EffectiveDensity);
        Assert.Equal("balanced", LevelSentToThePage());
    }

    [Fact]
    public void SettingsStoredBeforeDensityExistedKeepWorking()
    {
        // Saved by a version without Density: the other settings stay, and the app's level is used.
        StoredSettings("""{"DateFormat":"dd/MM/yyyy","ListPageSize":50,"Language":{"CultureName":"en-US","Label":"English","RTL":false},"IsDrawerOpen":true}""");
        PageShows("compact");

        var settings = Create(UiDensity.Compact);

        Assert.Equal(UiDensity.Compact, settings.GetDensity());
        Assert.Equal("dd/MM/yyyy", settings.GetDateFormat());
        Assert.Equal(50, settings.GetListPageSize());
    }

    [Fact]
    public void ATouchScreenShowsComfortableButKeepsTheChoice()
    {
        // main.js answers "comfortable" on a touch screen whatever level it gets.
        PageShows("comfortable");

        var settings = Create(UiDensity.Compact);

        Assert.Equal("compact", LevelSentToThePage());
        Assert.Equal(UiDensity.Comfortable, settings.EffectiveDensity);
        Assert.Equal(UiDensity.Compact, settings.GetDensity());
    }

    [Fact]
    public void WithoutMainJsThePageShowsComfortable()
    {
        JSInterop.Setup<string?>("shiftSetDensity", _ => true).SetException(new JSException("shiftSetDensity is not defined"));

        var settings = Create(UiDensity.Compact);

        Assert.Equal(UiDensity.Comfortable, settings.EffectiveDensity);
    }

    [Fact]
    public async Task AMainJsThatLoadsLateStillGetsTheLevel()
    {
        // The apps load main.js after blazor.webassembly.js, so the first call can find no shiftSetDensity.
        var missing = JSInterop.Setup<string?>("shiftSetDensity", _ => true);
        missing.SetException(new JSException("shiftSetDensity is not defined"));

        var settings = Create(UiDensity.Compact);
        Assert.Equal(UiDensity.Comfortable, settings.EffectiveDensity);

        // main.js arrives: the next try works.
        JSInterop.Setup<string?>("shiftSetDensity", _ => true).SetResult("compact");

        for (var wait = 0; wait < 30 && settings.EffectiveDensity != UiDensity.Compact; wait++)
            await Task.Delay(100);

        Assert.Equal(UiDensity.Compact, settings.EffectiveDensity);
    }

    [Fact]
    public void AStoredNumberThatIsNotALevelCountsAsNoChoice()
    {
        StoredSettings("""{"Density":7}""");
        PageShows("compact");

        var settings = Create(UiDensity.Compact);

        Assert.Equal(UiDensity.Compact, settings.GetDensity());
        Assert.Equal("compact", LevelSentToThePage());
    }

    [Fact]
    public void ARuntimeThatRefusesTheCallDoesNotStopTheApp()
    {
        // bUnit's default (strict) mode throws for a call nobody set up, as the tests of an app can.
        JSInterop.Mode = JSRuntimeMode.Strict;
        JSInterop.Setup<string>("localStorage.getItem", "ShiftSettings").SetResult("{}");
        JSInterop.SetupVoid("localStorage.setItem", _ => true);
        JSInterop.Setup<DeviceInfo>("getWindowDimensions").SetResult(new DeviceInfo());

        var settings = Create(UiDensity.Compact);

        Assert.Equal(UiDensity.Comfortable, settings.EffectiveDensity);
    }

    [Fact]
    public void SetDensityStoresTheChoiceAndNullGoesBackToTheAppLevel()
    {
        PageShows("compact");
        var settings = Create(UiDensity.Compact);

        settings.SetDensity(UiDensity.Balanced);

        Assert.Equal(UiDensity.Balanced, settings.GetDensity());
        var saved = (string)JSInterop.Invocations["localStorage.setItem"].Last().Arguments[1]!;
        Assert.Contains("\"Density\":1", saved);

        settings.SetDensity(null);

        Assert.Equal(UiDensity.Compact, settings.GetDensity());
        // The page keeps its level until the next load.
        Assert.Equal(UiDensity.Compact, settings.EffectiveDensity);
    }
}
