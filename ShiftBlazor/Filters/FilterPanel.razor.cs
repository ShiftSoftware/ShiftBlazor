using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MudBlazor;
using ShiftSoftware.ShiftBlazor.Components;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Events;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Interfaces;
using ShiftSoftware.ShiftBlazor.Services;
using ShiftSoftware.ShiftBlazor.Utils;
using System.Reflection;

namespace ShiftSoftware.ShiftBlazor.Filters;

public partial class FilterPanel : ComponentBase, IAsyncDisposable
{
    [Inject] private SettingManager SettingManager { get; set; } = default!;
    [Inject] private MessageService MessageService { get; set; } = default!;
    [Inject] private IJSRuntime JsRuntime { get; set; } = default!;

    [Parameter]
    public Type? DTO { get; set; }

    [Parameter]
    public RenderFragment? FilterTempalte { get; set; }

    [CascadingParameter]
    public IFilterableComponent? Parent { get; set; }

    // Set when the list is in a pop-up dialog (a picker, a form's list): such a list never applies the default.
    [CascadingParameter]
    private IMudDialogInstance? Dialog { get; set; }

    private IShiftList? ShiftList { get; set; }

    public ODataFilterGenerator? ODataFilters { get; private set; }

    private readonly IEnumerable<PropertyInfo> Fields = [];
    private readonly bool IsAnd = true;
    private bool IsLoading { get; set; }

    public record BasicFilter(string Field, ODataOperator Operator, string? Value);
    /// <summary>A saved filter. <paramref name="Unpinned"/>: left out of the row under the filters (it is only in the
    /// Saved menu). Saved filters from before pinning existed have no such value, so they read as pinned.</summary>
    public record SavedFilter(string Name, Color Color, List<BasicFilter> Filters, bool Unpinned = false);
    private List<SavedFilter> savedFilters = [];

    // New saved filters take the first of these colours not in use (the colours the old save dialog offered).
    private static readonly Color[] SavedColors =
    [
        Color.Primary, Color.Secondary, Color.Tertiary, Color.Info,
        Color.Success, Color.Warning, Color.Error, Color.Dark,
    ];

    private List<SavedFilter> PinnedSaved => savedFilters.Where(x => !x.Unpinned).ToList();

    // The saved filter applied when the list opens (by name; one per list, kept in this browser).
    private string? defaultName;
    // Only one: the one with exactly that name, else the first whose name differs only in case (a save under the same
    // name in other letters replaces the old one and keeps its default). Two whose names differ only in case can only
    // come from hand-edited settings; both used to show as the default.
    private bool IsDefault(SavedFilter savedFilter) =>
        defaultName != null &&
        ReferenceEquals(savedFilter,
            savedFilters.FirstOrDefault(x => x.Name == defaultName) ??
            savedFilters.FirstOrDefault(x => string.Equals(x.Name, defaultName, StringComparison.OrdinalIgnoreCase)));

    // Only a list that is the page itself has a default: not one inside a form or a pop-up (a picker of the same rows
    // must not filter itself because of a default chosen on the page). Such a list keeps its saved filters under the
    // same name as the page's list, so it doesn't offer or show the default either: picking one there would set the
    // page's default.
    private bool CanHaveDefault => ShiftList != null && !ShiftList.IsEmbed && Dialog == null;

    // What the Saved menu, the chips and their tooltips mark as the default.
    private bool ShownAsDefault(SavedFilter savedFilter) => CanHaveDefault && IsDefault(savedFilter);

    // The default waiting to be applied on open: the list's first load is held back (ActiveOperations, as the filters
    // themselves do while they register) until its values are in the panel, so the list never loads without them.
    private SavedFilter? defaultOnOpen;
    private readonly Guid defaultOnOpenOperation = Guid.NewGuid();

    // The filters the list was last loaded with (taken each time the list loads). A saved filter is "on" when they are
    // exactly its filters and nothing else; until the first load the panel's own values are used.
    private List<BasicFilter>? appliedFilters;

    private bool IsSavedOn(SavedFilter savedFilter) => SameFilters(appliedFilters ?? CurrentFilters(), savedFilter.Filters);

