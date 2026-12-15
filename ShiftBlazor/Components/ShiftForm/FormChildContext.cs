using Microsoft.AspNetCore.Components;
using ShiftSoftware.ShiftBlazor.Enums;

namespace ShiftSoftware.ShiftBlazor.Components;

public class FormChildContext<T> where T : class, new() 
{
    public ShiftFormBasic<T> Self { get; }
    public FormModes Mode => Self.Mode;
    public FormTasks CurrentTask => Self.TaskInProgress;
    public bool ReadOnly => Mode < FormModes.Edit;
    public bool Disabled => CurrentTask != FormTasks.None;
    public bool Embedded => Self.Embedded;
    public T Item => Self.Value;
    public Guid Id => Self.Id;

    /// <summary>The key of the record. Null for a new record, and in a form that has no key.</summary>
    public object? Key => Self.RecordKey;

    /// <summary>True when the user changed something that is not saved yet.</summary>
    public bool IsDirty => Self.HasUnsavedChanges;

    /// <summary>
    ///     Saves the form like its own save button: it validates first, and it does nothing while the user only reads
    ///     the record or may not write it. It also works with <c>HideSubmit</c>, for an app that has its own button.
    /// </summary>
    public Func<Task> Submit;

    public Func<Task> CloseModal;
    public Func<FormModes, Task> SetMode;
    public Action<string, MudBlazor.Severity, int?> ShowAlert;
    public Func<bool> Validate;

    public FormChildContext(ShiftFormBasic<T> self)
    {
        Self = self;
        Submit = self.Submit;
        CloseModal = self.Cancel;
        SetMode = self.SetMode;
        ShowAlert = self.ShowAlert;
        Validate = self.Validate;
    }
}