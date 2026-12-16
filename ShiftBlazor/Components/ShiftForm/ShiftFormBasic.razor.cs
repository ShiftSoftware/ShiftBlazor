using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor;
using MudBlazor.Utilities;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Extensions;
using ShiftSoftware.ShiftBlazor.Interfaces;
using ShiftSoftware.ShiftBlazor.Localization;
using ShiftSoftware.ShiftBlazor.Services;
using ShiftSoftware.ShiftBlazor.Utils;
using ShiftSoftware.ShiftEntity.Model;
using ShiftSoftware.TypeAuth.Core;
using ShiftSoftware.TypeAuth.Core.Actions;
using System.Text.Json;

namespace ShiftSoftware.ShiftBlazor.Components;

[CascadingTypeParameter(nameof(T))]
public partial class ShiftFormBasic<T> : IShortcutComponent, IShiftForm where T : class, new()
{
    [Inject] MessageService MsgService { get; set; } = default!;
    [Inject] ShiftModal ShiftModal { get; set; } = default!;
    [Inject] IDialogService DialogService { get; set; } = default!;
    [Inject] SettingManager SettingManager { get; set; } = default!;
    [Inject] NavigationManager NavManager { get; set; } = default!;
    [Inject] IJSRuntime JsRuntime { get; set; } = default!;
    [Inject] ShiftBlazorLocalizer Loc { get; set; } = default!;
    [Inject] IServiceProvider ServiceProvider { get; set; } = default!;

    [CascadingParameter]
    public IMudDialogInstance? MudDialog { get; set; }

    /// <summary>
    ///     The current Mode of the form.
    /// </summary>
    [Parameter]
    public FormModes Mode { get; set; }

    /// <summary>
    ///     An event triggered when the state of the Mode paramater has changed.
    /// </summary>
    [Parameter]
    public EventCallback<FormModes> ModeChanged { get; set; }

    /// <summary>
    ///     The current item being view/edited, this will be fetched from the API endpoint that is provided in the Action
    ///     paramater.
    /// </summary>
    [Parameter]
    public T Value { get; set; } = new();

    /// <summary>
    ///     An event triggered when the state of Value has changed.
    /// </summary>
    [Parameter]
    public EventCallback<T> ValueChanged { get; set; }

    /// <summary>
    ///     The title to render on the form header.
    /// </summary>
    [Parameter]
    public string? Title { get; set; } = string.Empty;

    [Parameter]
    public RenderFragment<FormChildContext<T>>? ChildContent { get; set; }

    /// <summary>
    ///     The icon displayed before the Form Title, in a string in SVG format.
    /// </summary>
    [Parameter]
    public string IconSvg { get; set; } = Icons.Material.Filled.ListAlt;

    /// <summary>
    ///     Model Validator object.
    ///     If Validator is not set, reflection will be used to find the model validator.
    ///     Otherwise if it is set, reflection will be disabled and DataAnnotationsValidator will also be disabled.
    /// </summary>
    [Parameter]
    public IValidator? Validator { get; set; }

    /// <summary>
    ///     Used to add custom elements to the header.
    /// </summary>
    [Parameter]
    public RenderFragment? HeaderTemplate { get; set; }

    /// <summary>
    ///     Used to add custom elements to the footer.
    /// </summary>
    [Parameter]
    public RenderFragment? FooterTemplate { get; set; }

    /// <summary>
    ///     Used to add custom elements to the start of the header toolbar.
    /// </summary>
    [Parameter]
    public RenderFragment? ToolbarStartTemplate { get; set; }

    /// <summary>
    ///     Used to add custom elements to the end of the header toolbar.
    /// </summary>
    [Parameter]
    public RenderFragment? ToolbarEndTemplate { get; set; }

    /// <summary>
    ///     Used to add custom elements to the center of the header toolbar.
    /// </summary>
    [Parameter]
    public RenderFragment? ToolbarCenterTemplate { get; set; }

    /// <summary>
    ///     Used to add custom elements to the controls section of the header toolbar.
    ///     This section is only visible when the form is opened in a dialog.
    /// </summary>
    [Parameter]
    public RenderFragment? ToolbarControlsTemplate { get; set; }

    /// <summary>
    ///     Used to add custom elements to the start of the header toolbar.
    /// </summary>
    [Parameter]
    public RenderFragment? FooterToolbarStartTemplate { get; set; }

