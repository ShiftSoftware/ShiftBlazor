using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftBlazor.Tests.Viewer.Components.ShiftList;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

/// <summary>
/// What the cells of a foreign column show while their names are on the way, and which answer wins
/// when the answers of two pages arrive in the wrong order.
/// </summary>
public class ForeignColumnLoadingTests : ShiftBlazorTestContext
{
    private readonly List<PendingNames> Requests = [];

    private sealed record PendingNames(string[] Ids, TaskCompletionSource<HttpResponseMessage> Answer)
    {
        public void Succeed() => Answer.SetResult(new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new ODataDTO<User>
            {
                Count = Ids.Length,
                Value = Ids.Select(x => new User { ID = x, Name = $"Name of {x}", Email = "" }).ToList(),
            }),
        });

        // A broken body, not an exception: the mock handler never passes on an exception that comes late.
        public void Fail() => Answer.SetResult(new(HttpStatusCode.OK) { Content = new StringContent("not json") });
    }

    private IRenderedComponent<ShiftListTestForeignColumnPaging> RenderList()
    {
        var users = Enumerable.Range(1001, 15)
            .Select(x => new User { ID = x.ToString(), Name = $"User {x}", Email = "" })
            .ToList();

        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(request =>
        {
            var skip = int.Parse(Regex.Match(request.RequestUri!.Query, @"\$skip=(\d+)").Groups[1].Value);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new ODataDTO<User> { Count = users.Count, Value = users.Skip(skip).Take(5).ToList() }),
            };
        });
        MockHttp.When(HttpMethod.Get, BaseUrl + "/odata/IdentityPublicUser").Respond(request =>
        {
            var ids = Regex.Matches(Uri.UnescapeDataString(request.RequestUri!.Query), @"'(\d{4})'").Select(x => x.Groups[1].Value).ToArray();
            var pending = new PendingNames(ids, new(TaskCreationOptions.RunContinuationsAsynchronously));
            Requests.Add(pending);
            return pending.Answer.Task;
        });

        return Render<ShiftListTestForeignColumnPaging>();
    }

    private static string[] NameCells(IRenderedComponent<ShiftListTestForeignColumnPaging> cut) =>
        cut.FindAll(".mud-table-body tr.mud-table-row td:nth-child(3)")
            .Select(x => x.QuerySelector(".mud-skeleton") != null ? "loading" : x.TextContent.Trim())
            .ToArray();

    private static string[] Names(int first) => Enumerable.Range(first, 5).Select(x => $"Name of {x}").ToArray();

    private static readonly string[] AllLoading = Enumerable.Repeat("loading", 5).ToArray();

    private async Task GoToPage(IRenderedComponent<ShiftListTestForeignColumnPaging> cut, int page)
    {
        var grid = cut.FindComponent<MudDataGrid<User>>();
        await cut.InvokeAsync(() => grid.Instance.NavigateTo(page > grid.Instance.CurrentPage ? MudBlazor.Page.Next : MudBlazor.Page.Previous));
        cut.WaitForAssertion(() => Assert.Contains($"User {1001 + page * 5}", cut.Markup));
    }

    private async Task<IRenderedComponent<ShiftListTestForeignColumnPaging>> RenderFirstPage()
    {
        var cut = RenderList();
        cut.WaitForAssertion(() => Assert.Single(Requests));
        await cut.InvokeAsync(Requests[0].Succeed);
        cut.WaitForAssertion(() => Assert.Equal(Names(1001), NameCells(cut)));
        return cut;
    }

    [Fact]
    public async Task ShowsThatNamesAreLoadingAfterAPageChange()
    {
        var cut = await RenderFirstPage();

        await GoToPage(cut, 1);
        cut.WaitForAssertion(() => Assert.Equal(2, Requests.Count));
        cut.WaitForAssertion(() => Assert.Equal(AllLoading, NameCells(cut)));

        await cut.InvokeAsync(Requests[1].Succeed);
        cut.WaitForAssertion(() => Assert.Equal(Names(1006), NameCells(cut)));
    }

    [Fact]
    public async Task IgnoresALateAnswerForAnEarlierPage()
    {
        var cut = await RenderFirstPage();

        await GoToPage(cut, 1);
        await GoToPage(cut, 2);
        cut.WaitForAssertion(() => Assert.Equal(3, Requests.Count));

        await cut.InvokeAsync(Requests[2].Succeed);
        cut.WaitForAssertion(() => Assert.Equal(Names(1011), NameCells(cut)));

        await cut.InvokeAsync(Requests[1].Succeed);
        await Task.Delay(100);
        cut.Render();
        Assert.Equal(Names(1011), NameCells(cut));
    }

    [Fact]
    public async Task IgnoresALateFailureForAnEarlierPage()
    {
        var cut = await RenderFirstPage();

        await GoToPage(cut, 1);
        await GoToPage(cut, 2);
        cut.WaitForAssertion(() => Assert.Equal(3, Requests.Count));

        await cut.InvokeAsync(Requests[2].Succeed);
        cut.WaitForAssertion(() => Assert.Equal(Names(1011), NameCells(cut)));

        await cut.InvokeAsync(Requests[1].Fail);
        await Task.Delay(100);
        cut.Render();
        Assert.Equal(Names(1011), NameCells(cut));
    }

    [Fact]
    public async Task KeepsTheNamesWhileTheSameRowsReload()
    {
        var cut = await RenderFirstPage();

        var grid = cut.FindComponent<MudDataGrid<User>>();
        await cut.InvokeAsync(() => grid.Instance.ReloadServerData());
        cut.WaitForAssertion(() => Assert.Equal(2, Requests.Count));
        cut.Render();

        Assert.Equal(Names(1001), NameCells(cut));
    }
}
