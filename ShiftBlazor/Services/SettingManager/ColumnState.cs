
namespace ShiftSoftware.ShiftBlazor.Services;

public class ColumnState
{
    /// <summary>
    /// Names the column in every language. Null in layouts saved by older versions, and for a
    /// template column without a tag; those are matched by <see cref="Title"/>.
    /// </summary>
    public string? Key { get; set; }

    public string Title { get; set; } = string.Empty;
    public bool Visible { get; set; }
    public bool Sticky { get; set; }
}
