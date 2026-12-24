using Microsoft.AspNetCore.Components.Forms;

namespace ShiftSoftware.ShiftBlazor.Components;

/// <summary>
/// Connects a component that splits a form into parts (tabs, panels, steps) with the <see cref="FormSection"/>s
/// inside it. Calls back each time the form is validated, until it is disposed.
/// </summary>
internal sealed class FormSectionListener : IDisposable
{
    private readonly IShiftForm _form;
    // The form makes a new EditContext when it gets a new value, so keep the one to leave later.
    private readonly EditContext _editContext;
    private readonly Action _validated;

    public FormSectionListener(IShiftForm form, Action validated)
    {
        _form = form;
        _editContext = form.EditContext;
        _validated = validated;
        _editContext.OnValidationRequested += Validated;
    }

    private void Validated(object? sender, ValidationRequestedEventArgs e) => _validated();

    /// <summary>
    /// Whether the sections of one part have an error, or <c>null</c> when the part has no section with fields.
    /// </summary>
    public bool? HasErrors(object? id, string? text)
    {
        var fields = _form.GetSections().Where(x => IsFor(x, id, text)).SelectMany(x => x.Fields).ToList();

        return fields.Count == 0 ? null : fields.Any(x => _editContext.GetValidationMessages(x).Any());
    }

    /// <summary>Finds the section of one part.</summary>
    public FormSection? FindSection(object? id, string? text) => _form.GetSections().FirstOrDefault(x => IsFor(x, id, text));

    // The id does not change with the language. The text still works, for the forms that use it today.
    private static bool IsFor(FormSection section, object? id, string? text) =>
        section.For != null && (section.For == id?.ToString() || section.For == text);

    public void Dispose() => _editContext.OnValidationRequested -= Validated;
}
