namespace ShiftSoftware.ShiftBlazor.Components;

/// <summary>
/// For something that holds back a list's first load (ShiftList.ActiveOperations) and is now done: the filter panel,
/// once a default saved filter's values are in its boxes.
/// </summary>
internal interface IHeldFirstLoad
{
    /// <summary>
    /// The first load only waits a moment for what holds it. If it is still waiting it goes now; if it has already
    /// read the filters (it waited too long), the list loads again; if it hasn't started, it will read them when it does.
    /// </summary>
    void ReleaseFirstLoad();
}
