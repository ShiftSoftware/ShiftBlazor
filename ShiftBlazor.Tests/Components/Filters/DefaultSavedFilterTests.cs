using System.Net;
using System.Text;
using AngleSharp.Dom;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Services;
using static ShiftSoftware.ShiftBlazor.Filters.FilterPanel;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// The default saved filter (prototype: "Default on page load"): one per list, chosen with the radio in the Saved menu,
/// applied when the list opens, before its first load.
/// </summary>
public class DefaultSavedFilterTests : ShiftBlazorTestContext
{
    private const string ListId = "TestItem_TestItem";
    private readonly List<string> requests = [];

    public DefaultSavedFilterTests()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl + "/TestItem").Respond(request =>
        {
            lock (requests)
                requests.Add(Uri.UnescapeDataString(request.RequestUri!.Query));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"value\":[],\"@odata.count\":0}", Encoding.UTF8, "application/json"),
            };
        });
        MockHttp.When(HttpMethod.Get, BaseUrl + "/LookupPeople*")
            .Respond("application/json", "{\"value\":[],\"@odata.count\":0}");
    }

    private SettingManager Settings => Services.GetRequiredService<SettingManager>();

    private List<string> Requests { get { lock (requests) return [.. requests]; } }

    private static SavedFilter Saved(string name, string value) =>
        new(name, Color.Primary, [new BasicFilter("StringType", ODataOperator.Contains, value)]);

    [Fact]
    public void The_default_is_in_the_very_first_load_and_the_list_loads_only_once()
    {
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc"), Saved("Theirs", "xyz")]);
        Settings.SetDefaultSavedFilter(ListId, "Mine");

        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;

        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        cut.WaitForAssertion(() => Assert.Contains("on", Chip(cut, "Mine").ClassList));
        Thread.Sleep(400);   // longer than the list's own debounce: a second load would have gone out by now
        var only = Assert.Single(Requests);
        Assert.Contains("contains(StringType,'abc')", only);
        Assert.Equal("abc", list.Filters.Values.Single(x => x.Field == "StringType").Value);
    }

    [Fact]
    public void A_default_on_a_page_filter_named_ID_goes_to_that_filter_not_the_lists_own_ID_box()
    {
        // As on a list with ShiftTagFilter: the tags filter's field is "ID" (Tags/ID), the same name as the ID filter
        // the list adds by itself. That one is dropped once the page's filters are drawn, but the default is applied
        // before that, and the picks must not land in the list's own ID text box.
        Settings.SetSavedFilters(ListId, [new SavedFilter("Tagged", Color.Primary, [new BasicFilter("ID", ODataOperator.In, "[\"1\"]")])]);
        Settings.SetDefaultSavedFilter(ListId, "Tagged");
        // In a browser the list's first script call takes a moment, and only after it does the list drop its own ID
        // filter. Here script calls finish at once, which hid the problem: hold this one until the end.
        var sticky = JSInterop.SetupVoid("fixStickyColumn", _ => true);

        var cut = Render<IdFieldClashFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;

        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        Thread.Sleep(400);   // longer than the list's own debounce: a second load would have gone out by now
        var only = Assert.Single(Requests);
        Assert.Contains("Tags/any(", only);
        Assert.Contains("in ('1')", only);
        cut.Render();
        Assert.Contains("on", cut.FindAll(".filter-saved-row > .filter-saved-item .filter-saved-chip").Single().ClassList);
        var withValue = Assert.Single(list.Filters.Values, x => x.Value != null);
        Assert.Equal(["1"], Assert.IsAssignableFrom<IEnumerable<string>>(withValue.Value));

        // Once the call is done the list drops its own ID filter, as usual; the picks stay where they are.
        cut.InvokeAsync(() => sticky.SetVoidResult());
        cut.WaitForAssertion(() => Assert.Single(list.Filters.Values, x => x.Field == "ID"));
        Assert.Same(withValue, list.Filters.Values.Single(x => x.Field == "ID"));
    }

    [Fact]
    public void A_default_on_the_lists_own_ID_box_is_in_the_only_load()
    {
        // A list with no filters of its own: only the ID box the list adds. The default goes there, and the list's
        // first load waits for it.
        Settings.SetSavedFilters(ListId, [new SavedFilter("One row", Color.Primary, [new BasicFilter("ID", ODataOperator.Equal, "7")])]);
        Settings.SetDefaultSavedFilter(ListId, "One row");

        var cut = Render<IdOnlyListFixture>();

        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        Thread.Sleep(400);   // longer than the list's own debounce: a second load would have gone out by now
        var only = Assert.Single(Requests);
        Assert.Contains("ID eq '7'", only);
    }

    [Fact]
    public void Released_after_the_first_load_has_read_the_filters_the_list_loads_again()
    {
        // In a slow browser the first load can stop waiting (it waits 300 ms at most) before the default is in. Then it
        // went out without the default and the list stayed unfiltered.
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        Thread.Sleep(300);
        var loads = Requests.Count;

        cut.InvokeAsync(() => ((IHeldFirstLoad)list).ReleaseFirstLoad());

        cut.WaitForAssertion(() => Assert.Equal(loads + 1, Requests.Count));
    }

    [Fact]
    public void Without_a_default_nothing_is_applied()
    {
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc")]);

        var cut = Render<FilterPanelFixture>();

        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        Assert.DoesNotContain("abc", Requests[0]);
        Assert.DoesNotContain("default", Chip(cut, "Mine").ClassList);
    }

    [Fact]
    public void A_default_whose_saved_filter_is_gone_is_ignored()
    {
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc")]);
        Settings.SetDefaultSavedFilter(ListId, "Deleted long ago");

        var cut = Render<FilterPanelFixture>();

        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        Assert.DoesNotContain("abc", Requests[0]);
    }

    [Fact]
    public void The_default_keeps_the_pages_hidden_filter()
    {
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc")]);
        Settings.SetDefaultSavedFilter(ListId, "Mine");

        Render<HiddenFilterFixture>();

        cut_WaitFirst();
        Assert.Contains("abc", Requests[0]);
        Assert.Contains("'42'", Requests[0]);
    }

    private void cut_WaitFirst()
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (Requests.Count == 0 && DateTime.UtcNow < deadline)
            Thread.Sleep(20);
        Assert.NotEmpty(Requests);
    }

    [Fact]
    public void A_list_inside_a_form_does_not_apply_the_default()
    {
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc")]);
        Settings.SetDefaultSavedFilter(ListId, "Mine");

        var cut = Render<EmbeddedListFixture>();

        Assert.True(cut.FindComponent<ShiftList<TestItem>>().Instance.IsEmbed);
        cut_WaitFirst();
        Thread.Sleep(300);
        Assert.All(Requests, x => Assert.DoesNotContain("abc", x));
    }

    [Fact]
    public void A_list_inside_a_form_neither_offers_nor_shows_the_default()
    {
        // Its saved filters are the page list's (kept under the same name), so a default picked here would become the
        // page's default.
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc"), Saved("Theirs", "xyz")]);
        Settings.SetDefaultSavedFilter(ListId, "Mine");

        var cut = Render<EmbeddedListFixture>();
        cut_WaitFirst();
        OpenMenu(cut);

        Assert.Empty(cut.FindAll(".mud-popover-open .filter-saved-default"));
        Assert.Equal(["Saved filters"], cut.FindAll(".mud-popover-open .filter-saved-colhead span").Select(x => x.TextContent.Trim()));
        Assert.Empty(cut.FindAll(".mud-popover-open .filter-saved-menu-sub"));
        Assert.Empty(cut.FindAll(".mud-popover-open .filter-saved-menu-row.default"));
        Assert.DoesNotContain("default", Chip(cut, "Mine").ClassList);
        Assert.Equal("Mine", Settings.GetDefaultSavedFilter(ListId));   // the page's own default is left as it is
    }

    [Fact]
    public async Task A_list_in_a_pop_up_neither_applies_nor_offers_the_default()
    {
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc")]);
        Settings.SetDefaultSavedFilter(ListId, "Mine");

        var host = Render<IncludeMudProviders>();
        await host.InvokeAsync(() => Services.GetRequiredService<IDialogService>().ShowAsync<DialogListFixture>(""));

        Assert.NotNull(host.FindComponent<ShiftSoftware.ShiftBlazor.Filters.FilterPanel>().Instance);
        cut_WaitFirst();
        Thread.Sleep(300);
        Assert.All(Requests, x => Assert.DoesNotContain("abc", x));

        OpenMenu(host);
        Assert.NotEmpty(host.FindAll(".mud-popover-open .filter-saved-menu-row"));
        Assert.Empty(host.FindAll(".mud-popover-open .filter-saved-default"));
        Assert.Equal("Mine", Settings.GetDefaultSavedFilter(ListId));
    }

    [Fact]
    public void The_radio_makes_a_saved_filter_the_default_applies_it_and_a_second_click_removes_only_the_default()
    {
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc"), Saved("Theirs", "xyz")]);
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        OpenMenu(cut);
        Assert.Equal(["Saved filters", "Default on page load"], cut.FindAll(".mud-popover-open .filter-saved-colhead span").Select(x => x.TextContent.Trim()));

        cut.InvokeAsync(() => Radio(cut, "Theirs").Click());
        cut.Render();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("Theirs", Settings.GetDefaultSavedFilter(ListId));
            Assert.Equal("xyz", list.Filters.Values.Single(x => x.Field == "StringType").Value);   // applied at once
            Assert.Contains("contains(StringType,'xyz')", Requests[^1]);
            Assert.Equal("true", Radio(cut, "Theirs").GetAttribute("aria-checked"));
            Assert.Equal("false", Radio(cut, "Mine").GetAttribute("aria-checked"));
            Assert.Equal("Default", MenuRow(cut, "Theirs").QuerySelector(".filter-saved-menu-sub")!.TextContent.Trim());
            Assert.Contains("default", Chip(cut, "Theirs").ClassList);
        });
        Assert.NotEmpty(cut.FindAll(".mud-popover-open.filter-saved-main-menu"));   // the menu stays open

        var loads = Requests.Count;
        cut.InvokeAsync(() => Radio(cut, "Theirs").Click());
        cut.Render();

        cut.WaitForAssertion(() => Assert.Null(Settings.GetDefaultSavedFilter(ListId)));
        Assert.Equal("xyz", list.Filters.Values.Single(x => x.Field == "StringType").Value);   // filters left as they are
        Thread.Sleep(300);
        Assert.Equal(loads, Requests.Count);
        Assert.DoesNotContain("default", Chip(cut, "Theirs").ClassList);
    }

    [Fact]
    public void Only_one_default_at_a_time()
    {
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc"), Saved("Theirs", "xyz")]);
        Settings.SetDefaultSavedFilter(ListId, "Mine");
        var cut = Render<FilterPanelFixture>();
        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        OpenMenu(cut);

        cut.InvokeAsync(() => Radio(cut, "Theirs").Click());
        cut.Render();

        cut.WaitForAssertion(() => Assert.Equal("Theirs", Settings.GetDefaultSavedFilter(ListId)));
        Assert.Equal(["Theirs"], cut.FindAll(".mud-popover-open .filter-saved-default[aria-checked='true']")
            .Select(x => x.Closest(".filter-saved-menu-row")!.QuerySelector(".filter-saved-menu-name")!.TextContent.Trim()));
    }

    [Fact]
    public void Two_names_that_differ_only_in_case_never_both_show_as_the_default()
    {
        // Only hand-edited settings can hold these two (saving under the same name in other letters replaces).
        Settings.SetSavedFilters(ListId, [Saved("MINE", "xyz"), Saved("Mine", "abc")]);
        Settings.SetDefaultSavedFilter(ListId, "Mine");
        var cut = Render<FilterPanelFixture>();
        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        OpenMenu(cut);

        Assert.Equal(["Mine"], cut.FindAll(".mud-popover-open .filter-saved-default[aria-checked='true']")
            .Select(x => x.Closest(".filter-saved-menu-row")!.QuerySelector(".filter-saved-menu-name")!.TextContent.Trim()));
        Assert.Contains("default", Chip(cut, "Mine").ClassList);
        Assert.DoesNotContain("default", Chip(cut, "MINE").ClassList);
        Assert.Contains("contains(StringType,'abc')", Requests[0]);
    }

    [Fact]
    public void Deleting_the_default_removes_the_default()
    {
        Settings.SetSavedFilters(ListId, [Saved("Mine", "abc"), Saved("Theirs", "xyz")]);
        Settings.SetDefaultSavedFilter(ListId, "Mine");
        var cut = Render<FilterPanelFixture>();
        cut.WaitForAssertion(() => Assert.NotEmpty(Requests));
        OpenMenu(cut);

        cut.InvokeAsync(() => MenuRow(cut, "Mine").QuerySelector(".filter-saved-remove")!.Click());
        cut.Render();

        cut.WaitForAssertion(() => Assert.Null(Settings.GetDefaultSavedFilter(ListId)));
        Assert.Equal(["Theirs"], Settings.GetSavedFilters(ListId)!.Select(x => x.Name));
    }

    [Fact]
    public void Old_settings_without_any_default_read_as_none()
    {
        // What the browser holds from before defaults existed: no "DefaultSavedFilters" at all.
        var old = System.Text.Json.JsonSerializer.Deserialize<AppSetting>("{\"SavedFilters\":{\"TestItem_TestItem\":[]}}")!;

        Assert.Null(old.DefaultSavedFilters);
        Assert.Null(old.DefaultSavedFilters?.GetValueOrDefault(ListId));
    }

    // ---- helpers ----

    private static void OpenMenu<TFixture>(IRenderedComponent<TFixture> cut) where TFixture : Microsoft.AspNetCore.Components.IComponent
    {
        cut.InvokeAsync(() => cut.Find("button.filter-saved-btn").Click());
        cut.Render();
        cut.WaitForElement(".mud-popover-open.filter-saved-main-menu");
    }

    private static IElement MenuRow(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.FindAll(".mud-popover-open .filter-saved-menu-row").Single(x => x.QuerySelector(".filter-saved-menu-name")!.TextContent.Trim() == name);

    private static IElement Radio(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        MenuRow(cut, name).QuerySelector(".filter-saved-default")!;

    private static IElement Chip<TFixture>(IRenderedComponent<TFixture> cut, string name) where TFixture : Microsoft.AspNetCore.Components.IComponent =>
        cut.FindAll(".filter-saved-row > .filter-saved-item .filter-saved-chip").Single(x => x.QuerySelector(".filter-saved-name")!.TextContent.Trim() == name);
}