    /// <summary>
    ///     Used to add custom elements to the end of the header toolbar.
    /// </summary>
    [Parameter]
    public RenderFragment? FooterToolbarEndTemplate { get; set; }

    /// <summary>
    ///     Used to add custom elements to the center of the header toolbar.
    /// </summary>
    [Parameter]
    public RenderFragment? FooterToolbarCenterTemplate { get; set; }

    /// <summary>
    ///     If true, the toolbar in the header will not be rendered
    /// </summary>
    [Parameter]
    public bool DisableHeaderToolbar { get; set; }

    /// <summary>
    ///     If true, the toolbar in the footer will not be rendered
    /// </summary>
    [Parameter]
    public bool DisableFooterToolbar { get; set; }

    [Parameter]
    public EventCallback<ShiftEvent<EditContext>> OnInvalidSubmit { get; set; }

    /// <summary>
    ///     Runs when the user saves and the values are valid. In a <see cref="ShiftFormBasic{T}"/> the app saves here,
    ///     so the form cannot know whether the save worked. When it did not, set
    ///     <see cref="ShiftEvent{T}.ShouldPreventDefault"/>. The form then still warns about unsaved changes.
    /// </summary>
    [Parameter]
    public EventCallback<ShiftEvent<EditContext>> OnValidSubmit { get; set; }

    [Parameter]
    public EventCallback<ShiftEvent<EditContext>> OnSubmit { get; set; }
    [Parameter]
    public EventCallback<ShiftEvent<FormTasks>> OnTaskStart { get; set; }
    [Parameter]
    public EventCallback<FormTasks> OnTaskFinished { get; set; }

    [Parameter]
    public EventCallback OnReady { get; set; }

    public EventCallback<FormTasks> _OnTaskStart { get; set; }
    public EventCallback<FormTasks> _OnTaskFinished { get; set; }

    [Parameter]
    public string? DocumentTitle { get; set; }

    [Parameter]
    public FormOnSaveAction? OnSaveAction { get; set; }

    [Parameter]
    public string? SubmitText { get; set; }

    [Parameter]
    public TypeAuth.Core.Actions.Action? TypeAuthAction { get; set; }

    [Parameter]
    public string? NavColor { get; set; }

    [Parameter]
    public bool NavIconFlatColor { get; set; }

    [Parameter]
    public bool HideSubmit { get; set; }

    [Parameter]
    public bool AutoFocus { get; set; } = true;

    [Parameter]
    public bool OnlyValidateOnSubmit { get; set;  }

    /// <summary>
    ///     By default, the form shows a mark next to its title while it has unsaved changes, and asks the
    ///     user before a link, the Back button or closing the tab throws them away. Set this to <c>true</c>
    ///     for a form that has nothing to lose, for example a sign-in form or a search form.
    /// </summary>
    [Parameter]
    public bool DisableUnsavedChangesWarning { get; set; }

    /// <summary>
    /// When true, renders ChildContent read-only for a supplied Value without taking over the
    /// page: no forced Create mode, no shortcut registration, no autofocus. Used by the compare view.
    /// </summary>
    [Parameter]
    public bool Embedded { get; set; }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public FormTasks TaskInProgress { get; set; }
    public Dictionary<KeyboardKeys, object> Shortcuts { get; set; } = new();
    public EditForm? Form { get; set; }
    public EditContext EditContext
    {
        get => _editContext;
        set
        {
            if (_editContext != null)
                _editContext.OnFieldChanged -= FieldChangedHandler;

            _editContext = value;
            ForgetUntrackedChanges();

            if (_editContext != null)
                _editContext.OnFieldChanged += FieldChangedHandler;
        }
    }
    private EditContext _editContext = default!;

    // The changes are not lost any more: the app took them in OnValidSubmit, or the user agreed to lose them.
    // The next change turns the warning on again.
    private bool _changesAreHandled;
    private bool _unsavedMarkOnScreen;
    private Task<bool>? _leaveQuestion;

    /// <summary>Whether the form warns that leaving it now loses what the user typed.</summary>
    internal bool WarnsAboutUnsavedChanges => !DisableUnsavedChangesWarning
                                              && !Embedded
                                              && Mode >= FormModes.Edit
                                              && HasUnsavedChanges;

    /// <summary>Whether the user changed something since the form got its value.</summary>
    internal bool HasChanges => EditContext?.IsModified() == true || _changedWithoutFor;