    // The same filters, in any order; picks in a list (Company, Dealer Status...) in any order too.
    private static bool SameFilters(List<BasicFilter> a, List<BasicFilter> b) =>
        a.Count == b.Count && a.Select(FilterKey).Order(StringComparer.Ordinal).SequenceEqual(b.Select(FilterKey).Order(StringComparer.Ordinal));

    private static string FilterKey(BasicFilter filter) => $"{filter.Field}\u001f{(int)filter.Operator}\u001f{SortedValue(filter.Value)}";

    // Several picks are kept as a JSON list (FilterModelBase.Join): sort them so the order they were picked in doesn't count.
    private static string SortedValue(string? value)
    {
        if (value is { Length: > 1 } && value[0] == '[')
        {
            try
            {
                var items = System.Text.Json.JsonSerializer.Deserialize<List<string?>>(value);
                if (items != null)
                    return System.Text.Json.JsonSerializer.Serialize(items.Order(StringComparer.Ordinal));
            }
            catch (System.Text.Json.JsonException)
            {
            }
        }

        return value ?? string.Empty;
    }

    // A saved filter that is on but hidden behind "+N": "+N" gets the ring, so it still shows.
    private bool HiddenSavedIsOn => PinnedSaved.Skip(PinnedSaved.Count - Math.Min(SavedHiddenCount, PinnedSaved.Count)).Any(IsSavedOn);

    // The Saved menu.
    private bool SavedMenuOpen { get; set; }
    private string SavedSearch { get; set; } = string.Empty;
    private bool SaveNewOpen { get; set; }
    private string SaveNewName { get; set; } = string.Empty;
    private string? focusInMenu;   // what gets the cursor once the menu is drawn
    private bool focusOnOpen;      // ...and whether that is the menu just opening
    private bool savedMenuWasOpen; // as last drawn, to see it close
    private ElementReference SavedMenuAnchor;   // holds the Saved button

    // The saved filters' row. filterPanel.js keeps it on one line and reports how many chips it had to hide at the end.
    private ElementReference SavedRow;
    private int SavedHiddenCount { get; set; }
    private bool SavedMoreOpen { get; set; }
    private bool savedRowChanged = true;
    private DotNetObjectReference<FilterPanel>? selfRef;
    private IJSObjectReference? script;
    // One load shared by every render: a render that comes while the file is still loading waits for the same load
    // (it must not take "not loaded yet" for "failed").
    private Task<IJSObjectReference?>? scriptLoading;

