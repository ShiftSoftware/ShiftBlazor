using ShiftSoftware.ShiftEntity.Model.Dtos;
using System.Text.Json.Serialization;


namespace ShiftSoftware.ShiftBlazor.Components;

public class SelectState<T> : SelectStateDTO<T> where T : ShiftEntityDTOBase
{
    // O(1) membership test for per-row rendering. Row templates check selection on EVERY row on
    // EVERY render (row class + checkbox state); scanning Items there is O(rows × selected) per
    // render, which visibly lags large pages. Mutate the selection through the methods below —
    // writing to Items directly bypasses this index.
    private readonly HashSet<string?> ids = [];

    // Rows the user unticked while "select all" is on. The browser only holds one page, so the other
    // rows cannot be listed; they are described as "all of them, except these".
    private readonly HashSet<string> excludedIds = [];

    // What the list itself reports. Filter and Total, which are what a bulk action sends, are these
    // two with the unticked rows taken out.
    private string? listFilter;
    private int listTotal;

    public bool Contains(T item) => ids.Count > 0 && ids.Contains(item.ID);

    /// <summary>Whether the row is selected, by itself or through "select all".</summary>
    public bool IsSelected(T item) => All ? item.ID == null || !excludedIds.Contains(item.ID) : Contains(item);

    /// <summary>The rows that the user unticked while "select all" is on. The server is told about them in <see cref="SelectStateDTO{T}.Filter"/>.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<string> ExcludedIds => excludedIds;

    /// <summary>The number of rows in the list, selected or not.</summary>
    internal int ListTotal => listTotal;

    /// <summary>True when every row is selected, with no unticked row.</summary>
    internal bool IsEverythingSelected => All && excludedIds.Count == 0;

    /// <summary>Stores the number of rows in the list.</summary>
    internal void SetListTotal(int total)
    {
        listTotal = total;
        ApplyExclusions();
    }

    /// <summary>
    /// Stores the filter of the list. Returns true when that cleared the selection: "all" was said about
    /// the rows of the old filter, and a bulk action must not reach rows that the user never chose.
    /// </summary>
    internal bool SetListFilter(string? filter)
    {
        var clear = All && filter != listFilter;

        listFilter = filter;

        if (clear)
        {
            All = false;
            ClearItems();
        }

        ApplyExclusions();

        return clear;
    }

    /// <summary>Unticks a row while "select all" is on, or ticks it again.</summary>
    internal void ToggleExcluded(T item)
    {
        if (item.ID == null)
            return;

        if (!excludedIds.Remove(item.ID))
            excludedIds.Add(item.ID);

        if (excludedIds.Count >= listTotal)
        {
            All = false;
            excludedIds.Clear();
        }

        ApplyExclusions();
    }

    private void ApplyExclusions()
    {
        Total = Math.Max(0, listTotal - excludedIds.Count);

        if (excludedIds.Count == 0)
        {
            Filter = listFilter;
            return;
        }

        var excluded = $"not ({nameof(ShiftEntityDTOBase.ID)} in ({string.Join(",", excludedIds.Select(x => $"'{x.Replace("'", "''")}'"))}))";
        Filter = string.IsNullOrWhiteSpace(listFilter) ? excluded : $"({listFilter}) and {excluded}";
    }

    /// <summary>Toggles the item: removes it when present, adds it otherwise. Returns true when the item ended up selected.</summary>
    public bool Toggle(T item)
    {
        if (ids.Remove(item.ID))
        {
            Items.RemoveAll(x => x.ID == item.ID);
            return false;
        }

        Items.Add(item);
        ids.Add(item.ID);
        return true;
    }

    /// <summary>Selects exactly these rows.</summary>
    internal void SelectItems(IEnumerable<T> items)
    {
        All = false;
        ClearItems();

        foreach (var item in items)
        {
            Items.Add(item);
            ids.Add(item.ID);
        }
    }

    /// <summary>Replaces the selected items with the newly loaded ones, so a selected row never keeps its old values.</summary>
    internal void UpdateItems(IEnumerable<T> loaded)
    {
        if (Items.Count == 0)
            return;

        var newItems = loaded.Where(x => ids.Contains(x.ID)).DistinctBy(x => x.ID).ToDictionary(x => x.ID ?? "");

        for (var i = 0; i < Items.Count; i++)
        {
            if (newItems.TryGetValue(Items[i].ID ?? "", out var item))
                Items[i] = item;
        }
    }

    /// <summary>Clears the selection. The filter of the list stays, because the next "select all" still needs it.</summary>
    public void Clear()
    {
        Items.Clear();
        ids.Clear();
        excludedIds.Clear();
        All = false;
        ApplyExclusions();
    }

    /// <summary>Clears only the selected items (keeps the current Filter), e.g. when toggling select-all.</summary>
    public void ClearItems()
    {
        Items.Clear();
        ids.Clear();
        excludedIds.Clear();
        ApplyExclusions();
    }
}
