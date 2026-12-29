using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftBlazor.Tests.Viewer.Components.ShiftList;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

/// <summary>
/// "Select all" covers rows on pages the browser never loaded, so unticking a row cannot become a
/// list of the other rows. It travels to the server inside the filter instead.
/// </summary>
public class ShiftListSelectionTests : ShiftBlazorTestContext
{
    private static List<User> Users => Enumerable.Range(1, 12)
        .Select(x => new User { ID = x.ToString(), Name = $"User {x}", Email = "" })
        .ToList();

    private IRenderedComponent<ShiftListTestSelection> RenderList(List<User>? values = null, Action<SelectState<User>>? onChanged = null)
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(request =>
        {
            var skip = int.Parse(Regex.Match(request.RequestUri!.Query, @"\$skip=(\d+)").Groups[1].Value);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new ODataDTO<User> { Count = 12, Value = Users.Skip(skip).Take(5).ToList() }),
            };
        });

        var cut = Render<ShiftListTestSelection>(p => p
            .Add(x => x.Values, values)
            .Add(x => x.OnSelectStateChanged, x => onChanged?.Invoke(x)));
        cut.WaitForAssertion(() => Assert.Equal(Math.Min(5, values?.Count ?? 5), Boxes(cut).Count));
        return cut;
    }

    private static IReadOnlyList<IRenderedComponent<MudCheckBox<bool>>> Boxes(IRenderedComponent<ShiftListTestSelection> cut) =>
        cut.FindComponents<MudCheckBox<bool>>();

    private static bool? Header(IRenderedComponent<ShiftListTestSelection> cut) =>
        cut.FindComponent<MudCheckBox<bool?>>().Instance.Value;

    // 0 is the box in the header, 1 is the first row.
    private static Task Click(IRenderedComponent<ShiftListTestSelection> cut, int box) => cut.InvokeAsync(() =>
    {
        if (box == 0)
            cut.FindComponent<MudCheckBox<bool?>>().Find("input").Change(Header(cut) != true);
        else
            Boxes(cut)[box - 1].Find("input").Change(!Boxes(cut)[box - 1].Instance.Value);
    });

    private static bool[] Ticked(IRenderedComponent<ShiftListTestSelection> cut) =>
        Boxes(cut).Select(x => x.Instance.Value).ToArray();

    private static SelectState<User> State(IRenderedComponent<ShiftListTestSelection> cut) =>
        cut.FindComponent<ShiftList<User>>().Instance.SelectState;

    // What a bulk action sends: the endpoint reads it as a SelectStateDTO.
    private static SelectStateDTO<User> Sent(SelectState<User> state) =>
        JsonSerializer.Deserialize<SelectStateDTO<User>>(JsonSerializer.Serialize(state))!;

    [Fact]
    public async Task UntickingOneRowKeepsTheOthersSelected()
    {
        var cut = RenderList();
        await Click(cut, 0);
        Assert.Equal(12, State(cut).Count);

        await Click(cut, 2);

        Assert.Equal([true, false, true, true, true], Ticked(cut));
        Assert.Equal(11, State(cut).Count);
        Assert.Contains("11", cut.Find(".mud-table-pagination, .mud-data-grid-pager, .mud-table").TextContent);
    }

    [Fact]
    public async Task TheServerIsToldWhichRowsToLeaveOut()
    {
        var cut = RenderList();
        await Click(cut, 0);
        await Click(cut, 2);
        await Click(cut, 4);

        var sent = Sent(State(cut));
        Assert.True(sent.All);
        Assert.Equal("not (ID in ('2','4'))", sent.Filter);
        Assert.Equal(10, sent.Count);
    }

    [Fact]
    public async Task TheRowsToLeaveOutAreAddedToTheFilterOfTheList()
    {
        var cut = RenderList();
        var list = cut.FindComponent<ShiftList<User>>().Instance;
        await cut.InvokeAsync(() => list.FilterDeleted(false));
        cut.WaitForAssertion(() => Assert.NotNull(State(cut).Filter));
        var listFilter = State(cut).Filter;

        await Click(cut, 0);
        await Click(cut, 2);
        Assert.Equal($"({listFilter}) and not (ID in ('2'))", State(cut).Filter);

        await Click(cut, 2);
        Assert.Equal(listFilter, State(cut).Filter);
        Assert.Equal(12, State(cut).Count);
    }

    [Theory]
    [InlineData("a&b")]
    [InlineData("50% + 1/2 #3?")]
    public async Task TheServerGetsTheFilterAsTheUserWroteIt(string text)
    {
        var cut = RenderList();
        var list = cut.FindComponent<ShiftList<User>>().Instance;
        await cut.InvokeAsync(() =>
        {
            list.AddFilter(Guid.NewGuid(), nameof(User.Name), ShiftSoftware.ShiftBlazor.Enums.ODataOperator.NotContains, text);
            return list.DataGrid!.ReloadServerData();
        });

        // The filter goes in the request body. Escaped for a URL, "does not contain a&b" would reach every row.
        Assert.Contains($"'{text}'", Sent(State(cut)).Filter);
        Assert.DoesNotContain(text, list.CurrentUri!.AbsoluteUri);
    }

    [Fact]
    public async Task AnUntickedRowStaysUntickedOnAnotherPageAndAfterAReload()
    {
        var cut = RenderList();
        var grid = cut.FindComponent<MudDataGrid<User>>();
        await Click(cut, 0);
        await Click(cut, 2);

        await cut.InvokeAsync(() => grid.Instance.NavigateTo(MudBlazor.Page.Next));
        cut.WaitForAssertion(() => Assert.Contains("User 6", cut.Markup));
        Assert.Equal([true, true, true, true, true], Ticked(cut));
        Assert.Equal(11, State(cut).Count);

        await cut.InvokeAsync(() => grid.Instance.NavigateTo(MudBlazor.Page.Previous));
        cut.WaitForAssertion(() => Assert.Contains("User 2", cut.Markup));
        Assert.Equal([true, false, true, true, true], Ticked(cut));
        Assert.Equal("not (ID in ('2'))", State(cut).Filter);
    }

    [Fact]
    public async Task AChangedFilterClearsASelectionWithUntickedRows()
    {
        // The unticked row may not be in the new result, so neither the count nor the meaning of
        // "all except" is certain any more.
        SelectState<User>? reported = null;
        var cut = RenderList(onChanged: x => reported = x);
        await Click(cut, 0);
        await Click(cut, 2);
        reported = null;

        await cut.InvokeAsync(() => cut.FindComponent<ShiftList<User>>().Instance.FilterDeleted(true));

        cut.WaitForAssertion(() => Assert.Equal(0, State(cut).Count));
        Assert.False(State(cut).All);
        await Until(() => reported != null);
    }

    // The event comes after the last render, so cut.WaitForAssertion would not look again.
    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
            await Task.Delay(20);

        Assert.True(condition());
    }

    [Fact]
    public async Task TheHeaderShowsThatOnlySomeRowsAreSelected()
    {
        var cut = RenderList();
        Assert.False(Header(cut));
        await Click(cut, 1);
        Assert.Null(Header(cut));

        await Click(cut, 0);
        Assert.True(Header(cut));

        await Click(cut, 1);
        Assert.Null(Header(cut));

        // From "some", one click selects everything, and the next one clears it.
        await Click(cut, 0);
        Assert.Equal(12, State(cut).Count);
        await Click(cut, 0);
        Assert.Equal(0, State(cut).Count);
    }

    [Fact]
    public async Task UntickingEveryRowLeavesNothingSelected()
    {
        var cut = RenderList(Users.Take(5).ToList());
        await Click(cut, 0);
        for (var i = 1; i <= 5; i++)
            await Click(cut, i);

        Assert.Equal(0, State(cut).Count);
        Assert.False(State(cut).All);
    }

    [Fact]
    public async Task AListWithItsOwnValuesKeepsTheOtherRowsAsItems()
    {
        // No server query stands behind these rows, so a filter could not describe them.
        var cut = RenderList(Users);
        await Click(cut, 0);
        await Click(cut, 2);

        Assert.False(State(cut).All);
        Assert.Null(State(cut).Filter);
        Assert.Equal(11, State(cut).Count);
        Assert.DoesNotContain(State(cut).Items, x => x.ID == "2");
        Assert.Equal([true, false, true, true, true], Ticked(cut));
    }

    [Fact]
    public async Task TheClearButtonKeepsTheFilterForTheNextSelectAll()
    {
        // Without the filter, a bulk action on "all" would reach rows that the list does not show.
        SelectState<User>? reported = null;
        var cut = RenderList(onChanged: x => reported = x);
        await cut.InvokeAsync(() => cut.FindComponent<ShiftList<User>>().Instance.FilterDeleted(false));
        cut.WaitForAssertion(() => Assert.Equal("(IsDeleted eq false)", State(cut).Filter));

        await Click(cut, 1);
        reported = null;
        await cut.InvokeAsync(() => cut.Find(".shift-list-clear-selection").Click());
        Assert.Equal(0, State(cut).Count);
        Assert.NotNull(reported);

        await Click(cut, 0);
        Assert.Equal("(IsDeleted eq false)", Sent(State(cut)).Filter);
    }

    [Fact]
    public async Task SelectAllInAListWithItsOwnValuesNamesTheRows()
    {
        // "All" without a filter means every row of the table to the server, not the rows of this list.
        var cut = RenderList(Users.Take(2).ToList());
        await Click(cut, 0);

        var sent = Sent(State(cut));
        Assert.False(sent.All);
        Assert.Equal(["1", "2"], sent.Items.Select(x => x.ID));
        Assert.Equal([true, true], Ticked(cut));

        await Click(cut, 0);
        Assert.Equal(0, State(cut).Count);
    }

    [Fact]
    public async Task ARowThatLeavesTheValuesAlsoLeavesTheSelection()
    {
        SelectState<User>? reported = null;
        var cut = RenderList(Users.Take(3).ToList(), onChanged: x => reported = x);
        await Click(cut, 0);
        reported = null;

        cut.Render(p => p.Add(x => x.Values, Users.Take(2).ToList()));

        Assert.Equal(["1", "2"], State(cut).Items.Select(x => x.ID));
        await Until(() => reported != null);
    }

    [Fact]
    public async Task SelectAllWhileFindHidesRowsSelectsOnlyTheRowsOnTheScreen()
    {
        var cut = RenderList();
        await cut.InvokeAsync(() => cut.Find(".shift-list-find input").Input("User 5"));
        await Until(() => Ticked(cut).Length == 1);

        await Click(cut, 0);

        var sent = Sent(State(cut));
        Assert.False(sent.All);
        Assert.Equal("5", Assert.Single(sent.Items).ID);
    }

    [Fact]
    public async Task AnotherFilterEndsSelectAll()
    {
        var cut = RenderList();
        await Click(cut, 0);
        Assert.Equal(12, State(cut).Count);

        await cut.InvokeAsync(() => cut.FindComponent<ShiftList<User>>().Instance.FilterDeleted(true));

        cut.WaitForAssertion(() => Assert.Equal("(IsDeleted eq true)", State(cut).Filter));
        Assert.Equal(0, State(cut).Count);
        Assert.False(State(cut).All);
    }

    [Fact]
    public async Task UntickingEveryRowOfAServerListLeavesNothingSelected()
    {
        var cut = RenderList();
        var list = cut.FindComponent<ShiftList<User>>().Instance;
        await Click(cut, 0);
        await cut.InvokeAsync(async () =>
        {
            foreach (var user in Users)
                await list.SelectRow(user);
        });

        Assert.Equal(0, State(cut).Count);
        Assert.False(State(cut).All);
    }
}
