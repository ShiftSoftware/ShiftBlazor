using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Utils;

namespace ShiftSoftware.ShiftBlazor.Filters.Models;

public class StringFilterModel : FilterModelBase
{
    public Type? DtoType { get; set; }
    public AutocompleteOptions? AutocompleteOptions { get; set; }

    /// <summary>
    /// Set by the filter UI when the field's DTO has ShiftEntityKeyAndName and the list has an entity set,
    /// so the user can also pick values from a list (In / Not In) on top of typing text.
    /// </summary>
    internal bool CanPickFromList { get; set; }

    private static readonly ODataOperator[] TextOperators =
    [
        ODataOperator.Equal, ODataOperator.NotEqual,
        ODataOperator.StartsWith, ODataOperator.NotStartsWith,
        ODataOperator.EndsWith, ODataOperator.NotEndsWith,
        ODataOperator.Contains, ODataOperator.NotContains,
        ODataOperator.IsNotEmpty, ODataOperator.IsEmpty,
    ];

    private static readonly ODataOperator[] PickOperators = [ODataOperator.In, ODataOperator.NotIn];

    private static readonly ODataOperator[] TextAndPickOperators = [.. TextOperators, .. PickOperators];

    // An autocomplete filter (ForeignFilter) only picks from a list; a plain text filter only types.
    public override IReadOnlyList<ODataOperator> AvailableOperators =>
        AutocompleteOptions != null ? PickOperators
        : CanPickFromList ? TextAndPickOperators
        : TextOperators;

    private bool IsMultiValueOperator => Operator is ODataOperator.In or ODataOperator.NotIn;

    public override bool HasValue()
    {
        return (Value is string text && !string.IsNullOrWhiteSpace(text))
            || (Value is IEnumerable<object> list && list.Any())
            || (Value != null && Value is not string && Value is not IEnumerable<object>);
    }

    public override object? ParseValue(object? obj)
    {
        var str = obj?.ToString();

        // In/NotIn operators hold a collection of strings (e.g. from an autocomplete)
        if (IsMultiValueOperator)
            return Split(str)?.ToList();

        return str;
    }

    public override string? ValueToString()
    {
        if (Value is IEnumerable<object> list)
            return Join(list);

        return Value?.ToString();
    }

    public override ODataFilterGenerator ToODataFilter()
    {
        var filter = new ODataFilterGenerator(true, Id);
        if (AllowedOperators is { Count: 0 }) return filter;
        var hasValue = this.HasValue();
        var builder = new ODataFilter
        {
            Field = Field,
            Operator = Operator,
            Prefix = Prefix,
            IsCollection = IsCollection,
        };

        if (IsNoValueOperator)
        {
            filter.Add(builder);
        }
        else if (this.HasValue())
        {
            builder.Value = Value;
            filter.Add(builder);
        }

        return filter;
    }
}
