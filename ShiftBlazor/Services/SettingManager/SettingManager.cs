using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MudBlazor;
using ShiftSoftware.ShiftBlazor.Enums;
using System.Globalization;
using System.Net.Http.Headers;
using static ShiftSoftware.ShiftBlazor.Filters.FilterPanel;

namespace ShiftSoftware.ShiftBlazor.Services;

public class SettingManager
{
    private readonly ISyncLocalStorageService SyncLocalStorage;
    private readonly NavigationManager? NavManager;
    private readonly HttpClient? Http;
    private readonly IJSRuntime? JsRuntime;

    private readonly string Key = "ShiftSettings";
    public AppSetting Settings { get; set; }
    public DeviceInfo Device { get; set; } = new DeviceInfo();
    public AppConfiguration Configuration { get; set; } = new();

    public SettingManager(ISyncLocalStorageService syncLocalStorage,
                          NavigationManager? navManager,
                          HttpClient? http,
                          IJSRuntime? jsRuntime,
                          Action<AppConfiguration> config)
    {
        SyncLocalStorage = syncLocalStorage;
        NavManager = navManager;
        Http = http;
        JsRuntime = jsRuntime;
        config.Invoke(Configuration);

        if (string.IsNullOrWhiteSpace(Configuration.BaseAddress)) throw new ArgumentNullException(nameof(Configuration.BaseAddress));

        GetDeviceInfo().ContinueWith(async x =>
        {
            Device = await x ?? new();
        });

        Settings = GetSettings();

        UpdateCulture();
    }

    public void SetDateFormat(string format)
    {
        if (Settings.DateFormat != format)
        {
            Settings.DateFormat = format;
            SyncLocalStorage.SetItem(Key, Settings);
        }
    }

    public void SetTimeFormat(string format)
    {
        if (Settings.TimeFormat != format)
        {
            Settings.TimeFormat = format;
            SyncLocalStorage.SetItem(Key, Settings);
        }
    }

    public string GetDateFormat()
    {
        return Settings.DateFormat ?? DefaultAppSetting.DateFormat;
    }

    public string GetTimeFormat()
    {
        return Settings.TimeFormat ?? DefaultAppSetting.TimeFormat;
    }

    // The app-wide default page size, set explicitly by the user in the Settings UI.
    // Explicitly picking an app-wide size means "make every list this size", so it also clears the
    // per-list overrides — otherwise lists whose pager was ever touched would silently keep their
    // old size and the Settings control would appear broken for them.
    public void SetListPageSize(int size)
    {
        if (Settings.ListPageSize != size || Settings.ListPageSizes?.Count > 0)
        {
            Settings.ListPageSize = size;
            Settings.ListPageSizes = null;
            SyncLocalStorage.SetItem(Key, Settings);
        }
    }
    public int GetListPageSize()
    {
        return Settings.ListPageSize ?? DefaultAppSetting.ListPageSize;
    }

    // Per-list page size, set implicitly when the user changes a list's pager. Overrides the
    // app-wide default for that list only — picking 100 on one heavy list must not turn every
    // other list into a 100-row render.
    public void SetListPageSize(string listIdentifier, int size)
    {
        Settings.ListPageSizes ??= [];

        if (Settings.ListPageSizes.TryGetValue(listIdentifier, out var current) && current == size)
            return;

        Settings.ListPageSizes[listIdentifier] = size;
        SyncLocalStorage.SetItem(Key, Settings);
    }

    public int? GetListPageSize(string listIdentifier)
    {
        if (Settings.ListPageSizes != null && Settings.ListPageSizes.TryGetValue(listIdentifier, out var size))
            return size;

        // No per-list preference yet — fall back to the app-wide value (which also carries over
        // preferences saved before page sizes became per-list).
        return Settings.ListPageSize;
    }
    
    public void SetModalPosition(DialogPosition position)
    {
        if (Settings.ModalPosition != position)
        {
            Settings.ModalPosition = position;
            SyncLocalStorage.SetItem(Key, Settings);
        }
    }
    public DialogPosition GetModalPosition()
    {
        return Settings.ModalPosition ?? DefaultAppSetting.ModalPosition;
    }

    public void SetModalWidth(MaxWidth width)
    {
        if (Settings.ModalWidth != width)
        {
            Settings.ModalWidth = width;
            SyncLocalStorage.SetItem(Key, Settings);
        }
    }
    public MaxWidth GetModalWidth()
    {
        return Settings.ModalWidth ?? DefaultAppSetting.ModalWidth;
    }

    public void SetFormSaveAction(FormOnSaveAction action)
    {
        if (Settings.FormOnSaveAction != action)
        {
            Settings.FormOnSaveAction = action;
            SyncLocalStorage.SetItem(Key, Settings);
        }
    }
    public FormOnSaveAction GetFormOnSaveAction()
    {
        return Settings.FormOnSaveAction ?? DefaultAppSetting.FormOnSaveAction;
    }
    
