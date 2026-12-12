using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Services;
using static ShiftBlazor.Tests.Shared.DTOs.TestItem;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// While the filter panel is hidden, the find row shows what the list is filtered by, one line, as in the prototype.
/// A click on a filter (or on "+N") opens the panel and changes nothing; a filter's × removes that filter and the list
/// reloads.
/// </summary>
public class FilterSummaryTests : ShiftBlazorTestContext
{
    private int listRequests;
    private string? lastQuery;

    public FilterSummaryTests()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl + "/TestItem").Respond(request =>
        {
            Volatile.Write(ref lastQuery, Uri.UnescapeDataString(request.RequestUri!.Query));
            Interlocked.Increment(ref listRequests);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"value\":[],\"@odata.count\":0}", Encoding.UTF8, "application/json"),
            };
        });
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users*")
            .Respond("application/json", "{\"value\":[],\"@odata.count\":0}");
    }

    private void PanelHidden() => Services.GetRequiredService<SettingManager>().SetFilterPanelState(false);

    private static List<string> Chips(IRenderedComponent<FilterPanelFixture> cut) =>
        cut.FindAll(".shift-list-find-bar .filter-summary-item .filter-summary-main").Select(x => x.GetAttribute("title")!).ToList();

    private static void Filter(IRenderedComponent<FilterPanelFixture> cut, string field, ODataOperator op, object? value, bool reload = true)
    {
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.InvokeAsync(() =>
        {
            var filter = list.Filters.Values.Single(x => x.Field == field);
            filter.Operator = op;
            filter.Value = value;
            if (reload)
                list.Reload();
        });
    }

    private static void ClearNumber(IRenderedComponent<FilterPanelFixture> cut) => Filter(cut, "IntType", ODataOperator.Equal, null, reload: false);

    [Fact]
    public void Nothing_shows_while_the_panel_is_open()
    {
        var cut = Render<FilterPanelFixture>();   // the fixture opens the panel
        Filter(cut, "StringType", ODataOperator.Contains, "abc");

        cut.WaitForAssertion(() => Assert.True(listRequests > 0));
        Thread.Sleep(300);
        cut.Render();
        Assert.Empty(cut.FindAll(".filter-summary"));
    }

    [Fact]
    public void While_hidden_each_filter_the_list_is_filtered_by_shows_in_words_in_the_panels_order()
    {
        PanelHidden();
        var cut = Render<FilterPanelFixture>();
        ClearNumber(cut);
        Filter(cut, "BoolType", ODataOperator.Equal, true, reload: false);
        Filter(cut, "EnumType", ODataOperator.In, new List<object> { TestItemEnum.enum1, TestItemEnum.enum3 }, reload: false);
        Filter(cut, "StringType", ODataOperator.Contains, "abc");

        cut.WaitForAssertion(() => Assert.Equal(3, Chips(cut).Count));
        var chips = Chips(cut);
        Assert.StartsWith("Text ", chips[0]);
        Assert.EndsWith(" abc", chips[0]);
        Assert.StartsWith("Choice ", chips[1]);
        Assert.EndsWith(" enum1, enum3", chips[1]);
        Assert.Equal("Yes or no: Yes", chips[2]);
        // Each one: its × first (named after its filter), then its words, nothing else.
        Assert.All(cut.FindAll(".filter-summary-item"), x => Assert.Equal(["filter-summary-x", "filter-summary-main"],
            x.QuerySelectorAll("button").Select(b => b.ClassName)));
        Assert.Equal(["Remove the Text filter", "Remove the Choice filter", "Remove the Yes or no filter"],
            cut.FindAll(".filter-summary-item .filter-summary-x").Select(x => x.GetAttribute("aria-label")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("yyyy-MM")]   // a month field, like VOLTS's Production Month
    public void A_date_range_reads_as_its_box_shows_it_not_the_stored_text(string? format)
    {
        PanelHidden();
        var cut = Render<FilterPanelFixture>();
        ClearNumber(cut);
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        var date = list.Filters.Values.Single(x => x.Field == "DateTimeType");
        date.UIOptions.Format = format;
        var start = new DateTime(2026, 12, 7);
        var end = new DateTime(2026, 12, 12);
        Filter(cut, "DateTimeType", ODataOperator.Equal, new MudBlazor.DateRange(start, end));

        var expected = format == null
            ? $"Date: {start.ToString((string?)null)} → {end.ToString((string?)null)}"
            : "Date: 2026-12";   // both ends in the same month: shown once
        cut.WaitForAssertion(() => Assert.Equal(expected, Assert.Single(Chips(cut))));
        Assert.DoesNotContain("[", Chips(cut)[0]);
    }

    [Fact]
    public void A_lookup_shows_the_names_of_its_picks_and_names_that_load_later_appear()
    {
        PanelHidden();
        var cut = Render<FilterPanelFixture>();
        ClearNumber(cut);
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        var lookup = list.Filters.Values.Single(x => x.Field == "GuidType");
        Filter(cut, "GuidType", ODataOperator.In, new List<string> { "1", "2" });

        cut.WaitForAssertion(() => Assert.EndsWith(" …, …", Assert.Single(Chips(cut))));   // names not loaded yet

        cut.InvokeAsync(() => lookup.ValueTexts.Learn([("1", "Ann"), ("2", "Bob")]));

        cut.WaitForAssertion(() => Assert.EndsWith(" Ann, Bob", Assert.Single(Chips(cut))));
    }

    [Fact]
    public void It_shows_what_the_list_was_loaded_with_not_a_change_that_was_not_sent()
    {
        PanelHidden();
        var cut = Render<FilterPanelFixture>();
        ClearNumber(cut);
        Filter(cut, "StringType", ODataOperator.Contains, "abc");
        cut.WaitForAssertion(() => Assert.EndsWith(" abc", Assert.Single(Chips(cut))));

        Filter(cut, "StringType", ODataOperator.Contains, "changed", reload: false);
        cut.Render();

        Assert.EndsWith(" abc", Assert.Single(Chips(cut)));
    }

    [Fact]
    public void The_pages_hidden_filter_never_shows()
    {
        PanelHidden();
        var cut = Render<HiddenFilterFixture>();
        cut.WaitForAssertion(() => Assert.True(listRequests > 0));
        cut.Render();

        Assert.Empty(cut.FindAll(".filter-summary-item"));
    }

    [Fact]
    public void Clicking_a_filter_opens_the_panel_and_changes_no_filter()
    {
        PanelHidden();
        var cut = Render<FilterPanelFixture>();
        ClearNumber(cut);
        Filter(cut, "StringType", ODataOperator.Contains, "abc");
        cut.WaitForAssertion(() => Assert.Single(Chips(cut)));
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        var before = listRequests;

        cut.InvokeAsync(() => cut.Find(".filter-summary-main").Click());

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".filter-summary")));
        Assert.True(Services.GetRequiredService<SettingManager>().GetFilterPanelState());
        Assert.Equal("abc", list.Filters.Values.Single(x => x.Field == "StringType").Value);
        Thread.Sleep(300);
        Assert.Equal(before, listRequests);   // opening the panel doesn't reload
    }

    [Fact]
    public void The_x_comes_first_and_removes_only_that_filter_and_reloads()
    {
        var script = JSInterop.SetupModule(x => x.Arguments.Count > 0 && x.Arguments[0] is string path && path.Contains("filterPanel.js"));
        PanelHidden();
        var cut = Render<FilterPanelFixture>();
        ClearNumber(cut);
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        Filter(cut, "BoolType", ODataOperator.Equal, true, reload: false);
        Filter(cut, "StringType", ODataOperator.StartsWith, "abc");
        cut.WaitForAssertion(() => Assert.Equal(2, Chips(cut).Count));
        Assert.All(cut.FindAll(".filter-summary-item"), x => Assert.Contains("filter-summary-x", x.Children[0].ClassList));
        var before = listRequests;

        cut.InvokeAsync(() => cut.FindAll(".filter-summary-item")[0].QuerySelector(".filter-summary-x")!.Click());
        cut.Render();

        Assert.Equal(["Yes or no: Yes"], Chips(cut));   // gone at once, before the list has reloaded
        cut.WaitForAssertion(() => Assert.True(listRequests > before));
        var text = list.Filters.Values.Single(x => x.Field == "StringType");
        Assert.Null(text.Value);
        Assert.Equal(text.OriginalState.Operator, text.Operator);   // back to its starting operator
        Assert.Equal(true, list.Filters.Values.Single(x => x.Field == "BoolType").Value);
        cut.WaitForAssertion(() => Assert.Equal(["Yes or no: Yes"], Chips(cut)));
        // The cursor goes to the x now in that place.
        Assert.Contains(script.Invocations["focusWhenShown"], x => ((string)x.Arguments[0]!).EndsWith(".filter-summary-item:nth-of-type(1) button"));   // its first button: the ×
    }

    [Fact]
    public void A_filter_the_page_starts_as_is_empty_has_no_x_because_removing_it_would_change_nothing()
    {
        // Its × gave it back its starting operator, "is empty": the same request again, and the row unchanged.
        PanelHidden();
        var cut = Render<StartsEmptyFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.WaitForAssertion(() => Assert.True(listRequests > 0));
        cut.InvokeAsync(() =>
        {
            list.Filters.Values.Single(x => x.Field == "ID").Value = "7";
            list.Reload();
        });

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".filter-summary-item").Count));
        var items = cut.FindAll(".filter-summary-item");
        var text = items.Single(x => x.QuerySelector(".filter-summary-main")!.GetAttribute("title")!.StartsWith("Text "));
        var code = items.Single(x => x.QuerySelector(".filter-summary-main")!.GetAttribute("title")!.StartsWith("Code"));
        Assert.Null(text.QuerySelector(".filter-summary-x"));
        Assert.Equal(["filter-summary-main"], text.QuerySelectorAll("button").Select(x => x.ClassName));   // a click still opens the panel
        Assert.NotNull(code.QuerySelector(".filter-summary-x"));   // an ordinary filter keeps its ×
    }

    [Fact]
    public void A_filter_that_starts_as_is_empty_gets_its_x_back_once_its_operator_is_changed()
    {
        // Then the × does something: it puts "is empty" back.
        PanelHidden();
        var cut = Render<StartsEmptyFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.WaitForAssertion(() => Assert.True(listRequests > 0));
        cut.InvokeAsync(() =>
        {
            var text = list.Filters.Values.Single(x => x.Field == "StringType");
            text.Operator = ODataOperator.Contains;
            text.Value = "abc";
            list.Reload();
        });

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".filter-summary-item").QuerySelector(".filter-summary-x")));
        cut.InvokeAsync(() => cut.Find(".filter-summary-x").Click());

        cut.WaitForAssertion(() => Assert.Contains("StringType eq null", Volatile.Read(ref lastQuery)));
    }

    [Fact]
    public void The_x_sends_what_the_row_shows_not_a_change_made_in_the_panel_without_pressing_Filter()
    {
        // Sarmad's case: Text = abc is loaded; then xyz is typed in the panel without pressing Filter and the panel is
        // closed. The row still says "abc", so the × on another filter must not send xyz.
        PanelHidden();
        var cut = Render<FilterPanelFixture>();
        ClearNumber(cut);
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        Filter(cut, "BoolType", ODataOperator.Equal, true, reload: false);
        Filter(cut, "StringType", ODataOperator.Contains, "abc");
        cut.WaitForAssertion(() => Assert.Equal(2, Chips(cut).Count));
        Filter(cut, "StringType", ODataOperator.StartsWith, "xyz", reload: false);
        var before = listRequests;

        cut.InvokeAsync(() => cut.FindAll(".filter-summary-item").Single(x => x.TextContent.Contains("Yes or no")).QuerySelector(".filter-summary-x")!.Click());

        cut.WaitForAssertion(() => Assert.True(listRequests > before));
        Thread.Sleep(200);
        var query = Volatile.Read(ref lastQuery)!;
        Assert.Contains("contains(StringType,'abc')", query);
        Assert.DoesNotContain("xyz", query);
        Assert.DoesNotContain("BoolType", query);
        var text = list.Filters.Values.Single(x => x.Field == "StringType");
        Assert.Equal("abc", text.Value);   // the panel holds what the list is loaded with again
        Assert.Equal(ODataOperator.Contains, text.Operator);
        cut.WaitForAssertion(() => Assert.EndsWith(" abc", Assert.Single(Chips(cut))));
    }

    [Fact]
    public void Removing_from_the_row_never_touches_the_pages_hidden_filter()
    {
        PanelHidden();
        var cut = Render<HiddenFilterFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.InvokeAsync(() =>
        {
            list.Filters.Values.Single(x => !x.IsHidden).Value = "abc";
            list.Reload();
        });
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".filter-summary-item")));

        cut.InvokeAsync(() => cut.Find(".filter-summary-x").Click());

        cut.WaitForAssertion(() => Assert.Null(list.Filters.Values.Single(x => !x.IsHidden).Value));
        Assert.Equal("42", list.Filters.Values.Single(x => x.IsHidden).Value);
    }

    [Fact]
    public void Plus_n_opens_the_panel_too()
    {
        PanelHidden();
        var cut = Render<FilterPanelFixture>();
        ClearNumber(cut);
        Filter(cut, "StringType", ODataOperator.Contains, "abc");
        cut.WaitForAssertion(() => Assert.Single(Chips(cut)));

        cut.InvokeAsync(() => cut.Find(".filter-summary-more").Click());

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".filter-summary")));
    }
}
