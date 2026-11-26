using RichardSzalay.MockHttp;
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
        MockHttp.When(HttpMethod.Get, BaseUrl + "/LookupPeople*")
            .Respond("application/json", "{\"value\":[{\"ID\":\"1\",\"Name\":\"Ann\"},{\"ID\":\"2\",\"Name\":\"Bob\"}],\"@odata.count\":2}");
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

    [Fact]
    public void Clicking_the_chips_lists_every_pick_and_removing_one_updates_the_filter()
    {
        var cut = Render<LookupFilterFixture>();
        Pick(cut, "GuidType", ThreePicks);

        cut.WaitForElement(".filter-chips-inline").Click();

        var listed = cut.WaitForElements(".mud-popover-open .mud-chip");
        // The picks list that lines its × buttons up in one column (main.css .filter-picks-menu).
        Assert.NotNull(cut.Find(".mud-popover-open.filter-picks-menu .filter-picks"));
        Assert.Equal(["Ann", "Bob", "Cy"], listed.Select(x => x.TextContent.Trim()));

        cut.FindAll(".mud-popover-open .mud-chip-close-button")[1].Click();   // remove Bob

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(["1", "3"], (IEnumerable<string>)FilterOf(cut, "GuidType").Value!);
            Assert.Equal(["Ann", "+1"], UiOf(cut, "GuidType").FindAll(".filter-chips-inline .filter-chip").Select(x => x.TextContent.Trim()));
        });
    }

    [Fact]
    public void Lookup_with_grouping_turned_off_still_stays_one_line_and_each_pick_can_be_removed()
    {
        var cut = Render<LookupFilterFixture>();

        Pick(cut, "StringType", ThreePicks);

        // The page asked for one chip per pick; in the filter panel the box stays one line: "first" and "+N".
        cut.WaitForAssertion(() =>
            Assert.Equal(["Ann", "+2"], UiOf(cut, "StringType").FindAll(".filter-chips-inline .filter-chip").Select(x => x.TextContent.Trim())));

        // Removing one pick: click the chips, then that pick's x in the list.
        UiOf(cut, "StringType").Find(".filter-chips-inline").Click();
        cut.WaitForElements(".mud-popover-open .mud-chip-close-button")[1].Click();   // remove Bob

        cut.WaitForAssertion(() => Assert.Equal(["1", "3"], (IEnumerable<string>)FilterOf(cut, "StringType").Value!));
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
