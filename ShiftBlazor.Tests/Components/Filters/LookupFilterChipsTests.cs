using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Services;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Filters.UI;
using ShiftSoftware.ShiftEntity.Model.Dtos;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// Lookup filters (Company, Branch...) show their picks as "first" and "+N", as in the prototype, instead of only a
/// count, and the box stays one line even when a page turned grouping off. The list behind it, the picking and the
/// removing stay ShiftAutocomplete's own.
/// </summary>
public class LookupFilterChipsTests : ShiftBlazorTestContext
{
    public LookupFilterChipsTests()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl + "/TestItem")
            .Respond("application/json", "{\"value\":[],\"@odata.count\":0}");
        // Ann and Bob; a search for "Bo" finds only Bob.
        MockHttp.When(HttpMethod.Get, BaseUrl + "/LookupPeople*").Respond(request =>
            new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(Uri.UnescapeDataString(request.RequestUri!.Query).Contains("'Bo'")
                    ? "{\"value\":[{\"ID\":\"2\",\"Name\":\"Bob\"}],\"@odata.count\":1}"
                    : "{\"value\":[{\"ID\":\"1\",\"Name\":\"Ann\"},{\"ID\":\"2\",\"Name\":\"Bob\"}],\"@odata.count\":2}",
                    System.Text.Encoding.UTF8, "application/json"),
            });
    }

    private static readonly List<ShiftEntitySelectDTO> ThreePicks =
    [
        new() { Value = "1", Text = "Ann" },
        new() { Value = "2", Text = "Bob" },
        new() { Value = "3", Text = "Cy" },
    ];

    [Fact]
    public void Grouped_lookup_shows_the_first_pick_and_plus_the_rest()
    {
        var cut = Render<LookupFilterFixture>();

        Pick(cut, "GuidType", ThreePicks);

        cut.WaitForAssertion(() =>
        {
            var chips = UiOf(cut, "GuidType").FindAll(".filter-chips-inline .filter-chip");
            Assert.Equal(["Ann", "+2"], chips.Select(x => x.TextContent.Trim()));
            Assert.Equal("auto", chips[0].GetAttribute("dir"));   // in right-to-left, a long Latin name is cut at its end
            Assert.Equal("Ann, Bob, Cy", UiOf(cut, "GuidType").Find(".filter-chips-inline").GetAttribute("title"));
        });
        Assert.Equal(["1", "2", "3"], (IEnumerable<string>)FilterOf(cut, "GuidType").Value!);
    }

    [Fact]
    public void Grouped_lookup_with_one_pick_shows_only_that_pick()
    {
        var cut = Render<LookupFilterFixture>();

        Pick(cut, "GuidType", [ThreePicks[0]]);

        cut.WaitForAssertion(() =>
            Assert.Equal(["Ann"], UiOf(cut, "GuidType").FindAll(".filter-chip").Select(x => x.TextContent.Trim())));
    }

    [Theory]
    [InlineData("GuidType")]
    [InlineData("StringType")]   // the page turned grouping off; in the filter panel the box still stays one line
    public void Clicking_first_plus_n_opens_the_lookup_list_like_a_choice_filter_and_unticking_removes_a_pick(string field)
    {
        var cut = Render<LookupFilterFixture>();
        Pick(cut, field, ThreePicks);
        cut.WaitForAssertion(() =>
            Assert.Equal(["Ann", "+2"], UiOf(cut, field).FindAll(".filter-chips-inline .filter-chip").Select(x => x.TextContent.Trim())));

        // The chips are a label for the box's search field: a click on them focuses it, as a click into the box does
        // (a browser does that for a label; bUnit doesn't, so the test focuses the field the label points to).
        var chips = UiOf(cut, field).Find(".filter-chips-inline");
        Assert.Equal("LABEL", chips.TagName);
        var input = UiOf(cut, field).Find($"input#{chips.GetAttribute("for")}");
        input.Focus();

        // The lookup's own list opens, with its title, as a choice filter's list does; no separate menu of picked chips.
        var items = cut.WaitForElements(".mud-popover-open.filter-lookup-menu .mud-list-item");
        Assert.Equal(["Ann", "Bob"], items.Select(x => x.TextContent.Trim()));
        Assert.Empty(cut.FindAll(".mud-popover-open .mud-chip"));

        items[1].Click();   // untick Bob

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(["1", "3"], (IEnumerable<string>)FilterOf(cut, field).Value!);
            Assert.Equal(["Ann", "+1"], UiOf(cut, field).FindAll(".filter-chips-inline .filter-chip").Select(x => x.TextContent.Trim()));
        });
    }

    [Theory]
    [InlineData("GuidType", "Grouped")]
    [InlineData("StringType", "Every pick")]
    public void The_lookup_list_is_compact_with_its_title_and_ticking_still_picks(string field, string label)
    {
        var cut = Render<LookupFilterFixture>();

        var autocomplete = UiOf(cut, field).FindComponent<ShiftAutocomplete<FilterPanelFixture.KeyAndNameDTO>>();
        cut.InvokeAsync(() => autocomplete.Instance.OpenDropdown(selectText: false));   // what focusing the box does

        var items = cut.WaitForElements(".mud-popover-open.filter-menu.filter-lookup-menu .mud-list-item");
        Assert.Equal(["Ann", "Bob"], items.Select(x => x.TextContent.Trim()));
        Assert.Equal(label, cut.Find(".mud-popover-open.filter-lookup-menu .filter-menu-title").TextContent.Trim());

        items[1].Click();

        cut.WaitForAssertion(() => Assert.Equal(["2"], (IEnumerable<string>)FilterOf(cut, field).Value!));
    }

    [Fact]
    public void Picks_are_kept_when_the_lookup_list_is_searched()
    {
        var cut = Render<LookupFilterFixture>();
        Pick(cut, "GuidType", ThreePicks);
        var input = UiOf(cut, "GuidType").Find($"input#{UiOf(cut, "GuidType").Find(".filter-chips-inline").GetAttribute("for")}");
        input.Focus();
        cut.WaitForElements(".mud-popover-open.filter-lookup-menu .mud-list-item");

        input.Input("Bo");

        cut.WaitForAssertion(() => Assert.Equal(["Bob"],
            cut.FindAll(".mud-popover-open.filter-lookup-menu .mud-list-item").Select(x => x.TextContent.Trim())));
        Assert.Equal(["1", "2", "3"], (IEnumerable<string>)FilterOf(cut, "GuidType").Value!);
        Assert.Equal(["Ann", "+2"], UiOf(cut, "GuidType").FindAll(".filter-chips-inline .filter-chip").Select(x => x.TextContent.Trim()));
    }

    [Fact]
    public void The_find_row_shows_a_lookups_names_once_its_box_has_loaded_them()
    {
        // As after a saved filter or a page reload: only the picks' keys are known. The lookup box loads their names
        // from its entity set, and the row shown while the panel is hidden picks them up; nothing tells it by hand.
        Services.GetRequiredService<SettingManager>().SetFilterPanelState(false);
        var cut = Render<LookupFilterFixture>();
        var list = cut.FindComponent<ShiftList<global::ShiftBlazor.Tests.Shared.DTOs.TestItem>>().Instance;

        cut.InvokeAsync(() =>
        {
            var lookup = FilterOf(cut, "GuidType");
            lookup.Operator = ODataOperator.In;
            lookup.Value = new List<string> { "1", "2" };
            list.Reload();
        });

        cut.WaitForAssertion(() => Assert.EndsWith(" Ann, Bob",
            Assert.Single(cut.FindAll(".shift-list-find-bar .filter-summary-item .filter-summary-main")).GetAttribute("title")));
    }

    /// <summary>Picks values the way the autocomplete reports them after the user ticks them in its list.</summary>
    private static void Pick(IRenderedComponent<LookupFilterFixture> cut, string field, List<ShiftEntitySelectDTO> picks)
    {
        var autocomplete = UiOf(cut, field).FindComponent<ShiftAutocomplete<FilterPanelFixture.KeyAndNameDTO>>();
        cut.InvokeAsync(() => autocomplete.Instance.SelectedValuesChanged.InvokeAsync(picks.ToList()));
        cut.Render();
    }

    private static FilterModelBase FilterOf(IRenderedComponent<LookupFilterFixture> cut, string field) =>
        cut.FindComponent<ShiftList<global::ShiftBlazor.Tests.Shared.DTOs.TestItem>>().Instance.Filters.Values
            .Single(x => x.Field == field);

    private static IRenderedComponent<FilterUIBase> UiOf(IRenderedComponent<LookupFilterFixture> cut, string field) =>
        cut.FindComponents<FilterUIBase>().Single(x => x.Instance.Filter.Field == field);
}