    protected override void OnInitialized()
    {
        ODataFilters = new ODataFilterGenerator(IsAnd);

        // if this component is used inside a ShiftList,
        // we assign it to the global ShiftList variable
        // so we can reload the list when filters change
        // and also subscribe to the OnBeforeGridDataBound event
        if (Parent is IShiftList list)
        {
            ShiftList = list;
            ShiftBlazorEvents.OnBeforeGridDataBound += OnListFetched;
            savedFilters = SettingManager.GetSavedFilters(ShiftList.GetIdentifier()) ?? [];
            defaultName = SettingManager.GetDefaultSavedFilter(ShiftList.GetIdentifier());

            if (CanHaveDefault)
            {
                defaultOnOpen = savedFilters.FirstOrDefault(IsDefault);
                if (defaultOnOpen != null)
                    ShiftList.ActiveOperations.Add(defaultOnOpenOperation);
            }
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The page's filters have registered by now (they are drawn after the panel): put the default's values in
        // before anything is awaited, then let the held-back first load go.
        if (defaultOnOpen != null)
            ApplyDefaultOnOpen();

        // The Saved menu has just closed (Escape, a pick, a click elsewhere...).
        var savedMenuClosed = savedMenuWasOpen && !SavedMenuOpen;
        savedMenuWasOpen = SavedMenuOpen;

        if (!savedRowChanged && focusInMenu == null && !savedMenuClosed)
            return;

        scriptLoading ??= FilterPanelScript.ImportAsync(JsRuntime);
        script = await scriptLoading;
        if (script == null)
        {
            // Without the script everything still works: the row stays one line (the chips past its end are just cut
            // off) and the menu's fields get the cursor when clicked.
            savedRowChanged = false;
            focusInMenu = null;
            return;
        }

        try
        {
            // If the cursor was in it, it goes back to the Saved button (it was left on the page itself).
            if (savedMenuClosed)
                await script.InvokeVoidAsync("refocusIfLost", SavedMenuAnchor, "button.filter-saved-btn");

            if (savedRowChanged)
            {
                savedRowChanged = false;
                selfRef ??= DotNetObjectReference.Create(this);
                await script.InvokeVoidAsync("fitSavedRow", SavedRow, selfRef);
            }

            if (focusInMenu != null)
            {
                var selector = focusInMenu;
                focusInMenu = null;
                // Opening the menu puts the cursor in the search box, but not on touch screens, where the keyboard would
                // cover the list. Everything else (the name box, back to a pin or the search after a change): always.
                await script.InvokeVoidAsync("focusWhenShown", selector, !focusOnOpen);
                focusOnOpen = false;
            }
        }
        catch (Exception e) when (e is JSException or JSDisconnectedException or TaskCanceledException)
        {
        }
    }

    [JSInvokable]
    public void SavedRowFitted(int hidden)
    {
        if (SavedHiddenCount == hidden)
            return;

        SavedHiddenCount = hidden;
        if (hidden == 0)
            SavedMoreOpen = false;
        StateHasChanged();
    }

    // The CSS colour of a saved filter's MudBlazor colour (the palette the save dialog offers).
    private static string ColorVar(Color color) => color switch
    {
        Color.Default or Color.Inherit or Color.Transparent => "var(--mud-palette-text-secondary)",
        _ => $"var(--mud-palette-{color.ToString().ToLowerInvariant()})",
    };

    // Picking a saved filter (in the row, in "+N" or in the Saved menu) closes the open list or menu. Picking the one
    // that is on turns it off: the filters are cleared, as Reset does.
    private void ApplySaved(SavedFilter savedFilter)
    {
        SavedMoreOpen = false;
        SavedMenuOpen = false;
        if (IsSavedOn(savedFilter))
            Reset();
        else
            RestoreFilters(savedFilter);
    }

    private void SavedMoreKey(KeyboardEventArgs e)
    {
        if (e.Key == "Escape")
            SavedMoreOpen = false;
    }

    private void ToggleSavedMenu()
    {
        if (SavedMenuOpen)
        {
            CloseSavedMenu();
            return;
        }

        SavedMoreOpen = false;
        SavedSearch = string.Empty;
        SaveNewOpen = false;
        SaveNewName = string.Empty;
        SavedMenuOpen = true;
        focusInMenu = ".mud-popover-open.filter-saved-main-menu .filter-saved-search input";
        focusOnOpen = true;
    }

    private void CloseSavedMenu()
    {
        SavedMenuOpen = false;
        SaveNewOpen = false;
    }

    private void SavedMenuKey(KeyboardEventArgs e)
    {
        if (e.Key == "Escape")
            CloseSavedMenu();
    }

    // Enter in the search box puts back the first saved filter that matches.
    private void SavedSearchKey(KeyboardEventArgs e)
    {
        if (e.Key != "Enter")
            return;

        var first = MatchingSaved(pinned: true).Concat(MatchingSaved(pinned: false)).FirstOrDefault();
        if (first != null)
            ApplySaved(first);
    }

    // The menu lists the pinned ones first, then the others; the search keeps those whose name contains it.
    private List<SavedFilter> MatchingSaved(bool pinned)
    {
        var search = SavedSearch.Trim();
        return savedFilters
            .Where(x => x.Unpinned != pinned)
            .Where(x => search.Length == 0 || x.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
    }

    private int ActiveFilterCount => CurrentFilters().Count;

    // The filters a new saved filter keeps: every filter in the panel that is set (the same ones saving always kept).
    private List<BasicFilter> CurrentFilters() => Parent?.Filters
        .Where(x => !x.Value.IsHidden)
        .Where(x => x.Value.HasValue() || x.Value.IsNoValueOperator)
        .Select(x => new BasicFilter(x.Value.Field, x.Value.Operator, x.Value.ValueToString()))
        .ToList() ?? [];

    private void OpenSaveNew()
    {
        if (ActiveFilterCount == 0)
            return;

        SaveNewOpen = true;
        focusInMenu = ".mud-popover-open.filter-saved-main-menu .filter-saved-new input";
    }

    private void SaveNewKey(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
            SaveNew();
    }

    // Saves the panel's filters under the typed name ("My filter N" when none is typed). A saved filter with the same
    // name is replaced and keeps its colour; a new one takes a free colour. Either way it is pinned and comes first.
    private void SaveNew()
    {
        var filters = CurrentFilters();
        if (filters.Count == 0)
        {
            MessageService.Warning("There are no filters to save.");
            return;
        }

        var name = SaveNewName.Trim();
        if (name.Length == 0)
            name = UnusedDefaultName();

        var replaced = savedFilters.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        var color = replaced?.Color ?? UnusedColor();

        savedFilters.RemoveAll(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        savedFilters.Insert(0, new SavedFilter(name, color, filters));
        savedRowChanged = true;
        PersistSavedFilters();
        CloseSavedMenu();
    }

    // The first colour no saved filter has (after a delete, the deleted one's colour comes back rather than one in use);
    // when all eight are used, in turn as before.
    private Color UnusedColor() =>
        SavedColors.FirstOrDefault(c => savedFilters.All(x => x.Color != c), SavedColors[savedFilters.Count % SavedColors.Length]);

    // "My filter N" with the first N no saved filter uses, so an unnamed save never replaces an existing one.
    private string UnusedDefaultName()
    {
        for (var n = 1; ; n++)
        {
            var name = $"My filter {n}";
            if (!savedFilters.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
                return name;
        }
    }

    private void TogglePin(SavedFilter savedFilter)
    {
        var index = savedFilters.IndexOf(savedFilter);
        if (index < 0)
            return;

        savedFilters[index] = savedFilter with { Unpinned = !savedFilter.Unpinned };
        savedRowChanged = true;
        PersistSavedFilters();
        // The row moves between Pinned and Others and is drawn anew: the cursor goes back to its pin, as in the
        // prototype, so the keyboard stays in the menu (Escape still closes it).
        focusInMenu = $".mud-popover-open.filter-saved-main-menu .filter-saved-menu-row[data-i=\"{index}\"] .filter-saved-pin";
    }

    // Deleting from the menu: the cursor goes back to the search box, so the keyboard stays in the menu.
    private void DeleteFromMenu(SavedFilter savedFilter)
    {
        RemoveSavedFilter(savedFilter);
        focusInMenu = ".mud-popover-open.filter-saved-main-menu .filter-saved-search input";
    }

    private static string DescribeFilter(BasicFilter filter)
    {
        return string.IsNullOrEmpty(filter.Value)
            ? $"{filter.Field} {filter.Operator.Describe()}"
            : $"{filter.Field} {filter.Operator.Describe()} {filter.Value}";
    }

    private void RemoveFilterComponent(Guid id)
    {
        ClearFilter(id, true);
    }

    public void ClearFilter(Guid id, bool immediate)
    {
        Parent?.Filters.Remove(id);
        StateHasChanged();
        ReloadList(immediate);
    }

    private void SetFilterAndReload()
    {
        ReloadList(true);
    }

    private void ApplyDefaultOnOpen()
    {
        var savedFilter = defaultOnOpen!;
        defaultOnOpen = null;

        if (PutBack(savedFilter))
            RemoveSavedFilter(savedFilter);   // its values no longer fit the page: as when it is picked by hand

        // The list's first load waits for this, but only a moment (300 ms): it goes now if it is still waiting, and
        // loads again if it has already read the filters without the default.
        ShiftList?.ActiveOperations.Remove(defaultOnOpenOperation);
        (ShiftList as IHeldFirstLoad)?.ReleaseFirstLoad();

        StateHasChanged();
    }

    // The radio in the Saved menu: makes a saved filter the default and applies it at once, so the list shows what the
    // page will open with; on the default itself it removes the default and leaves the filters as they are.
    private void ToggleDefault(SavedFilter savedFilter)
    {
        var index = savedFilters.IndexOf(savedFilter);
        focusInMenu = $".mud-popover-open.filter-saved-main-menu .filter-saved-menu-row[data-i=\"{index}\"] .filter-saved-default";

        if (IsDefault(savedFilter))
        {
            SetDefault(null);
            return;
        }

        SetDefault(savedFilter.Name);
        RestoreFilters(savedFilter);
    }

    private void SetDefault(string? name)
    {
        defaultName = name;
        if (ShiftList != null)
            SettingManager.SetDefaultSavedFilter(ShiftList.GetIdentifier(), name);
    }

    private void RemoveSavedFilter(SavedFilter savedFilter)
    {
        if (IsDefault(savedFilter))
            SetDefault(null);

        savedFilters.Remove(savedFilter);
        savedRowChanged = true;
        PersistSavedFilters();
    }

    private void PersistSavedFilters()
    {
        if (ShiftList != null)
            SettingManager.SetSavedFilters(ShiftList.GetIdentifier(), savedFilters);
    }

    private void RestoreFilters(SavedFilter savedFilter)
    {
        if (Parent == null)
            return;

        if (PutBack(savedFilter))
            RemoveSavedFilter(savedFilter);

        StateHasChanged();
        ReloadList(true);
    }

    // Puts a saved filter's values in the panel (the visible filters only). True when a saved value can no longer be
    // read (a choice that has gone, say); the caller then drops the saved filter. A saved field the page no longer has
    // is not noticed: it has no filter to go into, so its value is skipped and the saved filter is kept.
    private bool PutBack(SavedFilter savedFilter)
    {
        var filterSet = savedFilter.Filters;

        if (Parent == null)
            return false;

        // Only the filters the user can see. A hidden filter is the page's own limit on its list (one company's rows,
        // one parent's items...): clearing it here would show rows the page never meant to show.
        foreach (var item in Parent.Filters.Where(x => !x.Value.IsHidden))
        {
            item.Value.Value = null;
        }

        // Saved values find their filter by field name. The ID filter the list adds by itself gives way to a filter the
        // page declared on a field also called ID (ShiftTagFilter's Tags/ID, say), as the list does: it drops its own
        // once the page's filters are drawn, which can be after a default is put back here on page load.
        var currentFilterLookup = Parent.Filters
            .Where(x => !x.Value.IsHidden)
            .Where(x => x.Key != FilterModelBase.ListIdFilterId ||
                        !Parent.Filters.Any(y => y.Key != x.Key && y.Value.Field == x.Value.Field))
            .ToLookup(x => x.Value.Field, x => x.Value);

        var filterHistoryLookup = filterSet.ToLookup(x => x.Field, x => x);
        var hasFailure = false;

        foreach (var filterHistoryGroup in filterHistoryLookup)
        {
            var field = filterHistoryGroup.Key;
            var currentFilterGroup = currentFilterLookup[field].ToList();

            foreach (var (a, b) in currentFilterGroup.Zip(filterHistoryGroup))
            {
                try
                {
                    // Operator must be set before ParseValue.
                    a.Operator = b.Operator;
                    a.Value = a.ParseValue(b.Value);
                }
                catch
                {
                    a.Value = null;
                    hasFailure = true;
                }
            }
        }

        return hasFailure;
    }

    private void ReloadList(bool immediate)
    {
        if (ShiftList != null && (Parent?.FilterImmediate == true || immediate))
        {
            IsLoading = true;
            ShiftList.Reload();
        }
    }

    private void OnListFetched(object? sender, KeyValuePair<Guid, List<object>> args)
    {
        if (ShiftList?.Id == args.Key)
        {
            appliedFilters = CurrentFilters();
            IsLoading = false;
            StateHasChanged();
        }
    }

    private void Reset()
    {
        if (Parent == null)
            return;

        foreach (var filter in Parent.Filters.Values.Where(x => !x.IsHidden))
        {
            filter.Reset();
        }
        ReloadList(true);
    }

    public async ValueTask DisposeAsync()
    {
        if (ShiftList != null)
        {
            ShiftBlazorEvents.OnBeforeGridDataBound -= OnListFetched;
            ShiftList.ActiveOperations.Remove(defaultOnOpenOperation);
        }

        if (script != null)
        {
            try
            {
                await script.InvokeVoidAsync("unfitSavedRow", SavedRow);
                await script.DisposeAsync();
            }
            catch (Exception e) when (e is JSException or JSDisconnectedException or TaskCanceledException or ObjectDisposedException)
            {
                // The page is closing or the connection is gone: nothing left to stop.
            }
        }

        selfRef?.Dispose();
        GC.SuppressFinalize(this);
    }
}