    /// <summary>Whether there are changes that would be lost now.</summary>
    internal bool HasUnsavedChanges => HasChanges && !_changesAreHandled;

    // The EditContext hears only about fields that have For. For the other fields the form compares its value with
    // the value from just before the user started. A field that is not part of the value, such as a search box,
    // makes no difference there.
    private string? _valueBeforeUser;
    private bool _userStarted;
    private bool _changedWithoutFor;
    private int _comparison;
    internal readonly QuietHandler _userStarts;
    internal readonly QuietHandler _userChanges;

    public ShiftFormBasic()
    {
        _userStarts = new(UserStarts);
        _userChanges = new(CompareSoon);
    }

    /// <summary>Handles an event of the page without drawing the form again, which an event handler does by itself.</summary>
    internal sealed class QuietHandler(System.Action action) : IHandleEvent
    {
        public void Run() => action();

        Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem item, object? arg) => item.InvokeAsync(arg);
    }

    private void UserStarts()
    {
        if (_userStarted || HasUnsavedChanges || Mode < FormModes.Edit || Embedded || DisableUnsavedChangesWarning)
            return;

        _userStarted = true;
        _valueBeforeUser = ValueAsText();
    }

    private void CompareSoon()
    {
        if (!_userStarted || HasUnsavedChanges)
            return;

        var comparison = ++_comparison;

        _ = InvokeAsync(async () =>
        {
            // The input hands over its value first, and several events of one change need only one comparison.
            // During a task the form itself changes the value, for example the ID of a copy.
            do await Task.Delay(100);
            while (comparison == _comparison && TaskInProgress != FormTasks.None);

            if (comparison == _comparison && CompareWithValueBeforeUser())
                StateHasChanged();
        });
    }

    /// <summary>Returns <c>true</c> when this comparison is the first one that finds a change.</summary>
    private bool CompareWithValueBeforeUser()
    {
        if (_valueBeforeUser == null || HasUnsavedChanges || TaskInProgress != FormTasks.None || ValueAsText() is not { } now || now == _valueBeforeUser)
            return false;

        _changedWithoutFor = true;
        _changesAreHandled = false;
        return true;
    }

    private string? ValueAsText()
    {
        try
        {
            return JsonSerializer.Serialize(Value);
        }
        catch (Exception)
        {
            // Not every value can be written as JSON. Such a form still sees the changes of fields that have For.
            return null;
        }
    }

    private protected void ForgetUntrackedChanges()
    {
        _userStarted = false;
        _valueBeforeUser = null;
        _changedWithoutFor = false;
        _comparison++;
    }

    internal virtual string _SubmitText { get; set; } = "Submit";
    internal bool AlertEnabled { get; set; } = false;
    internal MudBlazor.Severity AlertSeverity { get; set; }
    internal string AlertMessage { get; set; } = default!;
    // True for an alert without a duration: it stays until the user closes it, so it needs a close button.
    internal bool AlertClosable { get; set; }
    // The timer of the alert on screen. There is only one, so an old alert can never hide a newer one.
    private CancellationTokenSource? _alertTimer;

    /// <summary>
    ///     Whether anything about this form's record changed while it was open. Decides what the
    ///     form hands back when it closes: the <see cref="Value"/> when set, <c>null</c> otherwise
    ///     — and <c>null</c> makes <see cref="Services.ShiftModal.Close"/> cancel the dialog, which
    ///     is what tells <see cref="ShiftList{T}.OpenDialog"/> not to reload the grid.
    ///     <para>
    ///     Set internally by the paths that change the record (save, delete, clear attention) and
    ///     publicly by <see cref="MarkAsChanged"/>. Only ever set to <c>true</c> — see that method
    ///     for why it is a one-way latch.
    ///     </para>
    /// </summary>
    internal bool MadeChanges = false;

    protected ITypeAuthService? TypeAuthService;
    internal bool HasWriteAccess = true;
    internal bool HasDeleteAccess = true;
    internal bool HasReadAccess = true;
    internal ShiftValidator? shiftValidator;
    internal virtual bool IsFooterToolbarEmpty => FooterToolbarStartTemplate == null
                                                  && FooterToolbarCenterTemplate == null
                                                  && FooterToolbarEndTemplate == null
                                                  && (HideSubmit || !HasWriteAccess);
    internal bool _RenderSubmitButton => Mode >= FormModes.Edit && !HideSubmit && HasWriteAccess;

    /// <summary>The buttons that the form itself puts in the footer.</summary>
    internal record FooterButtonSet(bool Submit, string SubmitText, bool CancelChanges = false, bool CloseRevision = false, bool SaveAsNew = false);

    /// <summary>The footer buttons that the form needs now, or <c>null</c> when it needs none.</summary>
    internal virtual FooterButtonSet? NeededFooterButtons => _RenderSubmitButton ? new(true, _SubmitText) : null;

    // The buttons stay on screen until they have slid away. The form keeps them, and not the footer, because
    // everything inside the EditForm is built again when a save or a cancel puts a new value in the form.
    private FooterButtonSet? _lastFooterButtons;
    private bool _footerButtonsHeld;
    private int _footerVersion;

    /// <summary>The form is on its way back to View mode, and its value is not restored yet.</summary>
    internal bool ReturningToView { get; set; }

    internal FooterButtonSet? FooterButtons => NeededFooterButtons ?? _lastFooterButtons;
    internal bool FooterButtonsOpen => NeededFooterButtons != null || _footerButtonsHeld;
    internal bool FooterToolbarOpen => !DisableFooterToolbar && (!IsFooterToolbarEmpty || _footerButtonsHeld);
    internal bool FooterHasTemplates => FooterToolbarStartTemplate != null || FooterToolbarCenterTemplate != null || FooterToolbarEndTemplate != null;

    // A cancel builds the footer again and shuts it at once. The class tells the browser that it was open before.
    internal string? FooterLeavingClass => _lastFooterButtons != null && !FooterButtonsOpen ? "leaving" : null;

    private void UpdateFooterButtons()
    {
        if (NeededFooterButtons is { } needed)
        {
            _lastFooterButtons = needed;
            _footerButtonsHeld = true;
            _footerVersion++;
            return;
        }

        // Wait for the new value. The footer that is built again with it would otherwise start out shut.
        if (!_footerButtonsHeld || TaskInProgress != FormTasks.None || ReturningToView)
            return;

        _footerButtonsHeld = false;
        _ = InvokeAsync(SlideFooterButtonsAway);
    }

    private async Task SlideFooterButtonsAway()
    {
        var version = ++_footerVersion;
        StateHasChanged();

        if (AutoFocus && !Embedded && Mode == FormModes.View)
            await JsRuntime.InvokeVoidAsync("focusFormHeader", $"Form-{Id}");

        await Task.Delay(ShiftFormMotion.SettleMilliseconds);

        if (version != _footerVersion)
            return;

        _lastFooterButtons = null;
        StateHasChanged();
    }

    internal string UnsavedMarkText => Text("UnsavedChanges", "Unsaved changes");

    internal ElementReference ContentContainerRef = default!;
    internal string ContentCssClass =>
        new CssBuilder("form-body")
            .AddClass("shift-scrollable-content-wrapper", MudDialog != null)
            .Build();

    internal bool DisableSubmit => TaskInProgress != FormTasks.None;

    protected override void OnInitialized()
    {
        // Embedded hosts must not grab the global shortcut handler.
        if (!Embedded)
            IShortcutComponent.Register(this);

        TypeAuthService = ServiceProvider.GetService<ITypeAuthService>();

        if (TypeAuthAction is ReadWriteDeleteAction action)
        {
            HasReadAccess = TypeAuthService?.CanRead(action) == true;
            HasWriteAccess = TypeAuthService?.CanWrite(action) == true;
            HasDeleteAccess = TypeAuthService?.CanDelete(action) == true;
        }

        OnSaveAction = SettingManager.Settings.FormOnSaveAction ?? OnSaveAction ?? DefaultAppSetting.FormOnSaveAction;

        EditContext = new EditContext(Value);

        _SubmitText = string.IsNullOrWhiteSpace(SubmitText)
            ? Loc["SubmitTextDefault"]
            : SubmitText;
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        // A parent that re-renders with a different Value object used to get a fresh context from
        // EditForm's Model= binding. Now that EditForm is bound to this EditContext, keep it
        // pointing at the current Value ourselves. SetValue already replaces the context together
        // with Value, so this only fires for a parameter-driven swap.
        if (EditContext != null && !ReferenceEquals(EditContext.Model, Value))
        {
            EditContext.OnFieldChanged -= SuppressDirtyOnLoadHandler;
            EditContext = new EditContext(Value);
        }

        // A bound field draws the page again, and the page draws the form again.
        CompareSoon();
    }

    protected override async Task OnInitializedAsync()
    {
        // Embedded hosts keep the passed Mode (read-only); forcing Create would make them editable.
        if (!Embedded)
            await SetMode(FormModes.Create);

        DocumentTitle = Title;
    }

    protected override void OnAfterRender(bool firstRender)
    {
        _unsavedMarkOnScreen = WarnsAboutUnsavedChanges;
        UpdateFooterButtons();

        if (firstRender && AutoFocus && !Embedded)
        {
            Task.Delay(10).ContinueWith(async x =>
            {
                await ContentContainerRef.MudFocusFirstAsync();
            });
        }
        base.OnAfterRender(firstRender);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && Mode == FormModes.Create)
        {
            await OnReady.InvokeAsync();
        }
        await base.OnAfterRenderAsync(firstRender);

        if (_suppressDirtyOnLoad)
        {
            // Drain any continuations queued by the just-completed render
            // (e.g. async ValueChanged callbacks from input components hydrating
            // their initial display state) before lifting the suppression.
            await Task.Yield();

            if (EditContext != null)
            {
                EditContext.MarkAsUnmodified();
                EditContext.OnFieldChanged -= SuppressDirtyOnLoadHandler;
            }
            _suppressDirtyOnLoad = false;
        }
    }

    private void FieldChangedHandler(object? sender, FieldChangedEventArgs e)
    {
        if (_suppressDirtyOnLoad)
            return;

        _changesAreHandled = false;

        // Typing in a field does not render the form itself, so draw the mark when the first change arrives.
        if (_unsavedMarkOnScreen != WarnsAboutUnsavedChanges)
            _ = InvokeAsync(StateHasChanged);
    }

    /// <summary>
    ///     Asks the user before navigation inside the app throws unsaved changes away. The browser asks its own
    ///     question when the tab closes or loads another site.
    /// </summary>
    internal async Task ConfirmLeaving(LocationChangingContext context)
    {
        if (!WarnsAboutUnsavedChanges)
            return;

        // A new query on the same page keeps the form and its values. A dialog does not survive any navigation.
        var target = NavManager.ToAbsoluteUri(context.TargetLocation);
        if (MudDialog == null && target.AbsolutePath == new Uri(NavManager.Uri).AbsolutePath)
            return;

        // During a task it is the form or the app that moves on, for example to the address of the new record.
        // A click on a link is still the user.
        if (TaskInProgress != FormTasks.None && !context.IsNavigationIntercepted)
        {
            StopWarning();

            // Inside an event handler the form is drawn only after the first wait, and the browser must hear it first.
            await Task.Yield();
            return;
        }

        // A second click while the question is open waits for the same answer.
        _leaveQuestion ??= ConfirmClose(Text("LeaveWarningMessage", "You have unsaved changes. Do you want to leave without saving?"));

        bool leave;

        try
        {
            leave = await _leaveQuestion;
        }
        finally
        {
            _leaveQuestion = null;
        }

        if (!leave)
        {
            context.PreventNavigation();
            return;
        }

        StopWarning();
    }

    /// <summary>Stops the warning before the page is left, so that a full page load does not make the browser ask too.</summary>
    private void StopWarning()
    {
        _changesAreHandled = true;
        ForgetUntrackedChanges();
        StateHasChanged();
    }

    internal string Text(string key, string fallback) => Loc.Text(key, fallback);

    bool IShortcutComponent.HandlesKey(KeyboardKeys key) => key is KeyboardKeys.Escape or KeyboardKeys.KeyS;

    public virtual async ValueTask HandleShortcut(KeyboardKeys key)
    {
        switch (key)
        {
            case KeyboardKeys.Escape:
                await Cancel();
                break;

            case KeyboardKeys.KeyS:
                if (Form != null && _RenderSubmitButton)
                {
                    await Form.OnSubmit.InvokeAsync(Form.EditContext);
                }
                break;
        }
    }

    /// <summary>
    ///     Marks the form as changed, so the hosting <see cref="ShiftList{T}"/> reloads when the
    ///     form closes.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///     For edits made outside the form's own save — side panels or embedded components that
    ///     PUT their own endpoints — where the form's entity itself was never submitted. Without
    ///     this, such a form closes as a cancel and the list keeps showing the stale row.
    ///     </para>
    ///     <para>
    ///     Saving, deleting and clearing attention already mark the form; calling this on top of
    ///     them is harmless. Safe to call any number of times, and at any point while the form is
    ///     open — only the state at close time matters. A form that never calls it behaves exactly
    ///     as before.
    ///     </para>
    ///     <para>
    ///     Deliberately one-way: there is no matching "unmark". Clearing the flag would silently
    ///     throw away the list refresh owed by a real save that had already set it.
    ///     </para>
    ///     <example>
    ///     <code>
    ///     // In a form deriving from ShiftForm&lt;TPage, TDTO&gt;, after a side panel completed
    ///     // a task against its own endpoint:
    ///     private void OnFollowUpTaskCompleted() => MarkAsChanged();
    ///     </code>
    ///     </example>
    /// </remarks>
    public void MarkAsChanged() => MadeChanges = true;

    internal async Task Cancel()
    {
        if (MudDialog != null && await ConfirmClose())
        {
            var val = MadeChanges ? Value : null;
            ShiftModal.Close(MudDialog, val);
            IShortcutComponent.Remove(Id);
        }
    }

    internal async Task<bool> ConfirmClose(string? messageBody = null)
    {
        CompareWithValueBeforeUser();

        if (HasChanges)
        {
            var message = new Message
            {
                Title = Loc["CancelWarningTitle"],
                Body = messageBody ?? Loc["CancelWarningMessage"],
            };

            var parameters = new DialogParameters
            {
                { "Message", message },
                { "Color", Color.Warning },
                { "ConfirmText",  Loc["CancelConfirmText"].ToString() },
                { "CancelText",  Loc["CancelDeclineText"].ToString() },
            };

            var dialogReference = await DialogService.ShowAsync<PopupMessage>("", parameters, new DialogOptions
            {
                MaxWidth = MaxWidth.ExtraSmall,
                NoHeader = true,
                CloseOnEscapeKey = false,
            });

            var result = await dialogReference.Result;

            return result?.Canceled != true;
        }

        return true;
    }

    internal virtual async Task SetMode(FormModes mode)
    {
        Mode = mode;
        await ModeChanged.InvokeAsync(Mode);
        StateHasChanged();
    }

    internal virtual async Task SetValue(T? value)
    {
        if (value != null)
        {
            Value = value;
            await ValueChanged.InvokeAsync(Value);

            if (EditContext != null)
                EditContext.OnFieldChanged -= SuppressDirtyOnLoadHandler;

            EditContext = new EditContext(Value);
            EditContext.MarkAsUnmodified();

            // Suppress spurious dirty notifications fired by input components during
            // their initial post-load render. Lifted in OnAfterRenderAsync.
            EditContext.OnFieldChanged += SuppressDirtyOnLoadHandler;
            _suppressDirtyOnLoad = true;

            StateHasChanged();
        }
    }

    private bool _suppressDirtyOnLoad;

    private void SuppressDirtyOnLoadHandler(object? sender, FieldChangedEventArgs e)
    {
        if (_suppressDirtyOnLoad && sender is EditContext ctx)
            ctx.MarkAsUnmodified();
    }

    internal virtual async Task InvalidSubmitHandler(EditContext context)
    {
        await OnInvalidSubmit.PreventableInvokeAsync(context);
    }

    internal virtual async Task ValidSubmitHandler(EditContext context)
    {
        // Here the app saves, so the form can only know that the app took the values.
        if (!await OnValidSubmit.PreventableInvokeAsync(context))
        {
            _changesAreHandled = true;
            ForgetUntrackedChanges();
        }
    }

    /// <summary>The name of the form inside a sentence, where an empty title would leave a gap.</summary>
    internal string NameInText => string.IsNullOrWhiteSpace(Title) ? Loc["FormDefaultTitle"] : Title;

    internal string GetTitle() => Title ?? Loc["FormDefaultTitle"] ?? string.Empty;

    /// <summary>The key of the record, for a form that has one.</summary>
    internal virtual object? RecordKey => null;

    /// <summary>What the save button of the form does.</summary>
    internal virtual FormTasks SaveTask => FormTasks.Save;

    internal Task Submit() => Mode >= FormModes.Edit && HasWriteAccess
        ? SubmitHandler(EditContext, SaveTask)
        : Task.CompletedTask;

    internal virtual async Task SubmitHandler(EditContext context, FormTasks formTask = FormTasks.Save)
    {
        await RunTask(formTask, async () =>
        {
            if (await OnSubmit.PreventableInvokeAsync(context)) return;

            if (await context.ValidateAsync())
            {
                await ValidSubmitHandler(context);
            }
            else
            {
                // await JsRuntime.InvokeVoidAsync("scrollToFirstError", $"Form-{Id}");
                await InvalidSubmitHandler(context);
            }
        });
    }

    /// <summary>
    ///     Shows an alert at the top of the form. It replaces the alert that is already there.
    /// </summary>
    /// <param name="durationInSeconds">
    ///     How long the alert stays. With <c>null</c> it stays until the user closes it.
    /// </param>
    internal void ShowAlert(string message, MudBlazor.Severity severity = MudBlazor.Severity.Warning, int? durationInSeconds = null)
    {
        _ = InvokeAsync(async () =>
        {
            StopAlertTimer();

            AlertSeverity = severity;
            AlertMessage = message;
            AlertClosable = durationInSeconds == null;
            AlertEnabled = true;
            StateHasChanged();

            if (durationInSeconds is not { } seconds)
                return;

            var timer = _alertTimer = new CancellationTokenSource();

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), timer.Token);
            }
            catch (OperationCanceledException)
            {
                // A newer alert took over, the user closed this one, or the form is gone.
                return;
            }

            HideAlert();
        });
    }

    internal void HideAlert()
    {
        StopAlertTimer();
        AlertEnabled = false;
        StateHasChanged();
    }

    private void StopAlertTimer()
    {
        _alertTimer?.Cancel();
        _alertTimer = null;
    }

    internal async Task RunTask(FormTasks Task, Func<ValueTask> action)
    {
        if (TaskInProgress != FormTasks.None)
        {
            return;
        }

        // Busy before the first await. Set after it, a second click during OnTaskStart would start the task again.
        TaskInProgress = Task;

        var started = false;

        try
        {
            await _OnTaskStart.InvokeAsync(Task);
            started = !await OnTaskStart.PreventableInvokeAsync(Task);
        }
        finally
        {
            if (!started)
            {
                // The task was cancelled or OnTaskStart threw. The form may be on screen as busy, so draw it again.
                TaskInProgress = FormTasks.None;
                await InvokeAsync(StateHasChanged);
            }
        }

        if (!started) return;

        try
        {
            await action.Invoke();
        }
        catch (Exception e)
        {
            #if DEBUG
                MsgService.Error(Loc["FormTaskError", Text($"FormTask{Task}", Task.ToString())], e.Message, e.ToString(), buttonText: Loc["DropdownViewButtonText"]);
            #else
                MsgService.Error(Loc["FormTaskError", Text($"FormTask{Task}", Task.ToString())], buttonText: Loc["DropdownViewButtonText"]);
            #endif
        }

        TaskInProgress = FormTasks.None;
        // A shortcut or code in the app can start a task too, and then nobody else draws the form again.
        await InvokeAsync(StateHasChanged);
        await _OnTaskFinished.InvokeAsync(Task);
        await OnTaskFinished.InvokeAsync(Task);
    }

    public bool Validate()
    {
        return EditContext.Validate();
    }

    public bool Validate(List<FieldIdentifier> fields)
    {
        var messageStore = shiftValidator?.MessageStore ?? new ValidationMessageStore(EditContext!);
        return EditContext?.Validate(fields, ServiceProvider, Validator, messageStore) ?? true;
    }

    public void DisplayError(string field, string message)
    {
        var fieldId = EditContext?.ToFieldIdentifier(field);
        if (fieldId != null)
        {
            DisplayError(fieldId.Value, message);
        }
    }

    public void DisplayError(FieldIdentifier field, string message)
    {
        var messageStore = shiftValidator?.MessageStore ?? new ValidationMessageStore(EditContext!);
        messageStore?.Add(field, message);
    }

    private HashSet<FormSection> Sections { get; set; } = new HashSet<FormSection>();

    public bool AddSection(FormSection section)
    {
        return Sections.Add(section);
    }

    public List<FormSection> GetSections()
    {
        return Sections.ToList();
    }

    public bool RemoveSection(FormSection section)
    {
        return Sections.Remove(section);
    }

    public virtual void Dispose()
    {
        StopAlertTimer();
        IShortcutComponent.Remove(Id);
    }
}
