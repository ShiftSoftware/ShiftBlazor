using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Filters.UI;
using ShiftSoftware.ShiftEntity.Model.Dtos;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// Lookup filters (Company, Branch...) show their picks as "first" and "+N", as in the prototype, instead of only a
/// count. The list behind it, the picking and the removing stay ShiftAutocomplete's own. A page that turned grouping
/// off keeps one chip per pick.
/// </summary>
public class LookupFilterChipsTests : ShiftBlazorTestContext
{
    public LookupFilterChipsTests()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl + "/TestItem")
            .Respond("application/json", "{\"value\":[],\"@odata.count\":0}");
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users*")
            .Respond("application/json", "{\"value\":[],\"@odata.count\":0}");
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
        Assert.Equal(["Ann", "Bob", "Cy"], listed.Select(x => x.TextContent.Trim()));

        cut.FindAll(".mud-popover-open .mud-chip-close-button")[1].Click();   // remove Bob

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(["1", "3"], (IEnumerable<string>)FilterOf(cut, "GuidType").Value!);
            Assert.Equal(["Ann", "+1"], UiOf(cut, "GuidType").FindAll(".filter-chips-inline .filter-chip").Select(x => x.TextContent.Trim()));
        });
    }

    [Fact]
    public void Lookup_with_grouping_turned_off_keeps_one_chip_per_pick()
    {
        var cut = Render<LookupFilterFixture>();

        Pick(cut, "StringType", ThreePicks);

        cut.WaitForAssertion(() =>
        {
            var ui = UiOf(cut, "StringType");
            Assert.Empty(ui.FindAll(".filter-chips-inline"));
            Assert.Equal(["Ann", "Bob", "Cy"], ui.FindAll(".mud-chip").Select(x => x.TextContent.Trim()));
        });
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
