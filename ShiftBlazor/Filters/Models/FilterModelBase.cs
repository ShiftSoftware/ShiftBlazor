using MudBlazor;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Utils;
using System.Collections;
using System.Text.Json;

namespace ShiftSoftware.ShiftBlazor.Filters.Models;

public abstract class FilterModelBase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Field { get; set; } = string.Empty;
    private ODataOperator requestedOperator;
    public ODataOperator Operator
    {
        get => AllowedOperators is { Count: > 0 } allowed && !allowed.Contains(requestedOperator) ? allowed[0] : requestedOperator;
        set => requestedOperator = value;
    }
    internal Func<FieldQueryRule?>? QueryRule { get; set; }
    public IReadOnlyList<ODataOperator>? AllowedOperators => QueryRule?.Invoke()?.Operators;
    public object? Value { get; set; }
    public bool IsHidden { get; set; }
    public bool IsImmediate { get; set; }
    public string? Prefix { get; set; }
    public bool IsCollection { get; set; }
    public FilterUIOptions UIOptions { get; set; } = new();
    internal bool IsDefault { get; set; }
    internal FilterModelBase OriginalState;

    /// <summary>
    /// The Id of the ID filter a list adds by itself (ShiftList), so the filter panel can tell it from an ID filter
    /// the page declared.
    /// </summary>
    internal static readonly Guid ListIdFilterId = new("6bd4e4b6-2a1c-4c05-8e3f-1f0f2f6a51d2");

    public bool IsNoValueOperator => Operator == ODataOperator.IsEmpty || Operator == ODataOperator.IsNotEmpty;

    /// <summary>
    /// The operators this kind of filter supports, in the order the operator menu lists them.
    /// Empty when the filter has no operator menu (yes/no filters).
    /// </summary>
    public virtual IReadOnlyList<ODataOperator> AvailableOperators => [];

    /// <summary>
    /// What the operator menu offers: the field's protected-data rule when it has one,
    /// otherwise <see cref="AvailableOperators"/>.
    /// </summary>
    public IReadOnlyList<ODataOperator> MenuOperators => AllowedOperators ?? AvailableOperators;

    /// <summary>
    /// True when the operator differs from the one the list started with, so the panel can show
    /// that a filter is using a non-default operator. Reset sets it back to false.
    /// </summary>
    public bool IsOperatorChanged => Operator != OriginalState.Operator;

    public abstract ODataFilterGenerator ToODataFilter();
    public abstract object? ParseValue(object? obj);
    public abstract string? ValueToString();
    public abstract bool HasValue();

    public FilterModelBase()
    {
        OriginalState = (FilterModelBase)this.MemberwiseClone();
    }

    /// <summary>Names of picked IDs as the box shows them (lookup filters); shared with copies of this filter.</summary>
    internal ValueTextBook ValueTexts { get; } = new();

    /// <summary>The filter as it is now, for the row shown while the panel is hidden: later changes to this filter don't
    /// change the copy (a new value is always a new object), but names that arrive later do (the book is shared).</summary>
    internal FilterModelBase SummaryCopy() => (FilterModelBase)MemberwiseClone();

    internal FilterModelBase Clone()
    {
        OriginalState = (FilterModelBase)this.MemberwiseClone();
        return OriginalState;
    }

    protected static string? Join(IEnumerable? values)
    {
        if (values == null)
            return null;

        var items = values.Cast<object>().Select(x => x?.ToString());
        return JsonSerializer.Serialize(items);
    }

    protected static IEnumerable<string>? Split(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return null;

        try
        {
            return JsonSerializer.Deserialize<List<string>>(value);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Reset(bool resetHidden = false)
    {
        if (!IsHidden || resetHidden)
        {
            Value = null;
            Operator = OriginalState.Operator;
        }
    }

    public static FilterModelBase CreateFilter(string path, Type propertyType, Type? objectType = null, bool isDefault = false)
    {
        var fieldType = FieldType.Identify(propertyType);
        FilterModelBase? filter = null;

        if (fieldType.IsString || fieldType.IsGuid)
        {
            filter = new StringFilterModel { };
            if (objectType != null)
            {
                ((StringFilterModel)filter).DtoType = objectType;
            }
        }
        else if (fieldType.IsEnum)
        {
            filter = new EnumFilterModel
            {
                EnumType = propertyType,
            };
        }
        else if (fieldType.IsBoolean)
        {
            filter = new BooleanFilterModel { };
        }
        else if (fieldType.IsNumber)
        {
            filter = new NumericFilterModel { };
        }
        else if (Misc.IsDateTime(propertyType))
        {
            filter = new DateFilterModel { };
        }

        filter ??= new StringFilterModel { };
        filter.Field = path;
        filter.Id = Guid.NewGuid();
        filter.IsDefault = isDefault;

        return filter;
    }
}
