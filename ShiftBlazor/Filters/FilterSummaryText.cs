using MudBlazor;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Utils;
using System.Collections;
using System.Globalization;

namespace ShiftSoftware.ShiftBlazor.Filters;

/// <summary>
/// The names behind a lookup filter's picked IDs (Company, Branch...), as its box shows them once they have loaded.
/// Shared by a filter and the copies made of it, so the row shown while the panel is hidden can name the picks too.
/// </summary>
internal sealed class ValueTextBook
{
    private readonly Dictionary<string, string> texts = [];

    /// <summary>Raised when a name arrives or changes.</summary>
    public event Action? Changed;

    public string? Get(string value) => texts.GetValueOrDefault(value);

    public void Learn(IEnumerable<(string Value, string Text)> pairs)
    {
        var changed = false;
        foreach (var (value, text) in pairs)
        {
            if (string.IsNullOrEmpty(value) || string.IsNullOrWhiteSpace(text) || texts.GetValueOrDefault(value) == text)
                continue;

            texts[value] = text;
            changed = true;
        }

        if (changed)
            Changed?.Invoke();
    }
}

/// <summary>
/// One filter in words, as the prototype writes it in the row shown while the panel is hidden:
/// "VIN contains JTMHV", "Spec Changed: Yes", "Company is any of Toyota Central Asia, Royal Motors".
/// </summary>
internal sealed record FilterSummaryItem(Guid Id, string Label, string Operator, string Value)
{
    public string Sentence => Operator == ":" ? $"{Label}: {Value}" : $"{Label} {Operator} {Value}".TrimEnd();

    /// <summary>
    /// Whether its × would change anything. The × gives the filter back the operator the page started it with, and no
    /// value; a filter the page starts as "is empty" (or "is not empty") is already that, so it gets no ×.
    /// </summary>
    public bool Removable { get; init; } = true;

    public static FilterSummaryItem Of(FilterModelBase filter) =>
        Describe(filter) with { Removable = filter.IsOperatorChanged || !filter.IsNoValueOperator };

    private static FilterSummaryItem Describe(FilterModelBase filter)
    {
        var label = filter.UIOptions.Label ?? filter.Field;
        var culture = CultureInfo.CurrentCulture;
        string Op() => filter.Operator.Describe().ToLower(culture);

        if (filter.IsNoValueOperator)
            return new(filter.Id, label, Op(), string.Empty);

        return filter switch
        {
            BooleanFilterModel => new(filter.Id, label, ":", filter.Value switch { true => "Yes", false => "No", _ => string.Empty }),
            // A date range as its box shows it ("2026-12-07 → 2026-12-12", or "2026-12" for a month field), not the
            // stored "[start;end]". "Equals" a range reads as "Release Date: …", as in the prototype.
            DateFilterModel when filter.Value is DateRange range => new(filter.Id, label,
                filter.Operator == ODataOperator.Equal ? ":" : Op(), DateText(range, filter.UIOptions.Format)),
            EnumFilterModel => new(filter.Id, label, Op(), Join((filter.Value as IEnumerable)?.Cast<object>().Select(x => x is Enum e ? e.Describe() : x?.ToString()))),
            StringFilterModel s when s.Value is IEnumerable<string> picks => new(filter.Id, label, Op(), Join(picks.Select(x =>
                s.ValueTexts.Get(x) ?? (s.AutocompleteOptions != null ? "…" : x)))),
            _ => new(filter.Id, label, Op(), filter.ValueToString() ?? string.Empty),
        };
    }

    // The same text the date box shows for each end (FilterUIOptions.Format, else the app's date and time format).
    private static string DateText(DateRange range, string? format)
    {
        var start = range.Start?.ToString(format);
        var end = range.End?.ToString(format);

        if (start == null && end == null)
            return string.Empty;
        if (start == end)
            return start!;

        return $"{start ?? "…"} → {end ?? "…"}";
    }

    private static string Join(IEnumerable<string?>? values) =>
        values == null ? string.Empty : string.Join(", ", values.Where(x => !string.IsNullOrEmpty(x)));
}
