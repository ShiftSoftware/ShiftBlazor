using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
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
using ShiftSoftware.ShiftIdentity.Blazor;
using ShiftSoftware.TypeAuth.Core;
using ShiftSoftware.TypeAuth.Core.Actions;

namespace ShiftSoftware.ShiftBlazor.Components;

[CascadingTypeParameter(nameof(T))]
public partial class ShiftFormBasic<T> : IShortcutComponent, IShiftForm where T : class, new()
{
    [Inject] MessageService MsgService { get; set; } = default!;
    [Inject] ShiftModal ShiftModal { get; set; } = default!;
    [Inject] IDialogService DialogService { get; set; } = default!;
    [Inject] SettingManager SettingManager { get; set; } = default!;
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
    /// When true, renders ChildContent read-only for a supplied Value without taking over the
    /// page: no forced Create mode, no shortcut registration, no autofocus. Used by the compare view.
    /// </summary>
    [Parameter]
    public bool Embedded { get; set; }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public FormTasks TaskInProgress { get; set; }
    public Dictionary<KeyboardKeys, object> Shortcuts { get; set; } = new();
    public EditForm? Form { get; set; }
    public EditContext EditContext { get; set; } = default!;
    internal virtual string _SubmitText { get; set; } = "Submit";
    internal bool AlertEnabled { get; set; } = false;
    internal MudBlazor.Severity AlertSeverity { get; set; }
    internal string AlertMessage { get; set; } = default!;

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

        //NavManager.RegisterLocationChangingHandler(LocationChangingHandler);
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

    //internal ValueTask LocationChangingHandler(LocationChangingContext ctx)
    //{
    //    if (editContext.IsModified())
    //    {
    //        ctx.PreventNavigation();
    //    }
    //    return new ValueTask();
    //}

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
        if (EditContext?.IsModified() == true)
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
        if (mode < FormModes.Edit) ForgetUnsentSave();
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
        await OnValidSubmit.PreventableInvokeAsync(context);
    }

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

    internal void ShowAlert(string message, MudBlazor.Severity severity = MudBlazor.Severity.Warning, int? durationInSeconds = null)
    {
        AlertSeverity = severity;
        AlertMessage = message;
        AlertEnabled = true;
        InvokeAsync(StateHasChanged);
        Task.Run(async () =>
        {
            if (durationInSeconds.HasValue)
            {
                await Task.Delay(durationInSeconds.Value * 1000);
                AlertEnabled = false;
                await InvokeAsync(StateHasChanged);
            }
            else
            {
                AlertEnabled = false;
            }
        });
    }

    internal async Task RunTask(FormTasks Task, Func<ValueTask> action)
    {
        if (TaskInProgress != FormTasks.None)
        {
            return;
        }

        await _OnTaskStart.InvokeAsync(Task);
        if (await OnTaskStart.PreventableInvokeAsync(Task)) return;

        TaskInProgress = Task;
        // A save from the keyboard does not draw the form again by itself.
        var bannerRemoved = ForgetUnsentSave();
        if (bannerRemoved) StateHasChanged();
        var session = ServiceProvider.GetService<IdentitySession>();
        var requestsBefore = session?.RequestsAllowed;

        try
        {
            await action.Invoke();
        }
        // No error here: the message over the page already asks the user to sign in, and the form says the rest after that. But
        // if a part of the save did go out, or the form is gone and cannot say it, the error below is the only one that is true.
        catch (SessionEndedException) when (Task is FormTasks.Save or FormTasks.SaveAsNew && !disposed && session?.RequestsAllowed == requestsBefore)
        {
            ForgetUnsentSave(); // Two saves can run at once.
            unsentSave = (session!, Task);
            session!.EndedChanged += RefreshSaveAgain;
        }
        catch (Exception e)
        {
            #if DEBUG
                MsgService.Error(Loc["FormTaskError", Loc[$"FormTask{Task.ToString()}"]], e.Message, e.ToString(), buttonText: Loc["DropdownViewButtonText"]);
            #else
                MsgService.Error(Loc["FormTaskError", Loc[$"FormTask{Task.ToString()}"]], buttonText: Loc["DropdownViewButtonText"]);
            #endif
        }

        TaskInProgress = FormTasks.None;
        if (bannerRemoved) StateHasChanged(); // It was drawn above as busy, and a save that failed must leave it usable.
        await _OnTaskFinished.InvokeAsync(Task);
        await OnTaskFinished.InvokeAsync(Task);
    }

    private (IdentitySession Session, FormTasks Task)? unsentSave;
    private bool disposed;

    /// <summary>What to do when the last save was not sent because the session had ended, and the user has signed in since.</summary>
    internal string? SaveAgainText
    {
        get
        {
            // The session is also no longer "ended" after a sign-out. A page can set the mode by itself, without SetMode.
            if (Mode < FormModes.Edit || unsentSave is not { } save || save.Session.Ended || save.Session.GetToken() is null) return null;
            // The save button would change the record that the user wanted to copy, so this names the other button.
            return save.Task == FormTasks.SaveAsNew ? Loc["SignedInPressAgain", Loc["Save as New"]] : Loc["SignedInSaveAgain"];
        }
    }

    private void RefreshSaveAgain() => _ = InvokeAsync(StateHasChanged);

    private bool ForgetUnsentSave()
    {
        if (unsentSave is not { } save) return false;
        save.Session.EndedChanged -= RefreshSaveAgain;
        unsentSave = null;
        return true;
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
        disposed = true;
        ForgetUnsentSave();
        IShortcutComponent.Remove(Id);
    }
}