    public void SetColumnState(string id, List<ColumnState> columnNames)
    {
        if (Settings.ColumnStates == null)
        {
            Settings.ColumnStates = [];
        }

        Settings.ColumnStates.Remove(id);
        Settings.ColumnStates.Add(id, columnNames);
        SyncLocalStorage.SetItem(Key, Settings);
    }

    public List<ColumnState> GetColumnState(string id)
    {
        return Settings.ColumnStates?.GetValueOrDefault(id) ?? [];
    }

    public void SwitchLanguage(LanguageInfo lang, bool forceReload = true)
    {
        Settings.Language = lang;

        SyncLocalStorage.SetItem(Key, Settings);

        UpdateCulture();

        if (forceReload)
        {
            NavManager?.NavigateTo(NavManager.Uri, forceLoad: true);
        }
    }
    public LanguageInfo GetLanguage()
    {
        return Settings.Language ?? DefaultAppSetting.Language;
    }

    public void SetFileExplorerSetting(string id, FileExplorerSettings setting)
    {
        Settings.FileExplorerSettings ??= [];

        Settings.FileExplorerSettings.Remove(id);
        Settings.FileExplorerSettings.Add(id, setting);
        SyncLocalStorage.SetItem(Key, Settings);
    }

    public FileExplorerSettings? GetFileExplorerSetting(string id)
    {
        return Settings.FileExplorerSettings?.GetValueOrDefault(id);
    }

    public CultureInfo GetCulture()
    {
        return new CultureInfo(GetLanguage().CultureName)
        {
            DateTimeFormat = new DateTimeFormatInfo
            {
                LongDatePattern = GetDateFormat(),
                ShortDatePattern = GetDateFormat(),

                LongTimePattern = GetTimeFormat(),
                ShortTimePattern = GetTimeFormat(),
            },
            NumberFormat = new NumberFormatInfo
            {
                NativeDigits = [ "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" ],
            },
        };
    }

    private AppSetting GetSettings()
    {
        AppSetting? settings = null;

        try
        {
            settings = SyncLocalStorage.GetItem<AppSetting>(Key);
        }
        catch { }

        if (settings == null)
        {
            settings = new AppSetting();
            SyncLocalStorage.SetItem(Key, settings);
        }

        return settings;
    }

    public bool SetDrawerState(bool open)
    {
        if (Settings.IsDrawerOpen != open)
        {
            Settings.IsDrawerOpen = open;
            SyncLocalStorage.SetItem(Key, Settings);
        }

        return GetDrawerState();
    }

    public bool GetDrawerState()
    {
        return Settings.IsDrawerOpen ?? DefaultAppSetting.IsDrawerOpen;
    }

    public bool SetFilterPanelState(bool open)
    {
        if (Settings.IsDataGridFilterPanelOpen != open)
        {
            Settings.IsDataGridFilterPanelOpen = open;
            SyncLocalStorage.SetItem(Key, Settings);
        }

        return GetFilterPanelState() ?? open;
    }

    public bool? GetFilterPanelState()
    {
        return Settings.IsDataGridFilterPanelOpen;
    }

    public void SetSavedFilters(string id, List<SavedFilter> filters)
    {
        Settings.SavedFilters ??= [];

        Settings.SavedFilters.Remove(id);
        Settings.SavedFilters.Add(id, filters);
        SyncLocalStorage.SetItem(Key, Settings);
    }

    public List<SavedFilter>? GetSavedFilters(string id)
    {
        return Settings.SavedFilters?.GetValueOrDefault(id);
    }

    /// <summary>Sets (or, with null, removes) the saved filter a list applies when it opens.</summary>
    public void SetDefaultSavedFilter(string id, string? name)
    {
        Settings.DefaultSavedFilters ??= [];

        if (name == null)
            Settings.DefaultSavedFilters.Remove(id);
        else
            Settings.DefaultSavedFilters[id] = name;

        SyncLocalStorage.SetItem(Key, Settings);
    }

    public string? GetDefaultSavedFilter(string id)
    {
        return Settings.DefaultSavedFilters?.GetValueOrDefault(id);
    }

    private async Task<DeviceInfo> GetDeviceInfo()
    {
        return await JsRuntime!.InvokeAsync<DeviceInfo>("getWindowDimensions");
    }

    private void UpdateCulture()
    {
        var culture = GetCulture();

        ShiftSoftware.ShiftEntity.Model.LocalizedTextJsonConverter.UserLanguage = culture.TwoLetterISOLanguageName;

        if (Http != null)
        {
            Http.DefaultRequestHeaders.AcceptLanguage.Clear();
            Http.DefaultRequestHeaders.AcceptLanguage.Add(new StringWithQualityHeaderValue(culture.Name));
        }
    }

}