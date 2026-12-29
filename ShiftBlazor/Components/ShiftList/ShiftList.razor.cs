using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.OData.Client;
using MudBlazor;
using MudBlazor.Utilities;
using ShiftSoftware.ShiftBlazor.Components.Print;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Events;
using ShiftSoftware.ShiftBlazor.Extensions;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Interfaces;
using ShiftSoftware.ShiftBlazor.Localization;
using ShiftSoftware.ShiftBlazor.Services;
using ShiftSoftware.ShiftBlazor.Utils;
using ShiftSoftware.ShiftEntity.Core.Attention;
using ShiftSoftware.ShiftEntity.Core.Extensions;
using ShiftSoftware.ShiftEntity.Model;
using ShiftSoftware.ShiftEntity.Model.Dtos;
using ShiftSoftware.TypeAuth.Core;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ShiftSoftware.ShiftBlazor.Components;

[CascadingTypeParameter(nameof(T))]
public partial class ShiftList<T> : IODataRequestComponent<T>, IShortcutComponent, ISortableComponent, IFilterableComponent, IShiftList where T : ShiftEntityDTOBase, new()
{
    [Inject] ISnackbar Snackbar { get; set; } = default!;
    [Inject] ODataQuery OData { get; set; } = default!;
    [Inject] public HttpClient HttpClient { get; private set; } = default!;
    [Inject] ShiftModal ShiftModal { get; set; } = default!;
    [Inject] public ShiftBlazorLocalizer Loc  { get; private set; } = default!;
    [Inject] IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] public SettingManager SettingManager { get; private set; } = default!;
    [Inject] IJSRuntime JsRuntime { get; set; } = default!;
    [Inject] MessageService MessageService { get; set; } = default!;
    [Inject] NavigationManager NavigationManager { get; set; } = default!;
    [Inject] PrintService PrintService { get; set; } = default!;
    [Inject] IAttentionHubClient AttentionHubClient { get; set; } = default!;


    [CascadingParameter]
    protected IMudDialogInstance? MudDialog { get; set; }

    /// <summary>
    /// To check whether this list is currently embeded inside a form component.
    /// </summary>
    [CascadingParameter(Name = FormHelper.ParentReadOnlyName)]
    public bool? ParentReadOnly { get; set; }

    [CascadingParameter(Name = FormHelper.ParentDisabledName)]
    public bool? ParentDisabled { get; set; }

    /// <summary>
    /// The current fetched items, this will be fetched from the OData API endpoint that is provided in the Action paramater.
    /// </summary>
    [Parameter]
    public List<T>? Values { get; set; }

    /// <summary>
    /// Does nothing: the list never changes <see cref="Values"/>.
    /// </summary>
    [Parameter]
    [Obsolete("The list never changes Values, so this event never fires. Use OnDataLoaded to know when rows are loaded")]
    public EventCallback<List<T>> ValuesChanged { get; set; }

    /// <summary>
    /// The OData EntitySet Name.
    /// </summary>
    [Parameter]
    public string? EntitySet { get; set; }

    [Parameter]
    public string? Endpoint { get; set; }

    /// <summary>
    /// The OData api endpoint.
    /// </summary>
    [Parameter]
    public string? BaseUrl { get; set; }

    /// <summary>
    /// The OData api endpoint config key.
    /// </summary>
    [Parameter]
    public string? BaseUrlKey { get; set; }

    /// <summary>
    /// The type of the component to be opened as a dialog when clicking on Add or the Action button.
    /// If empty, 'Add' and 'Action button' column will be hidden.
    /// </summary>
    [Parameter]
    public Type? ComponentType { get; set; }

    /// <summary>
    /// To pass additional parameters to the 'ShiftFormContainer' component.
    /// </summary>
    [Parameter]
    public Dictionary<string, object>? AddDialogParameters { get; set; }

    /// <summary>
    /// Gives this list its own column layout. Without it, all lists of the same entity share one.
    /// Set it when two lists of one entity need different columns. Use a fixed text, because the
    /// layout is saved under it. Until the user changes this list, it starts from the shared layout.
    /// </summary>
    [Parameter]
    public string? ListId { get; set; }

    /// <summary>
    /// Enable row selection.
    /// </summary>
    [Parameter]
    public bool EnableSelection { get; set; }

    /// <summary>
    /// Optional function to extract the attention severity from a list item.
    /// When set, rows with active attention are tinted by severity.
    /// </summary>
    [Parameter]
    public Func<T, AttentionSeverity?>? GetAttentionSeverity { get; set; }

    private bool _autoAttention;
    private static readonly bool _hasAttentionSummary = typeof(IHasAttentionSummary).IsAssignableFrom(typeof(T));

    /// <summary>
    /// When <c>true</c>, the list connects to the framework's attention hub and calls
    /// <see cref="Reload"/> whenever a signal is raised on this list's entity type — from any
    /// session, background job, service-bus consumer, or timer trigger. <see cref="Reload"/>
    /// preserves scroll position, active filters, and sort, so the grid does not jump.
    /// Default <c>false</c>; independent of <see cref="ShowAttentionToast"/>.
    /// </summary>
    [Parameter]
    public bool ListenForAttentionUpdates { get; set; }

    /// <summary>
    /// When <c>true</c>, a passive snackbar is shown when a signal is raised on this list's
    /// entity type — no automatic reload. Use where a silent reload would be jarring, or as a
    /// visible confirmation alongside <see cref="ListenForAttentionUpdates"/>. Default <c>false</c>.
    /// </summary>
    [Parameter]
    public bool ShowAttentionToast { get; set; }

    private IAsyncDisposable? _attentionSubscription;
    private bool _attentionSubscribeStarted;

    /// <summary>
    /// Virtualize the rendering of the current page's rows. Paging is unaffected:
    /// data is still fetched and paged as usual, and the pager stays visible.
    /// 'Height' paramater should have a valid value when this is enabled.
    /// Independent of this flag, virtualization turns on automatically at page sizes of
    /// <see cref="AutoVirtualizeAt"/> or more — see there.
    /// </summary>
    [Parameter]
    public bool EnableVirtualization { get; set; }

    /// <summary>
    /// Page size at (or above) which the list virtualizes automatically, even when
    /// <see cref="EnableVirtualization"/> is not set. Rendering hundreds of full rows freezes the
    /// single-threaded WASM UI on every data load and lags every layout change, so large pages are
    /// unusable without virtualization. Small pages keep their natural height. Defaults to 50;
    /// set to 0 (or negative) to disable auto-virtualization.
    /// </summary>
    [Parameter]
    public int AutoVirtualizeAt { get; set; } = 50;

    /// <summary>
    /// Whether the grid actually virtualizes this render: the explicit flag, or a large page size.
    /// </summary>
    internal bool ShouldVirtualize => EnableVirtualization || (AutoVirtualizeAt > 0 && SelectedPageSize >= AutoVirtualizeAt);

    /// <summary>
    /// Sets the css height property for the Datagrid.
    /// </summary>
    [Parameter]
    public string Height { get; set; } = string.Empty;

    /// <summary>
    /// The height actually passed to the grid: the Height parameter when set; otherwise a viewport
    /// fallback when virtualizing (MudBlazor's Virtualize needs a fixed height to know its viewport).
    /// </summary>
    internal string EffectiveHeight
    {
        get
        {
            var height = !string.IsNullOrEmpty(Height)
                ? Height
                : ShouldVirtualize ? "65vh" : Height;

            // No fixed height to budget against: the list is free to grow either way.
            if (string.IsNullOrEmpty(height))
                return height;

            // MudBlazor applies Height to the scrolling table container, so the find bar above it
            // adds to the component's overall size and starts the page scrolling, which is the very
            // thing a fixed height is set to prevent. Deduct it instead, so the list occupies what
            // it always did. The length is a CSS variable that also sizes the bar itself, so this
            // arithmetic cannot drift from what is actually rendered.
            return DisableFind
                ? height
                : $"calc({height} - var(--shift-list-find-bar-height))";
        }
    }

    /// <summary>
    /// Estimated row height (px) used by virtualization to size its viewport. MudBlazor's default
    /// assumes 50px rows; a Dense grid renders ~36px rows, and an over-estimate causes blank
    /// stretches while scrolling fast. When unset (0), picked from Dense. Tune per list if rows
    /// have custom heights.
    /// </summary>
    [Parameter]
    public float VirtualizeItemSize { get; set; }

    internal float EffectiveItemSize => VirtualizeItemSize > 0
        ? VirtualizeItemSize
        : Dense ? 37f : 50f;

    /// <summary>
    /// Hides the toolbar's find box (Alt+F). The box narrows the rows already loaded on the current
    /// page and exists because the browser's own find-in-page cannot see rows that virtualization
    /// keeps out of the DOM — see <see cref="ShouldVirtualize"/>. It is not a filter: it never
    /// reaches the server, never touches <see cref="ODataFilters"/> or the filter panel, and is
    /// forgotten as soon as it is cleared.
    /// </summary>
    [Parameter]
    public bool DisableFind { get; set; }

    /// <summary>
    /// The title used for the form and the browser tab title.
    /// </summary>
    [Parameter]
    public string? Title { get; set; }

    [Parameter]
    public TypeAuth.Core.Actions.Action? TypeAuthAction { get; set; }

    /// <summary>
    /// The css value used for the toolbar's 'background-color'.
    /// Only RGB and Hex values work with 'NavIconFlatColor'.
    /// </summary>
    [Parameter]
    public string? NavColor { get; set; }

    /// <summary>
    /// When true, the toolbar's text color will be in white or black, depending on the contrast of the background.
    /// </summary>
    [Parameter]
    public bool NavIconFlatColor { get; set; }

    /// <summary>
    /// The icon displayed before the Form Title. (SVG string)
    /// </summary>
    [Parameter]
    public string IconSvg { get; set; } = @Icons.Material.Filled.List;

    /// <summary>
    /// Used to add custom elements to the start of the header toolbar.
    /// </summary>
    [Parameter]
    public RenderFragment? ToolbarStartTemplate { get; set; }

    /// <summary>
    /// Used to add custom elements to the end of the header toolbar.
    /// </summary>
    [Parameter]
    public RenderFragment? ToolbarEndTemplate { get; set; }

    /// <summary>
    /// Used to add custom elements to the header.
    /// </summary>
    [Parameter]
    public RenderFragment? HeaderTemplate { get; set; }

    /// <summary>
    /// Used to add custom elements to the controls section of the header toolbar.
    /// This section is only visible when the form is opened in a dialog.
    /// </summary>
    [Parameter]
    public RenderFragment? ToolbarControlsTemplate { get; set; }

    /// <summary>
    /// When true, the header toolbar will not be rendered, and neither are the buttons in it.
    /// </summary>
    [Parameter]
    public bool DisableHeaderToolbar { get; set; }

    /// <summary>
    /// When true, the Action Column will not be rendered.
    /// This is the only "Disable" option that is on by default: set it to false to show the column.
    /// </summary>
    [Parameter]
    public bool DisableActionColumn { get; set; } = true;

    /// <summary>
    /// When true, the Delete Filter will not be rendered.
    /// </summary>
    [Parameter]
    public bool DisableDeleteFilter { get; set; }

    /// <summary>
    /// Does nothing. Use <see cref="DisableGridEditor"/> to hide the column editor.
    /// </summary>
    [Parameter]
    [Obsolete("ColumnChooser is replaced with GridEditor. Use DisableGridEditor instead")]
    public bool DisableColumnChooser { get; set; }

    /// <summary>
    /// Disables the column editor menu.
    /// </summary>
    [Parameter]
    public bool DisableGridEditor { get; set; }

    /// <summary>
    /// When true, the 'Add' button will not be rendered.
    /// </summary>
    [Parameter]
    public bool DisableAdd { get; set; }

    /// <summary>
    /// When true, the form is more compact and smaller.
    /// </summary>
    [Parameter]
    public bool Dense { get; set; }

    /// <summary>
    /// Fires when a row is clicked, sends <c>DataGridRowClickEventArgs&lt;T&gt;</c> as argument.
    /// </summary>
    [Parameter]
    public EventCallback<ShiftEvent<DataGridRowClickEventArgs<T>>> OnRowClick { get; set; }

    /// <summary>
    /// Fires when form is closed, sends the form data when form is saved and null if cancelled.
    /// </summary>
    [Parameter]
    public EventCallback<object?> OnFormClosed { get; set; }

    /// <summary>
    /// Fires once, when the grid is created and before its first rows are loaded.
    /// To run code when the rows are there, use <see cref="OnDataLoaded"/>.
    /// </summary>
    [Parameter]
    public EventCallback OnLoad { get; set; }

    /// <summary>
    /// Fires each time the list has loaded a page of rows: the first load, and every later page, sort, filter and reload.
    /// It gives all the rows of the page and the total number of rows. It does not fire when the load fails.
    /// </summary>
    [Parameter]
    public EventCallback<GridData<T>> OnDataLoaded { get; set; }

    /// <summary>
    /// Does nothing. Use <see cref="OnSelectStateChanged"/>.
    /// </summary>
    [Parameter]
    [Obsolete("This event never fires. Use OnSelectStateChanged instead")]
    public EventCallback<HashSet<T>> OnSelectedItemsChanged { get; set; }
    
    [Parameter]
    public EventCallback<SelectState<T>> OnSelectStateChanged { get; set; }

    [Parameter]
    public Func<HttpRequestMessage, ValueTask<bool>>? OnBeforeRequest { get; set; }
    [Parameter]
    public Func<HttpResponseMessage, ValueTask<bool>>? OnResponse { get; set; }
    [Parameter]
    public Func<Exception, ValueTask<bool>>? OnError { get; set; }
    [Parameter]
    public Func<ODataDTO<T>?, ValueTask<bool>>? OnResult { get; set; }

    [Parameter]
    public RenderFragment<ListChildContext<T>>? ChildContent { get; set; }

    /// <summary>
    /// Whether to render or not render 'Entity ID' column
    /// </summary>
    [Parameter]
    public bool ShowIDColumn { get; set; } = true;

    /// <summary>
    /// The number of items to be displayed per page.
    /// </summary>
    [Parameter]
    public int? PageSize { get; set; }

    /// <summary>
    /// The page sizes that the user can choose from. When null: 5, 10, 50, 100, 250, 500 and 1000.
    /// <see cref="PageSize"/> is always one of the choices. When the size that the user chose before is no
    /// longer in the list, the list starts with <see cref="PageSize"/>, or else with the smallest size.
    /// </summary>
    [Parameter]
    public int[]? PageSizeOptions { get; set; }

    /// <summary>
    /// Enable and show Export button.
    /// Warning: The export button is still invisible if the user does not have export acess <see cref="ShiftSoftware.ShiftEntity.Core.GeneralActionTree.DataGridExport"/>.
    /// </summary>
    [Parameter]
    public bool EnableExport { get; set; }

    /// <summary>
    /// Disable sticky header, works only with Height and EnableVirtualization.
    /// </summary>
    [Parameter]
    public bool DisableStickyHeader { get; set; }

    /// <summary>
    /// When true, the pagination will not be rendered.
    /// </summary>
    [Parameter]
    public bool DisablePagination { get; set; }

    /// <summary>
    /// Disable column sorting.
    /// </summary>
    [Parameter]
    public bool DisableSorting { get; set; }

    /// <summary>
    /// Disables a feature where you can select multiple columns to sort. (Ctrl + Click)
    /// </summary>
    [Parameter]
    public bool DisableMultiSorting { get; set; }

    /// <summary>
    /// Disable column filtering.
    /// </summary>
    [Parameter]
    public bool DisableFilters { get; set; }

    /// <summary>
    /// Used to override any element in the Action column.
    /// </summary>
    [Parameter]
    public RenderFragment<CellContext<T>>? ActionsTemplate { get; set; }

    /// <summary>
    /// Give the form window an outline and disable elevation.
    /// </summary>
    [Parameter]
    public bool Outlined { get; set; }

    [Parameter]
    public Dictionary<string, SortDirection> Sort { get; set; } = [];

    [Parameter]
    public Action<ODataFilterGenerator>? Filter { get; set; }

    /// <summary>
    /// When true, row-click also toggles the checkbox state
    /// </summary>
    [Parameter]
    public bool SelectOnRowClick { get; set; } = false;

    /// <summary>
    /// Shows a button in the toolbar that opens the filter panel. Off by default.
    /// </summary>
    [Parameter]
    public bool EnableFilterPanel { get; set; }

    /// <summary>
    /// By default the filter panel gets an ID filter for free, so every list can look a row up by
    /// its key without the programmer declaring one. Set to <c>true</c> to leave it out. A list that
    /// declares its own filter on <c>ID</c> keeps that one — the automatic filter steps aside.
    /// Has no effect when <see cref="EnableFilterPanel"/> is false.
    /// </summary>
    [Parameter]
    public bool DisableIdFilter { get; set; }

    [Parameter]
    public bool FilterPanelDefaultOpen { get; set; }

    [Parameter]
    public bool FilterImmediate { get; set; }

    [Parameter]
    public RenderFragment? FilterTemplate {  get; set; }

    /// <summary>
    /// Adds a column with a Print button to every row. Off by default.
    /// </summary>
    [Parameter]
    public bool EnablePrintColumn { get; set; }

    [Parameter]
    public PrintFormConfig? PrintConfig { get; set; }

    /// <summary>
    /// When true, the Refresh button will not be rendered.
    /// </summary>
    [Parameter]
    public bool DisableReloadButton { get; set; }

    [Parameter]
    public string? SortedColgroupStyle { get; set; }

    [Parameter]
    public bool HighlightSortedColumn { get; set; }

    [Parameter]
    public bool HeaderNowrap { get; set; } = true;

    /// <summary>
    /// When true (default), long cell text is kept on a single line and clipped with an ellipsis (…)
    /// instead of wrapping to multiple lines. Set to false to let cells wrap. Can be overridden per
    /// column via the column's own CellNowrap. (The full text is always available via the cell's
    /// native hover tooltip, independent of this setting.)
    /// </summary>
    [Parameter]
    public bool CellNowrap { get; set; } = true;

    public Uri? CurrentUri { get; set; }
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Dictionary<KeyboardKeys, object> Shortcuts { get; set; } = [];
    public bool IsEmbed { get; private set; } = false;
    [Obsolete("Use SelectState.Items instead")]
    public HashSet<T> SelectedItems => SelectState.Items.ToHashSet();
    [Obsolete("Use SelectState.All instead")]
    public bool IsAllSelected => SelectState.All;
    public readonly SelectState<T> SelectState = new();

    internal Size IconSize = Size.Medium;
    internal DataServiceQuery<T> QueryBuilder { get; set; } = default!;
    internal bool RenderAddButton = false;
    internal int SelectedPageSize;
    internal int[] PageSizes = [ 5, 10, 50, 100, 250, 500, 1000 ];
    // Found by its tag, because an app can have its own column with the title "Actions".
    private const string ActionsColumnTag = "actions-column";
    internal bool? deleteFilter = false;
    internal string? ErrorMessage;
    private string? ErrorDetail;
    private ITypeAuthService? TypeAuthService;
    private string ToolbarStyle = string.Empty;
    internal SortMode SortMode = SortMode.Multiple;
    public ODataFilterGenerator ODataFilters { get; private set; } = new ODataFilterGenerator(true);
    private string PreviousFilters = string.Empty;
    private bool ReadyToRender = false;
    internal bool IsModalOpen { get; private set; }
    private bool IsGridEditorOpen = false;
    private bool IsDeleteColumnHidden = true;
    private DotNetObjectReference<ShiftList<T>>? dotNetRef;
    private string GridEditorHeight => string.IsNullOrWhiteSpace(Height) ? "350px" : $"calc({Height} - 50px)";
    public Dictionary<Guid, FilterModelBase> Filters { get; set; } = [];
    private Debouncer Debouncer { get; set; } = new Debouncer();
    private bool IsFilterPanelOpen { get; set; }
    public HashSet<Guid> ActiveOperations { get; set; } = [];
    private CancellationTokenSource? ReloadBlockTokenSource;
    public bool IsLoading { get; set; }

    private TaskCompletionSource<GridData<T>> IndefiniteReloadTask = new();
    private CancellationTokenSource? ReloadCancellationTokenSource { get; set; }

    #region Find

    // Find replaces the browser's Ctrl+F for this grid. Virtualization keeps off-screen rows out of
    // the DOM, so find-in-page can only see what is painted; this searches the DTOs themselves, and
    // therefore finds matches in rows the browser never rendered — and in columns the grid is not
    // even showing. It is deliberately NOT a filter: no request, no OData, no saved state.

    private MudTextField<string>? FindField;
    private string? FindText;
    private string[] FindTerms = [];
    private int FindMatchCount;

    // The page exactly as the server returned it. Find narrows a copy, so clearing the box restores
    // the page without another request.
    internal List<T> PageItems = [];
    private int PageTotalItems;

    // Set just before ReloadServerData so ServerReload knows to answer from PageItems instead of
    // going to the network.
    private bool FindReloadOnly;

    // "Every field joined and lowercased", one per row, aligned with its source list by index.
    // Built on the first keystroke only: a page nobody searches never pays for the reflection.
    private List<string>? FindHaystacks;
    private List<T>? FindHaystackSource;

    private List<T>? FindFilteredValues;
    private List<T>? FindFilteredValuesSource;

    // Unit Separator: a character no field value can contain, so a term can never match across the
    // boundary between two unrelated fields.
    private const char FieldSeparator = '\u001f';

    private static readonly PropertyInfo[] FindProperties = typeof(T)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(x => x.CanRead && x.GetIndexParameters().Length == 0 && IsFindableType(x.PropertyType))
        .ToArray();

    /// <summary>
    /// Rows the grid should show in Values mode: the list itself, or the subset matching the find
    /// box. MudBlazor pages <c>Items</c> on its own, so handing it a narrowed list is all it takes.
    /// </summary>
    internal List<T>? EffectiveValues
    {
        get
        {
            if (Values == null || FindTerms.Length == 0)
                return Values;

            if (FindFilteredValues == null || !ReferenceEquals(FindFilteredValuesSource, Values))
            {
                FindFilteredValuesSource = Values;
                FindFilteredValues = ApplyFind(Values);
                FindMatchCount = FindFilteredValues.Count;
            }

            return FindFilteredValues;
        }
    }

    /// <summary>How many rows the find box had to choose from: the rows currently loaded.</summary>
    internal int FindTotalCount => ServerData == null ? Values?.Count ?? 0 : PageItems.Count;

    internal bool IsFindActive => FindTerms.Length > 0;

    /// <summary>
    /// Rows find could not look at, because the server only sent this page. Zero in Values mode —
    /// there the grid holds the whole set and pages it itself, so find already covered everything.
    /// </summary>
    internal int FindUnsearchedCount => ServerData == null
        ? 0
        : Math.Max(0, PageTotalItems - PageItems.Count);

    /// <summary>
    /// Whether find gave an answer that only covers part of the data. This is the dangerous state:
    /// a match count that looks like a result while most of the table went unread, so a user
    /// concludes a record does not exist when it is two pages away. When it is false — a page that
    /// holds the whole set — saying nothing is right, and warning anyway would only teach people to
    /// ignore the warning.
    /// </summary>
    internal bool IsFindIncomplete => IsFindActive && FindUnsearchedCount > 0;

    internal string FindUnsearchedDisplay => FindUnsearchedCount.ToString("N0");

    internal string FindTotalDisplay => FindTotalCount.ToString("N0");

    /// <summary>
    /// Where to go when find isn't enough — appended to each scope message. Left off when this list
    /// has no filter panel, rather than pointing at something the user cannot open.
    /// </summary>
    private string FilterPanelHint => EnableFilterPanel ? " " + Loc["ListFindUseFilterPanel"] : string.Empty;

    internal string FindScopeChipText =>
        Loc["ListFindUnsearchedChip", FindTotalDisplay, FindUnsearchedDisplay] + FilterPanelHint;

    internal string FindScopeEmptyText =>
        Loc["ListFindUnsearchedEmpty", FindUnsearchedDisplay] + FilterPanelHint;

    /// <summary>
    /// The match count, worded rather than given as "n of m". The denominator in "1 of 100" is the
    /// page size, which tells the reader nothing and invites them to read the numerator as the
    /// whole answer. How much was left unread is said separately, by the scope warning.
    /// </summary>
    internal string FindMatchLabel => FindMatchCount switch
    {
        0 => Loc["ListFindNoMatchesShort"],
        1 => Loc["ListFindMatchCountSingle"],
        _ => Loc["ListFindMatchCount", FindMatchCount.ToString("N0")],
    };

    private static bool IsFindableType(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;

        return underlying.IsPrimitive
            || underlying.IsEnum
            || underlying == typeof(string)
            || underlying == typeof(decimal)
            || underlying == typeof(Guid)
            || underlying == typeof(DateTime)
            || underlying == typeof(DateTimeOffset)
            || underlying == typeof(DateOnly)
            || underlying == typeof(TimeOnly)
            || underlying == typeof(TimeSpan);
    }

    private async Task OnFindTextChanged(string? value)
    {
        var incoming = string.IsNullOrWhiteSpace(value) ? null : value;

        // The same text arriving twice costs a reload and a re-render for no change. It happens on
        // the clear button, which runs immediately and is then followed by the debounced empty
        // value it was racing.
        if (incoming == FindText)
            return;

        FindText = incoming;
        FindTerms = string.IsNullOrWhiteSpace(value)
            ? []
            : value.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (ServerData == null)
        {
            FindFilteredValues = null;

            // Counted here rather than off EffectiveValues: the toolbar's counter is built before
            // the grid's Items in the render tree, so a count assigned from that getter would
            // always be one render behind what the user sees.
            FindMatchCount = EffectiveValues?.Count ?? 0;

            StateHasChanged();
            return;
        }

        if (DataGrid == null)
            return;

        // The grid only takes rows from ServerData, so the new subset has to arrive through it.
        // ServerReload answers this one from the cached page instead of issuing a request. The flag
        // is set only once the call is certain to happen — a flag left standing would make the next
        // genuine reload (a page turn, a sort) answer from the stale page instead of the network.
        FindReloadOnly = true;

        await DataGrid.ReloadServerData();
    }

    private Task ClearFind() => OnFindTextChanged(null);

    /// <summary>
    /// Drives the find box from code, exactly as typing into it would: narrows the rows on screen
    /// to the matches, sends nothing to the server. <c>null</c> or empty clears it.
    /// </summary>
    internal Task SetFindText(string? text) => OnFindTextChanged(text);

    private async Task FindKeyDown(KeyboardEventArgs args)
    {
        if (args.Key != "Escape")
            return;

        if (!string.IsNullOrEmpty(FindText))
        {
            await ClearFind();
            return;
        }

        // Nothing to clear. The wrapper stops keydown from reaching the window-level handler (so
        // that Escape can mean "clear find"), so hand an empty box's Escape on to it by hand.
        await IShortcutComponent.SendKeys([KeyboardKeys.Escape]);
    }

    private List<T> ApplyFind(List<T> items)
    {
        if (FindTerms.Length == 0)
            return items;

        var haystacks = EnsureHaystacks(items);
        var matches = new List<T>();

        for (var i = 0; i < items.Count; i++)
        {
            var haystack = haystacks[i];
            var matched = true;

            // Every term must appear somewhere in the row, in any field and in any order, so
            // "ali baghdad" finds the Ali who lives in Baghdad.
            foreach (var term in FindTerms)
            {
                if (!haystack.Contains(term, StringComparison.Ordinal))
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
                matches.Add(items[i]);
        }

        return matches;
    }

    private List<string> EnsureHaystacks(List<T> items)
    {
        if (FindHaystacks != null && ReferenceEquals(FindHaystackSource, items) && FindHaystacks.Count == items.Count)
            return FindHaystacks;

        FindHaystackSource = items;
        FindHaystacks = items.ConvertAll(BuildHaystack);

        return FindHaystacks;
    }

    private static string BuildHaystack(T item)
    {
        var builder = new System.Text.StringBuilder();

        foreach (var property in FindProperties)
        {
            object? value;

            try
            {
                value = property.GetValue(item);
            }
            catch
            {
                // A computed property that throws on a partially-filled DTO must not break find.
                continue;
            }

            if (value == null)
                continue;

            // The separator keeps a term from matching across two unrelated fields.
            builder.Append(Stringify(value)).Append(FieldSeparator);
        }

        return builder.ToString().ToLowerInvariant();
    }

    private static string Stringify(object value) => value switch
    {
        string text => text,
        // Both spellings: the cell shows the display name, but the raw name is what a developer types.
        Enum enumValue => $"{enumValue} {enumValue.Describe()}",
        // Mirrors what PropertyColumnExtended renders for this type.
        DateTimeOffset offset => offset.DateTime.ToString(),
        _ => value.ToString() ?? string.Empty,
    };

    #endregion

    protected string GetRowClassname(T item, int colIndex)
    {
        var builder = new CssBuilder()
            .AddClass("is-deleted", item.IsDeleted)
            .AddClass("is-selected", SelectState.IsSelected(item));

        if (GetAttentionSeverity is not null)
        {
            var severity = GetAttentionSeverity(item);
            if (severity.HasValue)
            {
                builder.AddClass(severity.Value switch
                {
                    AttentionSeverity.Critical => "attention-row--critical",
                    AttentionSeverity.Warning => "attention-row--warning",
                    _ => "attention-row--info",
                });
            }
        }

        return builder.Build();
    }

    protected string SortedColgroupStylename =>
        new StyleBuilder()
            .AddStyle("background", "rgba(var(--mud-palette-primary-rgb), 0.25)", string.IsNullOrWhiteSpace(SortedColgroupStyle))
            .AddStyle(SortedColgroupStyle)
            .Build();

    protected string DataGridClass => 
        new CssBuilder()
            .AddClass("nowrap", HeaderNowrap)
            .Build();

    private List<Column<T>> DraggableColumns
    {
        get
        {
            if (DataGrid == null)
            {
                return [];
            }

            if (EnableSelection)
            {
                var count = DataGrid.RenderedColumns.Count;
                return DataGrid.RenderedColumns.GetRange(1, count - 1);
            }

            return DataGrid.RenderedColumns;
        }
    }

    internal Func<GridState<T>, CancellationToken, Task<GridData<T>>>? ServerData = default;

    private MudDataGrid<T>? _DataGrid;
    public MudDataGrid<T>? DataGrid
    {
        get => _DataGrid;
        set
        {
            _DataGrid = value;
            OnDataGridLoad();
            OnLoad.InvokeAsync();
        }
    }

    public bool ExportIsInProgress { get; private set; } = false;

    protected override void OnInitialized()
    {
        dotNetRef = DotNetObjectReference.Create(this);
        IsEmbed = ParentDisabled != null || ParentReadOnly != null;

        if (_hasAttentionSummary && GetAttentionSeverity is null)
        {
            _autoAttention = true;
            GetAttentionSeverity = item =>
            {
                var summary = (IHasAttentionSummary)item!;
                return summary.HasActiveAttention ? summary.HighestSeverity : null;
            };
        }

        if (!IsEmbed)
        {
            IShortcutComponent.Register(this);
        }

        if (Values == null && EntitySet == null)
        {
            throw new ArgumentNullException($"{nameof(Values)} and {nameof(EntitySet)} are null");
        }

        ShiftBlazorEvents.OnModalClosed += ShiftBlazorEvents_OnModalClosed;
        TypeAuthService = ServiceProvider.GetService<ITypeAuthService>();

        if (EntitySet != null)
        {
            string? url = IRequestComponent.GetPath(this);
            
            QueryBuilder = OData
                .CreateNewQuery<T>(EntitySet, url)
                .IncludeCount();
        }

        RenderAddButton = !(DisableAdd || ComponentType == null || (TypeAuthAction != null && TypeAuthService?.Can(TypeAuthAction, Access.Write) != true));
        IconSize = Dense ? Size.Medium : Size.Large;
        ToolbarStyle = $"{ColorHelperClass.GetToolbarStyles(NavColor, NavIconFlatColor)}border: 0;";
        ServerData = Values == null
            ? new Func<GridState<T>, CancellationToken, Task<GridData<T>>>(ServerReload)
            : default;

        // ShouldRender() gates renders on ReadyToRender so the grid does not paint before its first
        // load, and only ServerReload ever sets it. A Values-mode list has no load to wait for, so
        // without this it renders once and then ignores every StateHasChanged for the rest of its
        // life — which is why the find box had nothing to narrow.
        ReadyToRender = Values != null;
        SortMode = DisableSorting
                    ? SortMode.None
                    : DisableMultiSorting
                        ? SortMode.Single
                        : SortMode.Multiple;

        if (PageSizeOptions?.Where(x => x > 0).Distinct().Order().ToArray() is { Length: > 0 } sizes)
        {
            PageSizes = sizes;
        }

        if (PageSize != null && !PageSizes.Any(x => x == PageSize))
        {
            PageSizes = PageSizes.Append(PageSize.Value).Order().ToArray();
        }

        // Per-list preference first (keyed by GetIdentifier(), falling back internally to the
        // app-wide setting), then the developer-set parameter, then the framework default.
        SelectedPageSize = SettingManager.GetListPageSize(GetIdentifier()) ?? PageSize ?? DefaultAppSetting.ListPageSize;

        // An app that sets its own sizes does that for a reason, so an old or default size cannot go around them.
        if (PageSizeOptions != null && !PageSizes.Contains(SelectedPageSize))
            SelectedPageSize = PageSize ?? PageSizes[0];

        IsFilterPanelOpen = SettingManager?.GetFilterPanelState() ?? FilterPanelDefaultOpen;

        AddDefaultIdFilter();
    }

    // Fixed rather than generated so the automatic filter is recognisable later, when a filter the
    // host app declared on ID has to take precedence over it. Each list holds its own Filters
    // dictionary, so sharing the value across lists costs nothing.
    private static readonly Guid DefaultIdFilterId = new("6bd4e4b6-2a1c-4c05-8e3f-1f0f2f6a51d2");

    /// <summary>
    /// Gives the filter panel an ID filter unless the list opted out or declared its own. Filters
    /// are otherwise only ever declared by hand, which is why so many lists ended up with no way to
    /// look a row up by its key.
    /// </summary>
    private void AddDefaultIdFilter()
    {
        if (DisableIdFilter || !EnableFilterPanel)
            return;

        var idProperty = typeof(T).GetProperty(nameof(ShiftEntityDTOBase.ID));

        if (idProperty == null)
            return;

        // Equal, not Contains: IDs travel as hashed keys, so a substring of one means nothing.
        var filter = FilterModelBase.CreateFilter(nameof(ShiftEntityDTOBase.ID), idProperty.PropertyType, isDefault: true);
        filter.Id = DefaultIdFilterId;
        filter.Operator = ODataOperator.Equal;
        filter.UIOptions = new FilterUIOptions
        {
            Label = Loc["IdColumnHeaderText"],
            xs = 12,
            sm = 6,
            md = 4,
            lg = 3,
            xl = 3,
            xxl = 2,
        };
        filter.Clone();

        Filters[DefaultIdFilterId] = filter;
    }

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            if (!DisableGridEditor)
            {
                foreach (var column in DataGrid?.RenderedColumns ?? [])
                    GetColumnKey(column);

                _defaultColumns = DataGrid?.RenderedColumns.Select(x => (x, x.Hidden, x.StickyLeft, x.StickyRight)).ToList() ?? [];

                var columnStates = GetSavedColumnStates();
                HideDisabledColumns(columnStates);
                MakeColumnsSticky(columnStates);
                ReorderColumns(columnStates);
            }
        }
    }

    // Sticky-column offsets depend on rendered cell widths, so they must be refreshed after anything
    // that can change column widths: first render, a data load, or a column operation. They must NOT
    // be refreshed on every render — fixStickyColumn measures the DOM and injects CSS, and running it
    // per render (selection clicks, loading toggles, ...) forces needless style/layout work.
    // Window resizes are handled by a JS-side listener (fixAllStickyColumns).
    private bool _stickyStylesDirty = true;

    private System.Diagnostics.Stopwatch? _perfRenderTimer;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Timer started right before the post-data-load StateHasChanged: this render carried the new
        // rows into the DOM, so elapsed ≈ Blazor render + diff + DOM apply for the data.
        if (_perfRenderTimer is not null)
        {
            Console.WriteLine($"[ShiftListPerf] {typeof(T).Name}: render-after-data={_perfRenderTimer.ElapsedMilliseconds}ms");
            _perfRenderTimer = null;
        }

        if (_stickyStylesDirty)
        {
            _stickyStylesDirty = false;
            await JsRuntime.InvokeVoidAsync("fixStickyColumn", $"Grid-{Id}");
        }

        if (firstRender)
        {
            DropDefaultIdFilterIfRedundant();
            await SubscribeToAttentionUpdatesAsync();
        }
    }

    /// <summary>
    /// Filters declared by the host app register as children, so they only exist once the grid has
    /// rendered. By then a list that declares its own filter on ID has two — drop ours.
    /// </summary>
    private void DropDefaultIdFilterIfRedundant()
    {
        if (!Filters.ContainsKey(DefaultIdFilterId))
            return;

        var declaredElsewhere = Filters.Any(x =>
            x.Key != DefaultIdFilterId &&
            x.Value.Field == nameof(ShiftEntityDTOBase.ID));

        if (declaredElsewhere)
        {
            Filters.Remove(DefaultIdFilterId);
            StateHasChanged();
        }
    }

    /// <summary>
    /// On first render, subscribes to the attention hub for this list's entity type when either
    /// real-time switch is set. A failed connection is swallowed — real-time is a progressive
    /// enhancement and must never break the list.
    /// </summary>
    private async Task SubscribeToAttentionUpdatesAsync()
    {
        if (_attentionSubscribeStarted || !(ListenForAttentionUpdates || ShowAttentionToast))
            return;

        _attentionSubscribeStarted = true;

        // The hub keys groups by the entity name, which the list already names via EntitySet (its
        // OData identity). Take the first path segment so a custom endpoint like
        // "ProductCategory/custom-list" still resolves to "ProductCategory". A Values-mode list
        // (no EntitySet) has no server entity to watch, so it doesn't subscribe.
        var entityType = EntitySet?.Split('/', 2)[0];
        if (string.IsNullOrWhiteSpace(entityType))
            return;

        var config = SettingManager.Configuration;
        var baseAddress = BaseUrl
            ?? (BaseUrlKey is not null ? config.ExternalAddresses.TryGet(BaseUrlKey) : null)
            ?? config.BaseAddress;

        if (string.IsNullOrWhiteSpace(baseAddress))
            return;

        try
        {
            _attentionSubscription = await AttentionHubClient.SubscribeAsync(baseAddress, entityType, OnAttentionRaised);
        }
        catch
        {
            // No real-time updates this session; the list still works and refreshes on user action.
        }
    }

    private Task OnAttentionRaised(AttentionRealtimePayload payload) => InvokeAsync(() =>
    {
        // Toast only on a raise; a clear drops the row tint silently via the reload below.
        if (ShowAttentionToast && payload.Kind == AttentionRealtimeKind.Raised)
            Snackbar.Add(Loc["AttentionRealtimeToast"], Severity.Info);

        if (ListenForAttentionUpdates)
            Reload();
    });

    protected override bool ShouldRender()
    {
        return ReadyToRender;
    }

    private List<T>? _previousValues;

    protected override void OnParametersSet()
    {
        // Values-mode lists get new rows via this parameter (no ServerReload), so a changed
        // reference is the data-load signal that sticky-column offsets need a refresh.
        if (!ReferenceEquals(Values, _previousValues))
        {
            _previousValues = Values;
            _stickyStylesDirty = true;
            UpdateSelectionOfValues();
        }

        if (Filter != null)
        {
            var filter = new ODataFilterGenerator(true, Id);
            Filter.Invoke(filter);
            ODataFilters.Add(filter);
        }

        var currentFilters = ODataFilters.ToString();

        if (currentFilters != PreviousFilters)
        {
            PreviousFilters = currentFilters;
            SelectState.Clear();
            DataGrid?.ReloadServerData();
        }

        if (DataGrid == null)
        {
            return;
        }

        // Should only check on DisableActionColumn paramater change
        if (DisableActionColumn)
        {
            var actionColumn = DataGrid.RenderedColumns.LastOrDefault(x => x.Tag as string == ActionsColumnTag);
            DataGrid.RenderedColumns.Remove(actionColumn);
        }

        // EnableVirtualization used to switch the OData URL between unpaged and paged (see BuildODataUrl),
        // so flipping it required refetching. Virtualization is now render-only — the URL is the same
        // either way — so no reload is needed when the flag changes.
        //if (DataGrid.Virtualize != EnableVirtualization && Values == null)
        //{
        //    DataGrid.ReloadServerData();
        //}
    }

    /// <summary>
    /// Opens a dialog form to create a new item or edit an existing one.
    /// </summary>
    /// <param name="key">The unique ID of the item to be edited. If null, the form will be in 'Create' mode.</param>
    /// <returns>The data of the created or edited item after the dialog is closed. Returns null if the form is not saved.</returns>
    public async Task ViewAddItem(object? key = null)
    {
        if (ComponentType != null)
        {
            var result = await OpenDialog(ComponentType, key, ModalOpenMode.Popup, this.AddDialogParameters);
            await OnFormClosed.InvokeAsync(result?.Data);
        }
    }

    /// <summary>
    /// Opens a dialog window.
    /// </summary>
    /// <param name="ComponentType">The type of component to be opened.</param>
    /// <param name="key">The unique ID of the item to be opened.</param>
    /// <param name="openMode">Specifies how the dialog window opens.</param>
    /// <param name="parameters">The parameters to be passed to the component.</param>
    /// <returns>A DialogResult object representing the outcome of the dialog.</returns>
    /// <remarks>
    /// The grid reloads when the dialog closes with data, i.e. when the form marked itself changed
    /// (see <see cref="ShiftFormBasic{T}.MarkAsChanged"/>); a cancelled dialog leaves it alone.
    /// <para>
    /// <see cref="OnFormClosed"/> is deliberately NOT invoked here. It reports on this list's own
    /// item form and is raised by <see cref="ViewAddItem"/>, which always opens
    /// <c>ComponentType</c>. This method opens an arbitrary component — button and foreign columns
    /// use it to open a <em>different</em> entity's form — so raising the event here would hand
    /// handlers a DTO of an unrelated type. The reload above still happens either way.
    /// </para>
    /// </remarks>
    public async Task<DialogResult?> OpenDialog(Type ComponentType, object? key = null, ModalOpenMode openMode = ModalOpenMode.Popup, Dictionary<string, object>? parameters = null)
    {
        IsModalOpen = true;
        try
        {
            var result = await ShiftModal.Open(ComponentType, key, openMode, parameters);
            if (result != null && result.Canceled != true)
            {
                await DataGrid!.ReloadServerData();
            }
            return result;
        }
        finally
        {
            // Also when the dialog failed to open. Otherwise the list would never reload
            // again when a form above it closes (see ShiftBlazorEvents_OnModalClosed).
            IsModalOpen = false;
        }
    }

    /// <summary>
    /// Asynchronously sets the sorting configuration for the data grid.
    /// </summary>
    /// <param name="field">The field by which the data should be sorted.</param>
    /// <param name="sortDirection">The direction of sorting (ascending or descending).</param>
    public async Task SetSortAsync(string field, SortDirection sortDirection)
    {
        if (DataGrid != null)
        {
            await DataGrid.SetSortAsync(field, sortDirection, null);
        }
    }

    /// <summary>
    /// Sets the sorting configuration for the data grid.
    /// </summary>
    /// <param name="field">The field by which the data should be sorted.</param>
    /// <param name="sortDirection">The direction of sorting (ascending or descending).</param>
    /// <remarks>When the list is already sorted by this field, the new direction replaces the old one.</remarks>
    public void SetSort(string field, SortDirection sortDirection)
    {
        if (DataGrid != null)
        {
            var index = DataGrid.SortDefinitions.TryGetValue(field, out var current) ? current.Index : DataGrid.SortDefinitions.Count;
            DataGrid.SortDefinitions[field] = new SortDefinition<T>(field, sortDirection == SortDirection.Descending, index, default!);
        }
        InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Adds a filter to the data grid.
    /// </summary>
    /// <param name="id">Unique identifier for this filter, used to update or remove it later.</param>
    /// <param name="field">The field to apply the filter on.</param>
    /// <param name="op">The comparison operator for the filter (e.g., Equal, GreaterThan).</param>
    /// <param name="value">The value to compare against for the filter.</param>
    public void AddFilter(Guid id, string field, ODataOperator op, object? value = null)
    {
        ODataFilters.Add(field, op, value, id);
    }

    public void GridStateHasChanged()
    {
        // Called when grid CONTENT changed outside the normal data-load path (e.g. ForeignColumn
        // filling its cells after its deferred fetch). New content can redistribute auto-layout
        // column widths, so the sticky offsets must be re-measured on the upcoming render.
        _stickyStylesDirty = true;
        StateHasChanged();
    }

    public async ValueTask HandleShortcut(KeyboardKeys key)
    {
        switch (key)
        {
            case KeyboardKeys.Escape:
                if (IsGridEditorOpen)
                {
                    CloseGridEditor();
                    StateHasChanged();
                }
                else
                {
                    CloseDialog();
                }
                break;
            case KeyboardKeys.KeyA:
                if (RenderAddButton)
                    await ViewAddItem();
                break;
            case KeyboardKeys.KeyE:
                if (RenderExport)
                    await ExportList();
                break;
            case KeyboardKeys.KeyC:
                if (!DisableGridEditor)
                    OpenGridEditor();
                break;
            case KeyboardKeys.KeyF:
                if (!DisableFind && FindField != null)
                {
                    await FindField.FocusAsync();
                    // Select what is already there so a second Alt+F starts a fresh search.
                    await FindField.SelectAsync();
                }
                break;
        }
    }

    private async Task<GridData<T>> ServerReload(GridState<T> state, CancellationToken cancellationToken = default)
    {
        // A find-box keystroke only needs the page we already hold re-narrowed. Answer it here and
        // return before the first await, so the task is already complete when MudBlazor awaits it:
        // no request, and no loading flicker between its Loading=true and Loading=false. TotalItems
        // stays the server's real count, so the pager keeps telling the truth about the dataset
        // rather than reporting however many rows happen to match.
        if (FindReloadOnly)
        {
            FindReloadOnly = false;

            var found = ApplyFind(PageItems);
            FindMatchCount = found.Count;

            // Fewer (or more) rows can redistribute auto-layout column widths.
            _stickyStylesDirty = true;

            // This path returns before the finally below, so nothing else renders this component.
            // The grid re-renders its own rows either way, but the find bar is ours — without this
            // the match count and the scope warning keep whatever they said before the keystroke.
            StateHasChanged();

            return new GridData<T> { Items = found, TotalItems = PageTotalItems };
        }

        IsLoading = true;
        StateHasChanged();

        // Check if there are any active operations,
        // if so, wait for them to finish before proceeding,
        // only if it is the first request.
        // Operations could be things like Filter, Sort...
        if (!ReadyToRender && ActiveOperations.Count > 0)
        {
            try
            {
                ReloadBlockTokenSource = new CancellationTokenSource();
                await Task.Delay(300, ReloadBlockTokenSource.Token);
            }
            catch (Exception) { }

            ReloadBlockTokenSource?.Dispose();
            ReloadBlockTokenSource = null;
        }

        ReloadCancellationTokenSource?.Cancel();
        ReloadCancellationTokenSource?.Dispose();
        ReloadCancellationTokenSource = new CancellationTokenSource();
        var cts = ReloadCancellationTokenSource;
        
        GridData<T> gridData = new();

        // Always the whole page, never the find subset: ForeignColumn resolves its cells from this
        // event and replaces its cache wholesale, so narrowing it would leave the rows find is
        // currently hiding without foreign values the moment the box is cleared.
        List<T> boundItems = [];

        bool preventDefault = false;
        bool loaded = false;
        ErrorMessage = null;

        try
        {
            // Save the current PageSize as this list's preference (per-list, not app-wide).
            if (state.PageSize != SelectedPageSize)
            {
                SettingManager.SetListPageSize(GetIdentifier(), state.PageSize);
                SelectedPageSize = state.PageSize;
            }

            var url = BuildODataUrl(state);
            if (string.IsNullOrWhiteSpace(url))
                throw new Exception(Loc["DataReadUrlError"]);

            CurrentUri = new Uri(url!);
            var content = await IODataRequestComponent<T>.GetFromJsonAsync(this, CurrentUri, cts.Token);

            if (content == null)
            {
                preventDefault = true;
                return gridData;
            }

            // Keep the page as the server sent it: an active find narrows a copy, so clearing the
            // box puts every row back without another request.
            PageItems = content.Value ?? [];
            PageTotalItems = (int?)content.Count ?? PageItems.Count;
            boundItems = PageItems;
            SelectState.UpdateItems(PageItems);

            var visibleItems = ApplyFind(PageItems);
            FindMatchCount = visibleItems.Count;

            gridData = new GridData<T>
            {
                Items = visibleItems,
                TotalItems = PageTotalItems,
            };

            SelectState.SetListTotal(gridData.TotalItems);
            loaded = true;

            //await OnFetch.InvokeAsync(content.Value);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            // the only way to cancel the request is when the user calls another
            // ServerReload method while the previous request is still in progress.
            // We return an indefinite task to prevent MudBlazor from stopping the loading animation.
            // We later resolve this task when the request is completed.
            return await IndefiniteReloadTask.Task;
        }
        catch (JsonException e)
        {
            if (OnError != null && !(await OnError.Invoke(e)))
            {
                return gridData;
            }

            ErrorMessage = Loc["DataParseError"];
            ErrorDetail = e.Message;
        }
        catch (ShiftEntityException e)
        {
            if (OnError != null && !(await OnError.Invoke(e)))
            {
                return gridData;
            }
            ErrorMessage = $"{e.Message.Title}: {e.Message.Body}";
            ErrorDetail = e.Message.Body;
        }
        catch (Exception e)
        {
            if (OnError != null && !(await OnError.Invoke(e)))
            {
                return gridData;
            }

            ErrorMessage = e.Message;
            ErrorDetail = e.ToString();
        }
        finally
        {
            ReadyToRender = true;

            if (ReferenceEquals(cts, ReloadCancellationTokenSource))
            {
                IndefiniteReloadTask.SetResult(gridData);
                IndefiniteReloadTask = new();
                IsLoading = false;

                // Nobody knows how many rows a failed filter has, so "select all" must not show an old number.
                if (!loaded && !preventDefault)
                    SelectState.SetListTotal(0);

                if (!preventDefault)
                {
                    ShiftBlazorEvents.TriggerOnBeforeGridDataBound(new KeyValuePair<Guid, List<object>>(Id, boundItems.ToList<object>()));
                }

                // New rows can change column widths, which the sticky-column offsets are computed from.
                _stickyStylesDirty = true;

                if (ShiftListPerfProbe.LogTimings)
                    _perfRenderTimer = System.Diagnostics.Stopwatch.StartNew();

                StateHasChanged();

                if (_selectionClearedByFilter)
                {
                    _selectionClearedByFilter = false;
                    _ = RaiseAfterLoad(() => OnSelectStateChanged.InvokeAsync(SelectState));
                }

                if (loaded)
                    _ = RaiseAfterLoad(() => OnDataLoaded.InvokeAsync(new GridData<T> { Items = boundItems, TotalItems = PageTotalItems }));
            }


        }

        return gridData;
    }

    private async Task RaiseAfterLoad(Func<Task> raise)
    {
        // Let the grid take the rows first, so the app can read or reload the list from its event.
        await Task.Yield();

        try
        {
            await InvokeAsync(raise);
        }
        catch (Exception e)
        {
            // Nobody awaits this method, so without this line an error in the app's code would disappear.
            await DispatchExceptionAsync(e);
        }
    }

    private DataServiceQuery<T> BuildSort(GridState<T> state, DataServiceQuery<T> builder)
    {
        try
        {
            // Convert MudBlazor's SortDefinitions to OData query
            if (state.SortDefinitions.Count > 0)
            {
                var sortList = state.SortDefinitions.ToODataFilter();
                builder = builder.AddQueryOption("$orderby", string.Join(',', sortList));
            }
        }
        catch (Exception e)
        {
            ErrorMessage = Loc["GridSortError"];
            MessageService.Error(ErrorMessage, e.Message, e!.ToString(), buttonText: Loc["DropdownViewButtonText"]);
        }

        return builder;
    }

    private DataServiceQuery<T> BuildFilter(GridState<T> state, DataServiceQuery<T> builder)
    {
        // Remove multiple empty filters but keep the last added empty filter
        // state.FilterDefinitions is same as DataGrid!.FilterDefinitions
        var emptyFields = state.FilterDefinitions
            .Where(x => x.Value == null && x.Operator != FilterOperator.String.Empty && x.Operator != FilterOperator.String.NotEmpty)
            .ToList();

        for (var i = 0; i < Math.Max(0, emptyFields.Count - 1); i++)
        {
            DataGrid!.FilterDefinitions.Remove(emptyFields[i]);
        }

        try
        {
            var filterPanel = Filters.Select(x => x.Value.ToODataFilter().ToString()).Where(x => !string.IsNullOrWhiteSpace(x));

            // Convert MudBlazor's FilterDefinitions to OData query
            var userFilters = state.FilterDefinitions.ToODataFilter().Select(x => string.Join(" or ", x));

            var filterList = new List<string>();
            filterList.AddRange(userFilters);
            filterList.AddRange(filterPanel);

            if (ODataFilters.Count > 0)
                filterList.Add(ODataFilters.ToString());

            if (filterList.Count > 0)
            {
                var filterQueryString = $"({string.Join(") and (", filterList)})";
                builder = builder.AddQueryOption("$filter", filterQueryString);
                // The values in this text are escaped for a URL ('&' is "%26"). A bulk action sends the
                // filter in the request body, where nothing turns them back, so "a&b" would find no row.
                _selectionClearedByFilter |= SelectState.SetListFilter(Uri.UnescapeDataString(filterQueryString));
            }
            else
            {
                _selectionClearedByFilter |= SelectState.SetListFilter(null);
            }
        }
        catch (Exception e)
        {
            ErrorMessage = Loc["GridFilterError"];
            MessageService.Error(Loc["ShiftListFilterParseError"], e.Message, e!.ToString(), buttonText: Loc["DropdownViewButtonText"]);
        }

        return builder;
    }

    private string? BuildODataUrl(GridState<T> state)
    {
        var builder = QueryBuilder;

        builder = BuildSort(state, builder);
        builder = BuildFilter(state, builder);

        var builderQueryable = builder.AsQueryable();

        // Apply pagination values.
        // EnableVirtualization used to skip $skip/$top here — an incomplete attempt at scroll-based server
        // virtualization that in practice fetched the entire entity set in one request. Virtualization is
        // now render-only (it virtualizes the current page's rows), so pagination always applies.
        // If scroll-based server loading is ever revisited, build it on MudDataGrid's VirtualizeServerData.
        //if (!EnableVirtualization)
        builderQueryable = builderQueryable
            .Skip(state.Page * state.PageSize)
            .Take(state.PageSize);

        return builderQueryable.ToString();
    }

    private void ShiftBlazorEvents_OnModalClosed(object? sender, object? data)
    {
        // Use Shortcut components to find out if the datagrid is on top of the component list.
        // The registry can hold fewer than two entries (the closing modal was opened from a page
        // with nothing registered), and DataGrid is null until the grid renders or when read
        // access is denied — neither should throw from inside ShiftModal.Close.
        if (!IsModalOpen)
        {
            var compId = IShortcutComponent.GetComponent(^2)?.Id;

            if (compId == Id && data != null)
            {
                DataGrid?.ReloadServerData();
            }
        }
    }

    internal void OnDataGridLoad()
    {
        foreach (var sort in Sort)
        {
            SetSort(sort.Key, sort.Value);
        }
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="delete">
    /// true: only get deleted items.
    /// false: only get active items.
    /// null: get all.
    /// </param>
    /// <returns></returns>
    /// <exception cref="NotImplementedException"></exception>
    internal void FilterDeleted(bool? delete = null)
    {
        DataGrid!.FilterDefinitions.RemoveAll(x => x.Column!.PropertyName == nameof(ShiftEntityDTOBase.IsDeleted));

        switch (delete)
        {
            case true:
                DataGrid!.FilterDefinitions.Add(CreateDeleteFilter());
                break;
            case false:
                DataGrid!.FilterDefinitions.Add(CreateDeleteFilter(false));
                break;
            case null:
                DataGrid!.FilterDefinitions.Add(CreateDeleteFilter());
                DataGrid!.FilterDefinitions.Add(CreateDeleteFilter(false));
                break;
        }

        _ = DataGrid?.ReloadServerData();
    }

    private bool RenderDeleteFilter => !DisableDeleteFilter && Values == null;

    private bool RenderExport => EnableExport &&
        (TypeAuthService is null || TypeAuthService.CanAccess(ShiftSoftware.ShiftEntity.Core.GeneralActionTree.DataGridExport));

    private bool HasMoreActions => !DisableGridEditor || RenderExport || RenderDeleteFilter;

    private List<bool> DeletedFilterValues => DataGrid?.FilterDefinitions
        .Where(x => x.Column?.PropertyName == nameof(ShiftEntityDTOBase.IsDeleted))
        .Select(x => x.Value)
        .OfType<bool>()
        .Distinct()
        .ToList() ?? [];

    /// <summary>Whether a filter brings deleted rows into the list. Without a filter the server leaves them out.</summary>
    internal bool ShowsDeletedRows => DeletedFilterValues.Contains(true);

    /// <summary>The choice of the user: true for deleted rows only, false for active rows only, null for both.</summary>
    internal bool? DeletedFilter => DeletedFilterValues is [var only] ? only : null;

    private FilterDefinition<T> CreateDeleteFilter(bool value = true)
    {
        return new FilterDefinition<T>
        {
            Column = DataGrid!.GetColumnByPropertyName<T>(nameof(ShiftEntityDTOBase.IsDeleted)),
            Operator = FilterOperator.String.Equal,
            Value = value,
        };
    }

    private void CloseDialog()
    {
        if (MudDialog != null)
        {
            ShiftModal.Close(MudDialog);
            IShortcutComponent.Remove(Id);
        }
    }

    private async Task RowClickHandler(DataGridRowClickEventArgs<T> args)
    {
        if (OnRowClick.HasDelegate)
        {
            if (await OnRowClick.PreventableInvokeAsync(args)) return;
        }

        if (SelectOnRowClick)
        {
            await SelectRow(args.Item);
        }
    }

    public string GetIdentifier()
    {
        return $"{EntitySet}_{typeof(T).Name}";
    }

    #region Columns

    // Separate from GetIdentifier(), which is also the key of the saved filters and the page size.
    private string GetColumnLayoutIdentifier() =>
        string.IsNullOrWhiteSpace(ListId) ? GetIdentifier() : $"{GetIdentifier()}_{ListId}";

    private List<ColumnState> GetSavedColumnStates()
    {
        var identifier = GetColumnLayoutIdentifier();

        // An empty layout counts as saved: it is what "reset" leaves behind.
        if (SettingManager.Settings.ColumnStates?.ContainsKey(identifier) != true)
            identifier = GetIdentifier();

        return SettingManager.GetColumnState(identifier);
    }

    // Two columns can show the same property. The number that tells them apart follows the order in
    // which the page declares them, so it is given once, before the user's own order is applied.
    private readonly Dictionary<Column<T>, string> _columnKeys = new(ReferenceEqualityComparer.Instance);

    /// <summary>A name for the column that is the same in every language, or null when it has none.</summary>
    private string? GetColumnKey(Column<T> column)
    {
        if (_columnKeys.TryGetValue(column, out var key))
            return key;

        // A column without a property gets a new Guid as its property name on every page load.
        var name = !string.IsNullOrWhiteSpace(column.PropertyName) && !Guid.TryParse(column.PropertyName, out _)
            ? column.PropertyName
            : column.Tag as string;

        if (string.IsNullOrWhiteSpace(name))
            return null;

        // A column that the page removed gives its name back, so the same column gets it when it returns.
        foreach (var removed in _columnKeys.Keys.Where(x => DataGrid?.RenderedColumns.Contains(x) != true).ToList())
            _columnKeys.Remove(removed);

        key = name;
        for (var i = 2; _columnKeys.ContainsValue(key); i++)
            key = $"{name}#{i}";

        return _columnKeys[column] = key;
    }

    // After a render, Hidden holds what the page declares again, not what the user chose.
    private readonly Dictionary<Column<T>, bool> _hiddenByUser = new(ReferenceEqualityComparer.Instance);

    private bool IsHidden(Column<T> column) => _hiddenByUser.TryGetValue(column, out var hidden) ? hidden : column.Hidden;

    private Column<T>? FindColumn(IEnumerable<Column<T>> columns, ColumnState state) => state.Key == null
        ? columns.FirstOrDefault(x => x.Title == state.Title)
        : columns.FirstOrDefault(x => GetColumnKey(x) == state.Key);

    #pragma warning disable BL0005 // Component parameter should not be set outside of its component.
    private async Task ColumnHiddenStateChanged(Column<T> column, bool hidden)
    {
        column.Hidden = hidden;
        _hiddenByUser[column] = hidden;
        await SaveColumnState();
    }

    private void HideDisabledColumns(List<ColumnState> columnStates)
    {
        var columns = DataGrid?.RenderedColumns.Where(x => (x.Hideable ?? DataGrid?.Hideable) == true);
        if (columns == null || !columns.Any())
        {
            return;
        }

        try
        {
            foreach (var item in columnStates)
            {
                var column = FindColumn(columns, item);

                if (column?.Title == @Loc["IsDeletedColumnHeaderText"])
                {
                    IsDeleteColumnHidden = !item.Visible;
                } 
                else if (column != null)
                {
                    column.Hidden = !item.Visible;
                    _hiddenByUser[column] = !item.Visible;
                    _ = item.Visible == true
                        ? column?.ShowAsync()
                        : column?.HideAsync();
                }
            }

            foreach (var item in columns)
            {
                item.HiddenChanged = new EventCallback<bool>(this, async delegate(bool value) { await ColumnHiddenStateChanged(item, value); });
            }
        }
        catch (Exception e)
        {
            MessageService.Error(Loc["HideDisabledColumnError"], e.Message, e.ToString(), buttonText: Loc["DropdownViewButtonText"]);
        }
    }

    private void MakeColumnsSticky(List<ColumnState> columnStates)
    {
        if (DataGrid == null || columnStates.Count == 0)
        {
            return;
        }

        foreach (var item in columnStates)
        {
            var column = FindColumn(DataGrid.RenderedColumns, item);
            if (column != null)
            {
                column.StickyLeft = column.StickyRight = item.Sticky;
            }
        }
    }

    private async Task ToggleSticky(Column<T> column, bool sticky)
    {
        column.StickyLeft = sticky;
        column.StickyRight = sticky;
        await SaveColumnState();
    }
    #pragma warning restore BL0005

    private void ReorderColumns(List<ColumnState> columnStates)
    {
        // This methods needs some rework and testing
        if (DataGrid == null || columnStates.Count == 0)
        {
            return;
        }

        // reorder the columns
        var draggableColumns = DraggableColumns.ToList();
        var reorderedColumns = columnStates
            .Select(x => FindColumn(draggableColumns, x))
            .OfType<Column<T>>()
            .Distinct()
            .ToList();

        // add any missing columns in columnState
        reorderedColumns.AddRange(draggableColumns.Except(reorderedColumns).ToList());

        // add select column at the beginning after reordering
        if (EnableSelection)
        {
            reorderedColumns.Insert(0, DataGrid.RenderedColumns.First());
        }

        DataGrid.RenderedColumns.Clear();
        DataGrid.RenderedColumns.AddRange(reorderedColumns);
    }

    private async Task ColumnOrderUpdated(MudItemDropInfo<Column<T>> dropItem)
    {
        if (dropItem.Item != null)
            await MoveColumn(dropItem.Item, dropItem.IndexInZone);
    }

    /// <summary>Moves a column to a position in the column editor, which does not hold the select column.</summary>
    internal async Task MoveColumn(Column<T> column, int index)
    {
        if (DataGrid == null)
            return;

        DataGrid.RenderedColumns.Remove(column);
        DataGrid.RenderedColumns.Insert(EnableSelection ? index + 1 : index, column);

        DropContainerHasChanged();

        await SaveColumnState();
    }

    private bool CanMove(Column<T> column, int step)
    {
        var columns = DraggableColumns;
        var index = columns.IndexOf(column) + step;
        return index >= 0 && index < columns.Count;
    }

    private async Task MoveColumnByButton(Column<T> column, int step)
    {
        if (!CanMove(column, step))
            return;

        await MoveColumn(column, DraggableColumns.IndexOf(column) + step);

        // The row is in a new place now. Keep the focus on it, so the next key press moves the same column.
        await Task.Yield();
        var button = _moveButtons.GetValueOrDefault((column, CanMove(column, step) ? step : -step));
        if (button != null)
            await button.FocusAsync();
    }

    private ValueTask SaveColumnState()
    {
        var columns = DataGrid?.RenderedColumns.Where(x => (x.Hideable ?? DataGrid?.Hideable) == true);
        if (columns == null || !columns.Any())
        {
            return ValueTask.CompletedTask;
        }

        var columnStates = columns.Select(x => new ColumnState
        {
            Key = GetColumnKey(x),
            Title = x.Title,
            Visible = !IsHidden(x),
            Sticky = x.StickyLeft,
        }).ToList();

        // Defer the sticky-offset refresh to OnAfterRenderAsync: a direct fixStickyColumn call here
        // would measure the PRE-re-render DOM (the column operation hasn't been applied yet). Set
        // unconditionally — unpinning the last sticky column also needs a pass to clear stale CSS.
        _stickyStylesDirty = true;

        SettingManager.SetColumnState(GetColumnLayoutIdentifier(), columnStates);
        return ValueTask.CompletedTask;
    }

    private void OpenGridEditor()
    {
        DropContainerHasChanged();
        IsGridEditorOpen = true;
    }

    private void CloseGridEditor()
    {
        IsGridEditorOpen = false;
    }

    // The columns as the page declares them, before the saved layout of the user is applied.
    private List<(Column<T> Column, bool Hidden, bool StickyLeft, bool StickyRight)> _defaultColumns = [];

    #pragma warning disable BL0005 // The list owns these columns and changes them on purpose.
    internal async Task ResetColumnSettings()
    {
        foreach (var (column, hidden, stickyLeft, stickyRight) in _defaultColumns)
        {
            column.StickyLeft = stickyLeft;
            column.StickyRight = stickyRight;

            if (column.PropertyName == nameof(ShiftEntityDTOBase.IsDeleted))
                IsDeleteColumnHidden = hidden;

            await (hidden ? column.HideAsync() : column.ShowAsync());
            _hiddenByUser.Remove(column);
        }

        if (DataGrid != null)
        {
            var defaults = _defaultColumns.Select(x => x.Column).Where(DataGrid.RenderedColumns.Contains).ToList();
            var added = DataGrid.RenderedColumns.Except(defaults).ToList();
            DataGrid.RenderedColumns.Clear();
            DataGrid.RenderedColumns.AddRange([.. defaults, .. added]);
        }

        // Last, because showing a column also saves the layout.
        SettingManager.SetColumnState(GetColumnLayoutIdentifier(), []);
        _stickyStylesDirty = true;
        DropContainerHasChanged();
    }
    #pragma warning restore BL0005

    #endregion

    internal async Task RerenderDataGrid()
    {
        await InvokeAsync(StateHasChanged);
    }

        #region Export  

        public static Dictionary<string, string>? GetEnumMap(Type? enumType)
        {
            if (enumType == null || !enumType.IsEnum)
                return null;

            var result = new Dictionary<string, string>();

            foreach (Enum val in Enum.GetValues(enumType))
            {
                var description = val.Describe(); //description ?? name;

                // Add both string and int representations of the enum value
                // This is useful for cases where the enum value is used as a string in some contexts and as an integer in others.

                //The Name property of the enum value is used as the key for the string representation.
                result[val.ToString()] = description;
                // ["SomeEnum"] = "Some Description"


                //The integer value of the enum is converted to a string and used as the key for the integer representation.
                result[Convert.ToInt32(val).ToString()] = description;
                // ["1"] = "Some Description"
            }

            return result;
        }

        // Says which rows the running export takes. Null when it takes the whole list.
        private string? ExportDescription;

        internal async Task ExportList()
        {
            if (ExportIsInProgress)
                return;

            try
            {
                this.ExportIsInProgress = true;

                var payload = BuildExportPayload();
                ExportDescription = payload.Description;

                Snackbar.RemoveByKey($"export_table_{payload.Name}");
                MessageService.Show($"📦 '{payload.Name}' export started. {payload.Description}".TrimEnd(), severity: Severity.Info, modalColor: Color.Info, icon: Icons.Material.TwoTone.FileCopy, key: $"export_table_{payload.Name}");

                await JsRuntime.InvokeVoidAsync("tableExport", payload, dotNetRef);
            }
            catch (Exception e)
            {
                MessageService.Show($"❌ Export failed: {e.Message}", Severity.Error);
                this.ExportIsInProgress = false;
            }
        }

        private static string WithFilter(string url, string filter)
        {
            url = ExportUrlFilterRegex().Replace(url, "").TrimEnd('&', '?');
            return $"{url}{(url.Contains('?') ? '&' : '?')}$filter={Uri.EscapeDataString(filter)}";
        }

        // Removes only what a file name cannot hold, so a title in any language stays readable.
        private static string CleanFileName(string? name)
        {
            return SpacesRegex().Replace(InvalidFileNameRegex().Replace(name ?? "", " "), " ").Trim(' ', '.');
        }

        /// <summary>
        /// The rows to export: the selected rows, or else the rows that the find box shows, or else the whole list.
        /// Rows that this browser does not hold are described by a URL instead.
        /// </summary>
        private (IReadOnlyList<T> Rows, string Url, string? Description) GetExportRows()
        {
            var url = Values == null && CurrentUri != null
                ? CleanExportUrlRegex().Replace(CurrentUri.AbsoluteUri, "")
                : string.Empty;

            if (EnableSelection && SelectState.Count > 0)
            {
                var description = Loc["ExportSelectedRows", SelectState.Count];

                if (!SelectState.All)
                    return (SelectState.Items, string.Empty, description);

                if (Values != null)
                    return (Values.Where(SelectState.IsSelected).ToList(), string.Empty, description);

                if (SelectState.ExcludedIds.Count > 0)
                    url = WithFilter(url, SelectState.Filter!);

                return ([], url, description);
            }

            if (IsFindActive)
            {
                // The find box only searches the rows of this page, and so does this export.
                var found = EffectiveValues ?? ApplyFind(PageItems);
                return (found, string.Empty, Loc["ExportFoundRows", found.Count]);
            }

            return (Values ?? [], url, null);
        }

        internal ExportPayload BuildExportPayload()
        {
            var name = CleanFileName(Title);

            if (name.Length == 0)
                name = CleanFileName(EntitySet ?? typeof(T).Name);

            var date = DateTime.Now.ToString("yyyy-MM-dd");
            var fileName = name.Length == 0 ? $"file_{date}.csv" : $"{name}.csv";

            var (values, urlValue, description) = GetExportRows();

            var foreignColumns = DataGrid!
                    .RenderedColumns
                    .Where(x => x is IForeignColumn)
                    .Select(x =>
                    {
                        var foreignColumn = x as IForeignColumn;

                        var fullName = foreignColumn!.GetType().GetGenericArguments().Last().FullName;

                        var parts = fullName!.Split('.');
                        var tableName = parts.Length >= 2 ? parts[^2] : fullName;

                        foreignColumn.ForeignEntityField = tableName;

                        return foreignColumn;
                    });

            var columns = DataGrid!
                .RenderedColumns
                .Where(x => x.GetType().GetProperty(nameof(PropertyColumn<object, object>.Property)) != null)
                .Select(x =>
                {
                    var key = x.PropertyName;
                    if (x.GetType().GetProperty(nameof(PropertyColumn<object, object>.Property))?.GetValue(x) is LambdaExpression propertyExpression)
                    {
                        key = Misc.GetPropertyPath(propertyExpression).Split(".").First();
                    }

                    var property = typeof(T).GetProperty(key) ?? null;
                    var propType = property != null
                        ? Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType
                        : null;

                    var attr = property?.GetCustomAttribute<ExportOptionsAttribute>();
                    string? format = null;
                    ExportCustomColumn? customColumn = null;

                    if (attr?.Format != null && attr?.Args?.Count() > 0)
                    {
                        var argValueMembers = attr.Args.Distinct()
                            .Select(arg => (arg, member: GetExportValueMember(typeof(T).GetProperty(arg)?.PropertyType)))
                            .Where(x => x.member != null)
                            .ToDictionary(x => x.arg, x => x.member!);

                        customColumn = new ExportCustomColumn(attr.Format, attr.Args, argValueMembers.Count > 0 ? argValueMembers : null);
                    }
                    else if (attr?.Format != null)
                    {
                        format = attr?.Format;
                    }

                    var enumValues = propType != null && propType.IsEnum
                        ? GetEnumMap(propType)
                        : null;

                    // don't export column if the column is hidden or is readonly with no CustomColumnExport attr
                    var isHidden = IsHidden(x) || attr?.Hidden == true || (property?.CanWrite == false && customColumn == null);

                    if (
                        x.GetType().GetProperty(nameof(PropertyColumnExtended<T, object>.ForceExportIfHidden)) is PropertyInfo propertyInfo &&
                        propertyInfo.GetValue(x) is bool forceExport &&
                        forceExport
                    )
                    {
                        isHidden = false;
                    }

                    var type = propType?.Name;
                    
                    if (property?.GetCustomAttribute<JsonConverterAttribute>()?.ConverterType == typeof(LocalizedTextJsonConverter))
                        type = "LocalizedText";

                    return new ExportColumn(
                        key,
                        type,
                        format,
                        enumValues,
                        customColumn,
                        x.Title,
                        isHidden,
                        GetExportValueMember(propType)
                    );
                })
                .ToList();

            var lang = SettingManager.GetCulture().TwoLetterISOLanguageName;

            return new(
                name,
                urlValue,
                values,
                columns,
                foreignColumns,
                fileName,
                lang,
                description
            );
        }

        public sealed record ExportPayload(string Name, string UrlValue, [property: JsonIgnore] IReadOnlyList<T>? Values, IEnumerable<ExportColumn> Columns, IEnumerable<IForeignColumn> ForeignColumns, string FileName, string Language, string? Description = null)
        {
            // Blazor gives JavaScript camelCase names ("name"), but the export script looks for the
            // names that the server uses ("Name"). With the wrong names every cell would be empty.
            [JsonPropertyName("values")]
            public JsonElement Rows => JsonSerializer.SerializeToElement(Values, ExportRowOptions);

            private static readonly JsonSerializerOptions ExportRowOptions = new();
        }
        public sealed record ExportColumn(string Key, string? type, string? Format, IReadOnlyDictionary<string, string>? EnumValues, ExportCustomColumn? CustomColumn, string Title, bool Hidden, string? ValueMember = null);
        public sealed record ExportCustomColumn(string Format, string[] Args, IReadOnlyDictionary<string, string>? ArgValueMembers = null);

        /// <summary>
        /// The member a column of this type exports, declared once on the type with
        /// <see cref="ExportValueMemberAttribute"/> (or on the element type of a collection).
        /// </summary>
        internal static string? GetExportValueMember(Type? type)
        {
            if (type == null)
                return null;

            type = Nullable.GetUnderlyingType(type) ?? type;

            if (type != typeof(string) && !type.IsDefined(typeof(ExportValueMemberAttribute), true))
            {
                var element = type.IsArray
                    ? type.GetElementType()
                    : type.GetInterfaces().Append(type)
                        .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                        ?.GetGenericArguments()[0];

                if (element != null)
                    type = element;
            }

            return type.GetCustomAttribute<ExportValueMemberAttribute>(true)?.MemberName;
        }

        [JSInvokable]
        public void OnExportProcessing(string name)
        {
            Snackbar.RemoveByKey($"export_table_{name}");
            MessageService.Show($"'{name}' export is still processing... This might take a while.", severity: Severity.Warning, modalColor: Color.Warning, icon: Icons.Material.Filled.MoreTime, key: $"export_table_{name}");
        }

        [JSInvokable]
        public void OnExportProcessed(bool isSuccess, string message, string name, string? alertTitle = null)
        {
            this.ExportIsInProgress = false;

            Snackbar.RemoveByKey($"export_table_{name}");

            if (isSuccess)
                MessageService.Show($"'{name}' export completed successfully! {ExportDescription}".TrimEnd(), severity: Severity.Success, modalColor: Color.Success, icon: Icons.Material.TwoTone.CheckCircle, key: $"export_table_{name}");
            else
                MessageService.Show(alertTitle ?? Loc["Export failed"], alertTitle ?? Loc["Export failed"], message, severity: Severity.Error, buttonText: Loc["DropdownViewButtonText"], modalColor: Color.Error, key: $"export_table_{name}");
            
            StateHasChanged();
        }

        [GeneratedRegex("""[<>:"/\\|?*\p{Cc}]""")]
        private static partial Regex InvalidFileNameRegex();
        [GeneratedRegex("\\s+")]
        private static partial Regex SpacesRegex();
        [GeneratedRegex("\\$filter=[^&]*&?")]
        private static partial Regex ExportUrlFilterRegex();
        [GeneratedRegex("\\$skip=[0-9]+&?|\\$top=[0-9]+&?")]
        private static partial Regex CleanExportUrlRegex();

    #endregion

    private void ShowErrorDetail() =>
        MessageService.ShowDialog(ErrorMessage!, ErrorDetail ?? ErrorMessage!, Color.Error, Icons.Material.Filled.Error);

    private bool _selectionClearedByFilter;

    internal async Task SelectRow(T item)
    {
        if (!SelectState.All)
        {
            SelectState.Toggle(item);
        }
        else if (ServerData == null)
        {
            // Every row is in the browser, so the other rows can simply be listed.
            SelectState.SelectItems((Values ?? []).Where(x => x.ID != item.ID));
        }
        else
        {
            SelectState.ToggleExcluded(item);
        }

        await OnSelectStateChanged.InvokeAsync(SelectState);
    }

    // A selected row that is no longer in the list cannot be seen or unticked, so it leaves the selection.
    private void UpdateSelectionOfValues()
    {
        if (Values == null)
            return;

        SelectState.SetListTotal(Values.Count);

        var selected = SelectState.Count;
        if (selected == 0)
            return;

        SelectState.SelectItems(Values.Where(SelectState.IsSelected).ToList());

        if (SelectState.Count != selected)
            _ = RaiseAfterLoad(() => OnSelectStateChanged.InvokeAsync(SelectState));
    }

    /// <summary>The header checkbox: true for every row, null for some rows, false for none.</summary>
    private bool? SelectAllValue
    {
        get
        {
            if (SelectState.Count == 0)
                return false;

            return SelectState.IsEverythingSelected || (!SelectState.All && RowsToSelect is { Count: > 0 } rows && rows.All(SelectState.IsSelected))
                ? true
                : null;
        }
    }

    // The rows that the header checkbox stands for, or null for "everything the server has". While the
    // find box hides rows, only the rows on the screen count. A local list has no query on the server,
    // so "all" would reach the whole table there. Its rows are always listed one by one.
    private List<T>? RowsToSelect => EffectiveValues ?? (IsFindActive ? ApplyFind(PageItems) : null);

    internal async Task SelectAll(bool selectAll)
    {
        var rows = selectAll ? RowsToSelect : [];

        SelectState.SelectItems(rows ?? []);
        SelectState.All = rows == null;
        await OnSelectStateChanged.InvokeAsync(SelectState);
    }

    private async Task ClearSelection()
    {
        SelectState.Clear();
        await OnSelectStateChanged.InvokeAsync(SelectState);
    }

    public void ToggleFilterPanel()
    {
        IsFilterPanelOpen = SettingManager?.SetFilterPanelState(!IsFilterPanelOpen) ?? !IsFilterPanelOpen;
    }

    /// <summary>
    /// Reloads the grid data.
    /// </summary>
    /// <remarks>
    /// The two branches both reload — they differ in how. <see cref="ReloadBlockTokenSource"/> is
    /// non-null only during the short window in <c>ServerReload</c> where the very first load is
    /// held back while filters and sorts register themselves (see <c>ActiveOperations</c>). Inside
    /// that window a load is already in flight and has not sent its request yet, so cancelling the
    /// block releases it immediately with the now-registered operations applied — reloading by
    /// unblocking rather than by queueing a second, redundant request.
    /// <para>
    /// Outside that window the field is null, so the condition is false and the else branch
    /// debounces a real reload. That is the steady-state path: after the first load has completed,
    /// this method always reloads.
    /// </para>
    /// </remarks>
    public void Reload()
    {
        if (ReloadBlockTokenSource?.IsCancellationRequested == false)
        {
            ReloadBlockTokenSource.Cancel();
        }
        else
        {
            Debouncer.Debounce(100, DataGrid!.ReloadServerData);
        }
    }

    private async Task PrintItem(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        var url = IRequestComponent.GetPath(this).AddUrlPath(EntitySet);
        if (PrintConfig == null)
        {
            await PrintService.PrintAsync(url, id);
        }
        else
        {
            await PrintService.OpenPrintFormAsync(url, id, PrintConfig);
        }
    }

    public void Dispose()
    {
        dotNetRef?.Dispose();
        ShiftBlazorEvents.OnModalClosed -= ShiftBlazorEvents_OnModalClosed;
        IShortcutComponent.Remove(Id);
        // Best-effort async unsubscribe; the hub client leaves the server group once its last
        // local subscriber is gone.
        if (_attentionSubscription is not null)
            _ = _attentionSubscription.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}

