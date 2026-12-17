using System.Net;
using System.Net.Http.Json;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

public class ShiftListEventsTests : ShiftBlazorTestContext
{
    private void Answer(HttpStatusCode status = HttpStatusCode.OK)
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(_ => new HttpResponseMessage(status)
        {
            Content = JsonContent.Create(new ODataDTO<User> { Count = 12, Value = [new User { ID = "1", Name = "Sara", Email = "" }] }),
        });
    }

    private IRenderedComponent<ShiftList<User>> List(Action<ComponentParameterCollectionBuilder<ShiftList<User>>>? more = null) =>
        Render<ShiftList<User>>(p =>
        {
            p.Add(x => x.EntitySet, "Users");
            more?.Invoke(p);
        });

    // The event comes after the last render, so cut.WaitForAssertion would not look again.
    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
            await Task.Delay(20);

        Assert.True(condition());
    }

    [Fact]
    public async Task OnDataLoadedFiresAfterEveryLoadWithTheRows()
    {
        Answer();
        var loads = new List<GridData<User>>();
        var cut = List(p => p.Add(x => x.OnDataLoaded, (GridData<User> data) => loads.Add(data)));

        await Until(() => loads.Count == 1);
        Assert.Equal("Sara", Assert.Single(loads[0].Items).Name);
        Assert.Equal(12, loads[0].TotalItems);

        await cut.InvokeAsync(() => cut.Instance.DataGrid!.ReloadServerData());
        await Until(() => loads.Count == 2);
    }

    [Fact]
    public async Task OnDataLoadedDoesNotFireWhenTheLoadFails()
    {
        Answer(HttpStatusCode.InternalServerError);
        var loads = 0;
        var cut = List(p => p.Add(x => x.OnDataLoaded, (GridData<User> _) => { loads++; }));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Instance.ErrorMessage));

        // The event comes a moment after the load, so give a wrong one the time to arrive.
        await Task.Delay(200);
        Assert.Equal(0, loads);
    }

    [Fact]
    public async Task ASlowSelectionHandlerDoesNotBreakTheLoad()
    {
        Answer();
        var reloads = 0;
        IRenderedComponent<ShiftList<User>> cut = default!;
        cut = List(p => p.Add(x => x.EnableSelection, true).Add(x => x.OnSelectStateChanged, async (SelectState<User> s) =>
        {
            // The app loads the list again from its own event, after the filter cleared the selection.
            if (s.Count == 0 && reloads++ == 0)
                await cut.Instance.DataGrid!.ReloadServerData();
        }));
        await Until(() => cut.Instance.PageItems.Count == 1);
        await cut.InvokeAsync(() => cut.Instance.SelectAll(true));

        await cut.InvokeAsync(() => cut.Instance.FilterDeleted(true));

        await Until(() => reloads == 1 && !cut.Instance.IsLoading);
        Assert.Null(cut.Instance.ErrorMessage);
    }

    [Fact]
    public async Task SetSortCanBeCalledAgainForTheSameField()
    {
        Answer();
        var cut = List();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Instance.DataGrid));

        await cut.InvokeAsync(() =>
        {
            cut.Instance.SetSort(nameof(User.Name), SortDirection.Ascending);
            cut.Instance.SetSort(nameof(User.Email), SortDirection.Ascending);
            cut.Instance.SetSort(nameof(User.Name), SortDirection.Descending);
        });

        var sorts = cut.Instance.DataGrid!.SortDefinitions;
        Assert.Equal(2, sorts.Count);
        Assert.True(sorts[nameof(User.Name)].Descending);
        // It keeps its place: the list is still sorted by name first.
        Assert.True(sorts[nameof(User.Name)].Index < sorts[nameof(User.Email)].Index);
    }
}
