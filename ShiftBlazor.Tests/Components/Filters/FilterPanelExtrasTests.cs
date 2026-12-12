using System.Net;
using System.Text;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Filters.UI;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// The smaller prototype details around the fields: tooltip placement, the list title, the remove button and the
/// loading bar. Each must keep what the panel did before (removing, picking, reloading) working the same way.
/// </summary>
public class FilterPanelExtrasTests : ShiftBlazorTestContext
{
    private readonly TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool holdRequests;

    public FilterPanelExtrasTests()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl + "/TestItem").Respond(async _ =>
        {
            if (holdRequests)
                await gate.Task;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"value\":[],\"@odata.count\":0}", Encoding.UTF8, "application/json"),
            };
        });
    }

    [Fact]
    public void Operator_tooltips_open_above_so_they_never_cover_the_menu()
    {
        var cut = Render<FilterPanelFixture>();

        var tooltips = cut.FindComponents<FilterOperatorPicker>().SelectMany(x => x.FindComponents<MudTooltip>()).ToList();
        Assert.NotEmpty(tooltips);
        Assert.All(tooltips, x => Assert.Equal(Placement.Top, x.Instance.Placement));
    }

    [Fact]
    public void Save_filter_is_at_the_start_of_the_bottom_row_and_reset_and_filter_at_the_end()
    {
        var cut = Render<FilterPanelFixture>();

        var buttons = cut.FindAll(".filter-panel-actions .mud-button-root").Select(x => x.TextContent.Trim()).ToList();
        Assert.Equal(["Saved", "Reset", "Filter"], buttons);
        // Saving and the saved filters share the start; Reset and Filter are a group of their own at the end.
        var row = cut.Find(".filter-panel-actions").Children.Select(x => x.ClassList.Contains("filter-saved-row") ? "saved" : x.ClassList.Contains("filter-panel-actions-end") ? "end" : x.ClassList.Contains("filter-saved-menu-anchor") ? "Saved menu" : x.ClassList.Contains("mud-overlay") ? null : x.TextContent.Trim()).ToList();
        Assert.Equal(["Saved menu", "saved", "end"], row.Where(x => x != null));
        Assert.Equal(["Reset", "Filter"], cut.FindAll(".filter-panel-actions-end .mud-button-root").Select(x => x.TextContent.Trim()));
    }

    [Fact]
    public async Task Choice_list_shows_its_title_and_still_offers_every_choice()
    {
        var cut = Render<FilterPanelFixture>();
        var select = UiOf(cut, "EnumType").FindComponent<MudSelect<object>>();

        await cut.InvokeAsync(select.Instance.OpenMenu);

        cut.WaitForAssertion(() =>
        {
            var title = cut.Find(".mud-popover-open .filter-menu-title");
            Assert.Equal("Choice", title.TextContent.Trim());
            Assert.Equal(Enum.GetNames<TestItemEnum>().Length, cut.FindAll(".mud-popover-open .mud-list-item").Count);
        });
    }

    [Fact]
    public async Task Yes_or_no_list_opens_under_the_box_from_its_start_edge()
    {
        var cut = Render<FilterPanelFixture>();
        var select = UiOf(cut, "BoolType").FindComponent<MudSelectExtended<bool?>>();

        await cut.InvokeAsync(select.Instance.OpenMenu);

        // It used to be anchored at the box's middle, so the list started there and ran off the right of the screen.
        cut.WaitForAssertion(() =>
        {
            var list = cut.Find(".mud-popover-open.filter-menu");
            Assert.Contains("mud-popover-anchor-bottom-left", list.ClassList);
            Assert.Contains("mud-popover-top-left", list.ClassList);
            Assert.Equal(2, list.QuerySelectorAll(".mud-list-item").Length);   // still Yes and No
        });
    }

    [Fact]
    public void Removable_filter_gets_the_compact_remove_button_and_it_still_removes_the_filter()
    {
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        Assert.Empty(cut.FindAll("button.filter-remove"));   // filters declared in the page are never removable

        // A filter added at run time (not declared in the page) is the removable kind.
        var extra = FilterModelBase.CreateFilter(nameof(TestItem.StringType), typeof(string));
        cut.InvokeAsync(() => list.Filters.Add(extra.Id, extra));
        cut.Render();

        var remove = cut.WaitForElement("button.filter-remove");
        Assert.Equal($"Remove {nameof(TestItem.StringType)}", remove.GetAttribute("aria-label"));

        remove.Click();

        cut.WaitForAssertion(() => Assert.False(list.Filters.ContainsKey(extra.Id)));
    }

    [Fact]
    public void Loading_bar_shows_only_while_the_list_reloads()
    {
        var cut = Render<FilterPanelFixture>();
        Assert.Empty(cut.FindAll(".filter-panel-progress"));

        holdRequests = true;
        // Reload the list the way the panel does after a change. (The panel's own <form> sits inside ShiftList's
        // MudForm; the test's HTML parser drops a nested form, so its Filter button can't be submitted here.)
        var panel = cut.FindComponent<global::ShiftSoftware.ShiftBlazor.Filters.FilterPanel>();
        cut.InvokeAsync(() => panel.Instance.ClearFilter(Guid.NewGuid(), immediate: true));
        panel.Render();   // a click redraws the panel after its handler; a direct call does not

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".filter-panel-progress")));

        gate.SetResult();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".filter-panel-progress")));
    }

    [Fact]
    public void Date_calendar_is_two_compact_months_centered_under_the_box_and_still_picks_a_range()
    {
        var cut = Render<FilterPanelFixture>();
        var date = UiOf(cut, "DateTimeType");

        date.FindAll("input")[0].Focus();   // the start box: the calendar opens, as it always did

        var calendar = cut.WaitForElement(".mud-popover-open.filter-date-picker");
        Assert.Contains("mud-popover-anchor-bottom-center", calendar.ClassList);
        Assert.Contains("mud-popover-top-center", calendar.ClassList);
        Assert.Equal(2, calendar.QuerySelectorAll(".mud-picker-calendar-container").Length);   // still two months
        Assert.Empty(calendar.QuerySelectorAll(".mud-picker-toolbar"));                        // no year banner

        var days = calendar.QuerySelectorAll(".mud-picker-calendar-container:first-child button.mud-day:not(.mud-hidden)").ToList();
        cut.InvokeAsync(() => days[9].Click());
        cut.InvokeAsync(() => cut.FindAll(".mud-popover-open.filter-date-picker .mud-picker-calendar-container:first-child button.mud-day:not(.mud-hidden)")[14].Click());

        cut.WaitForAssertion(() =>
        {
            var range = Assert.IsType<DateRange>(date.Instance.Filter.Value);
            Assert.NotNull(range.Start);
            Assert.NotNull(range.End);
            Assert.True(range.End > range.Start);
        });
    }

    [Fact]
    public void Opening_the_date_calendar_keeps_it_on_screen()
    {
        var script = JSInterop.SetupModule(x => x.Arguments.Count > 0 && x.Arguments[0] is string path && path.Contains("filterPanel.js"));
        var cut = Render<FilterPanelFixture>();

        UiOf(cut, "DateTimeType").FindAll("input")[0].Focus();

        cut.WaitForAssertion(() => Assert.Equal(".mud-popover-open.filter-date-picker",
            Assert.Single(script.Invocations["keepOnScreen"]).Arguments[0]));
    }

    [Fact]
    public void The_date_presets_are_still_behind_the_filter_icon_and_fill_the_dates()
    {
        var cut = Render<FilterPanelFixture>();
        var date = UiOf(cut, "DateTimeType");

        cut.InvokeAsync(() => date.Find(".mud-input-adornment-end button").Click());

        // Listed as before: all but Range, which is what the two date boxes are.
        Assert.Equal(
            Enum.GetValues<ShiftSoftware.ShiftBlazor.Filters.DateFilterOperator>().Where(x => x.ToString() != "Range"),
            cut.FindComponents<MudSelectItem<ShiftSoftware.ShiftBlazor.Filters.DateFilterOperator>>().Select(x => x.Instance.Value));

        cut.InvokeAsync(() => cut.Find(".mud-popover-open .mud-select .mud-input-control").MouseDown());
        var next7 = cut.FindComponents<MudSelectItem<ShiftSoftware.ShiftBlazor.Filters.DateFilterOperator>>()
            .Where(x => x.Instance.Value == ShiftSoftware.ShiftBlazor.Filters.DateFilterOperator.Next7Days)
            .SelectMany(x => x.FindAll(".mud-list-item, [role=option]")).Last();
        cut.InvokeAsync(() => next7.Click());
        cut.InvokeAsync(() => cut.FindAll(".mud-popover-open button").Single(x => x.TextContent.Trim() == "OK").Click());

        cut.WaitForAssertion(() =>
        {
            var range = Assert.IsType<DateRange>(date.Instance.Filter.Value);
            Assert.Equal(DateTime.Today.AddDays(1), range.Start!.Value.Date);
            Assert.Equal(DateTime.Today.AddDays(7), range.End!.Value.Date);
        });
    }

    private static IRenderedComponent<FilterUIBase> UiOf(IRenderedComponent<FilterPanelFixture> cut, string field) =>
        cut.FindComponents<FilterUIBase>().Single(x => x.Instance.Filter.Field == field);
}
