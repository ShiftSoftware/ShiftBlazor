using System.Net;
using System.Text;
using AngleSharp.Dom;
using Microsoft.JSInterop;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using static ShiftBlazor.Tests.Shared.DTOs.TestItem;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Services;
using Microsoft.Extensions.DependencyInjection;
using ShiftSoftware.ShiftBlazor.Enums;
using static ShiftSoftware.ShiftBlazor.Filters.FilterPanel;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// What saved filters do: saving the panel's filters under a name, showing the pinned ones as chips, putting a saved
/// filter's values back in the panel, pinning, deleting, and keeping them in the browser's settings. Saving, pinning and
/// deleting are in the Saved menu, as in the prototype.
/// </summary>
public class SavedFilterTests : ShiftBlazorTestContext
{
    private const string ListId = "TestItem_TestItem";   // ShiftList.GetIdentifier(): EntitySet + "_" + DTO name
    private int listRequests;

    public SavedFilterTests()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl + "/TestItem").Respond(_ =>
        {
            Interlocked.Increment(ref listRequests);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"value\":[],\"@odata.count\":0}", Encoding.UTF8, "application/json"),
            };
        });
    }

    private SettingManager Settings => Services.GetRequiredService<SettingManager>();

    private void Seed(params SavedFilter[] saved) => Settings.SetSavedFilters(ListId, [.. saved]);

    private static SavedFilter Saved(string name, params BasicFilter[] filters) => new(name, Color.Primary, [.. filters]);

    [Fact]
    public void Saved_filters_show_as_chips_in_their_saved_order()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")), Saved("Theirs", new BasicFilter("StringType", ODataOperator.Contains, "x")));

        var cut = Render<FilterPanelFixture>();

        Assert.Equal(["Mine", "Theirs"], ChipNames(cut));
    }

    [Fact]
    public void Clicking_a_saved_filter_puts_its_values_back_and_clears_the_others_and_reloads()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")));
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        var number = list.Filters.Values.Single(x => x.Field == "IntType");
        cut.InvokeAsync(() => number.Value = 5);
        cut.WaitForAssertion(() => Assert.True(listRequests > 0));
        var before = listRequests;

        ApplyChip(cut, "Mine");

        cut.WaitForAssertion(() =>
        {
            var text = list.Filters.Values.Single(x => x.Field == "StringType");
            Assert.Equal(ODataOperator.Contains, text.Operator);
            Assert.Equal("abc", text.Value);
            Assert.Null(number.Value);
            Assert.True(listRequests > before);
        });
    }

    [Fact]
    public void Deleting_a_saved_filter_removes_its_chip_and_forgets_it()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")), Saved("Theirs", new BasicFilter("StringType", ODataOperator.Contains, "x")));
        var cut = Render<FilterPanelFixture>();

        DeleteChip(cut, "Mine");

        cut.WaitForAssertion(() => Assert.Equal(["Theirs"], ChipNames(cut)));
        Assert.Equal(["Theirs"], Settings.GetSavedFilters(ListId)!.Select(x => x.Name));
    }

    [Fact]
    public void Saving_with_no_filter_set_is_greyed_out_and_saves_nothing()
    {
        var cut = Render<FilterPanelFixture>();
        ClearNumber(cut);   // the non-nullable Number filter starts at 0, which counts as set (known old bug)

        OpenMenu(cut);
        var save = SaveCurrentItem(cut);
        Assert.True(save.HasAttribute("disabled"));
        Assert.Equal("none active", save.QuerySelector(".filter-saved-menu-hint")!.TextContent.Trim());
        cut.InvokeAsync(() => save.Click());

        Assert.Empty(cut.FindAll(".filter-saved-new"));
        Assert.Null(Settings.GetSavedFilters(ListId));
        Assert.Empty(ChipNames(cut));
    }

    [Fact]
    public void Saving_puts_the_new_filter_first_and_a_same_name_replaces_the_old_one()
    {
        Seed(Saved("Old", new BasicFilter("StringType", ODataOperator.Contains, "x")), Saved("mine", new BasicFilter("StringType", ODataOperator.Contains, "y")) with { Color = Color.Error });
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.InvokeAsync(() => list.Filters.Values.Single(x => x.Field == "StringType").Value = "abc");

        SaveCurrent(cut, "Mine");

        cut.WaitForAssertion(() => Assert.Equal(["Mine", "Old"], ChipNames(cut)));
        Assert.Empty(cut.FindAll(".mud-popover-open.filter-saved-main-menu"));   // saving closes the menu
        var saved = Settings.GetSavedFilters(ListId)!;
        Assert.Equal(["Mine", "Old"], saved.Select(x => x.Name));
        Assert.Equal(Color.Error, saved[0].Color);   // the one it replaced keeps its colour
        Assert.False(saved[0].Unpinned);
        // Every field with a value is saved with its operator (the empty Number box is saved as 0: a known old bug,
        // a non-nullable number filter starts at 0).
        Assert.Contains(new BasicFilter("StringType", ODataOperator.Equal, "abc"), saved[0].Filters);
    }

    [Fact]
    public void Chips_only_apply_and_deleting_is_in_the_menu()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")));
        var cut = Render<FilterPanelFixture>();

        Assert.Equal(["BUTTON"], Chip(cut, "Mine").Children.Select(x => x.TagName));
        Assert.Contains("filter-saved-apply", Chip(cut, "Mine").Children[0].ClassList);
    }

    [Fact]
    public void Saving_without_a_name_uses_the_first_free_my_filter_n_and_never_replaces_one_already_called_that()
    {
        // Two saved already, but "My filter 2" is free: counting on from how many there are gave "My filter 3".
        Seed(Saved("My filter 1", new BasicFilter("StringType", ODataOperator.Contains, "x")), Saved("Work", new BasicFilter("StringType", ODataOperator.Contains, "w")));
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.InvokeAsync(() => list.Filters.Values.Single(x => x.Field == "StringType").Value = "abc");

        SaveCurrent(cut, "  ");

        cut.WaitForAssertion(() => Assert.Equal(["My filter 2", "My filter 1", "Work"], Settings.GetSavedFilters(ListId)!.Select(x => x.Name)));
    }

    [Fact]
    public void New_saved_filters_take_the_next_colour_in_turn()
    {
        Seed(Saved("A", new BasicFilter("StringType", ODataOperator.Contains, "x")) with { Color = Color.Primary },
             Saved("B", new BasicFilter("StringType", ODataOperator.Contains, "y")) with { Color = Color.Secondary });
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.InvokeAsync(() => list.Filters.Values.Single(x => x.Field == "StringType").Value = "abc");

        SaveCurrent(cut, "C");

        cut.WaitForAssertion(() => Assert.Equal(Color.Tertiary, Settings.GetSavedFilters(ListId)![0].Color));   // 3rd colour for the 3rd
    }

    [Fact]
    public void After_a_delete_a_new_saved_filter_takes_the_free_colour_not_one_in_use()
    {
        // B (the 2nd colour) was deleted: two are left, so "in turn" gave the 3rd colour, which C already has.
        Seed(Saved("A", new BasicFilter("StringType", ODataOperator.Contains, "x")) with { Color = Color.Primary },
             Saved("C", new BasicFilter("StringType", ODataOperator.Contains, "z")) with { Color = Color.Tertiary });
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.InvokeAsync(() => list.Filters.Values.Single(x => x.Field == "StringType").Value = "abc");

        SaveCurrent(cut, "D");

        cut.WaitForAssertion(() => Assert.Equal(Color.Secondary, Settings.GetSavedFilters(ListId)![0].Color));
    }

    [Fact]
    public void The_menu_lists_pinned_then_others_and_unpinning_takes_a_chip_out_of_the_row_but_keeps_it()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")), Saved("Theirs", new BasicFilter("StringType", ODataOperator.Contains, "x")));
        var cut = Render<FilterPanelFixture>();

        OpenMenu(cut);
        Assert.Equal(["Pinned"], MenuHeadings(cut));
        cut.InvokeAsync(() => MenuRow(cut, "Theirs").QuerySelector(".filter-saved-pin")!.Click());
        cut.Render();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(["Mine"], ChipNames(cut));
            Assert.Equal(["Pinned", "Others"], MenuHeadings(cut));
            Assert.Equal(["Mine", "Theirs"], MenuNames(cut));
        });
        var saved = Settings.GetSavedFilters(ListId)!;
        Assert.Equal([false, true], saved.Select(x => x.Unpinned));
        Assert.Equal(["Mine", "Theirs"], saved.Select(x => x.Name));   // same order, nothing lost

        cut.InvokeAsync(() => MenuRow(cut, "Theirs").QuerySelector(".filter-saved-pin")!.Click());
        cut.Render();
        cut.WaitForAssertion(() => Assert.Equal(["Mine", "Theirs"], ChipNames(cut)));
    }

    [Fact]
    public void After_pin_or_delete_the_cursor_goes_back_into_the_menu_so_escape_still_closes_it()
    {
        var script = JSInterop.SetupModule(x => x.Arguments.Count > 0 && x.Arguments[0] is string path && path.StartsWith(ScriptPath));
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")), Saved("Theirs", new BasicFilter("StringType", ODataOperator.Contains, "x")));
        var cut = Render<FilterPanelFixture>();
        OpenMenu(cut);

        cut.InvokeAsync(() => MenuRow(cut, "Theirs").QuerySelector(".filter-saved-pin")!.Click());
        cut.Render();

        // Back to that row's pin (its place in the saved list, which pinning doesn't change); on touch screens too.
        cut.WaitForAssertion(() => Assert.Contains(script.Invocations["focusWhenShown"], x =>
            (string)x.Arguments[0]! == ".mud-popover-open.filter-saved-main-menu .filter-saved-menu-row[data-i=\"1\"] .filter-saved-pin" && (bool)x.Arguments[1]!));
        Assert.Equal("1", MenuRow(cut, "Theirs").GetAttribute("data-i"));

        cut.InvokeAsync(() => MenuRow(cut, "Mine").QuerySelector(".filter-saved-remove")!.Click());
        cut.Render();
        cut.WaitForAssertion(() => Assert.Equal(".mud-popover-open.filter-saved-main-menu .filter-saved-search input",
            (string)script.Invocations["focusWhenShown"].Last().Arguments[0]!));

        // Escape anywhere in the menu (it takes the focus when an empty spot is clicked) closes it.
        Assert.Equal("-1", cut.Find(".mud-popover-open .filter-saved-dialog").GetAttribute("tabindex"));
        cut.InvokeAsync(() => cut.Find(".mud-popover-open .filter-saved-dialog").KeyDown("Escape"));
        cut.Render();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".mud-popover-open.filter-saved-main-menu")));

        // The cursor, left on the page itself, goes back to the Saved button.
        cut.WaitForAssertion(() =>
        {
            var back = Assert.Single(script.Invocations["refocusIfLost"]);
            Assert.Equal("button.filter-saved-btn", back.Arguments[1]);
        });
    }

    [Fact]
    public void Escape_on_the_saved_button_closes_the_menu_where_the_cursor_stays_on_the_button()
    {
        // Without the script, or on a touch screen, the cursor isn't moved into the menu.
        var cut = Render<FilterPanelFixture>();
        OpenMenu(cut);

        cut.InvokeAsync(() => cut.Find("button.filter-saved-btn").KeyDown("Escape"));
        cut.Render();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".mud-popover-open.filter-saved-main-menu")));
    }

    [Fact]
    public void Opening_the_menu_puts_the_cursor_in_search_except_on_touch_screens()
    {
        var script = JSInterop.SetupModule(x => x.Arguments.Count > 0 && x.Arguments[0] is string path && path.StartsWith(ScriptPath));
        var cut = Render<FilterPanelFixture>();

        OpenMenu(cut);

        cut.WaitForAssertion(() =>
        {
            var focus = Assert.Single(script.Invocations["focusWhenShown"]);
            Assert.Equal(".mud-popover-open.filter-saved-main-menu .filter-saved-search input", focus.Arguments[0]);
            Assert.Equal(false, focus.Arguments[1]);   // "not on touch screens"
        });
    }

    [Fact]
    public void After_the_list_loads_with_a_saved_filter_its_chip_is_on_and_the_others_are_not()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")), Saved("Theirs", new BasicFilter("StringType", ODataOperator.Contains, "x")));
        var cut = Render<FilterPanelFixture>();
        cut.WaitForAssertion(() => Assert.True(listRequests > 0));
        Assert.Empty(cut.FindAll(".filter-saved-chip.on"));

        ApplyChip(cut, "Mine");

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("on", Chip(cut, "Mine").ClassList);
            Assert.Equal("true", Chip(cut, "Mine").QuerySelector(".filter-saved-apply")!.GetAttribute("aria-pressed"));
            Assert.DoesNotContain("on", Chip(cut, "Theirs").ClassList);
        });
    }

    [Fact]
    public void Clicking_the_saved_filter_that_is_on_clears_the_filters_and_reloads()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")));
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        var text = list.Filters.Values.Single(x => x.Field == "StringType");
        ApplyChip(cut, "Mine");
        cut.WaitForAssertion(() => Assert.Contains("on", Chip(cut, "Mine").ClassList));
        var before = listRequests;

        ApplyChip(cut, "Mine");

        cut.WaitForAssertion(() =>
        {
            Assert.Null(text.Value);
            Assert.Equal(text.OriginalState.Operator, text.Operator);   // cleared as Reset does, operator included
            Assert.True(listRequests > before);
            Assert.DoesNotContain("on", Chip(cut, "Mine").ClassList);
        });
        Assert.Equal(["Mine"], Settings.GetSavedFilters(ListId)!.Select(x => x.Name));   // the saved filter itself stays
    }

    [Fact]
    public void A_saved_filter_is_on_whatever_order_its_picks_were_made_in()
    {
        Seed(Saved("Two picks", new BasicFilter("EnumType", ODataOperator.In, "[\"enum3\",\"enum1\"]")));
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        ClearNumber(cut);
        var choice = list.Filters.Values.Single(x => x.Field == "EnumType");

        cut.InvokeAsync(() =>
        {
            choice.Operator = ODataOperator.In;
            choice.Value = new List<object> { TestItemEnum.enum1, TestItemEnum.enum3 };
            list.Reload();
        });

        cut.WaitForAssertion(() => Assert.Contains("on", Chip(cut, "Two picks").ClassList));
    }

    [Fact]
    public void One_more_filter_than_the_saved_one_means_it_is_not_on()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")));
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        ApplyChip(cut, "Mine");
        cut.WaitForAssertion(() => Assert.Contains("on", Chip(cut, "Mine").ClassList));

        cut.InvokeAsync(() =>
        {
            list.Filters.Values.Single(x => x.Field == "BoolType").Value = true;
            list.Reload();
        });

        cut.WaitForAssertion(() => Assert.DoesNotContain("on", Chip(cut, "Mine").ClassList));
    }

    [Fact]
    public void When_the_saved_filter_that_is_on_is_behind_plus_n_plus_n_gets_the_ring()
    {
        Seed(Saved("One", new BasicFilter("StringType", ODataOperator.Contains, "1")), Saved("Two", new BasicFilter("StringType", ODataOperator.Contains, "2")));
        var cut = Render<FilterPanelFixture>();
        var panel = cut.FindComponent<global::ShiftSoftware.ShiftBlazor.Filters.FilterPanel>();
        ApplyChip(cut, "Two");
        cut.WaitForAssertion(() => Assert.Contains("on", Chip(cut, "Two").ClassList));
        Assert.DoesNotContain("on", cut.Find(".filter-saved-more-btn").ClassList);

        cut.InvokeAsync(() => panel.Instance.SavedRowFitted(1));   // "Two" no longer fits

        cut.WaitForAssertion(() => Assert.Contains("on", cut.Find(".filter-saved-more-btn").ClassList));
    }

    [Fact]
    public void With_none_pinned_the_row_says_so()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")) with { Unpinned = true });
        var cut = Render<FilterPanelFixture>();

        Assert.Empty(ChipNames(cut));
        Assert.Equal("Pin a saved filter to show it here", cut.Find(".filter-saved-empty").TextContent.Trim());
    }

    [Fact]
    public void Search_keeps_the_matching_ones_and_enter_puts_back_the_first()
    {
        Seed(
            Saved("Allocated this month", new BasicFilter("StringType", ODataOperator.Contains, "a")),
            Saved("No warranty", new BasicFilter("StringType", ODataOperator.Contains, "w")),
            Saved("Land Cruiser", new BasicFilter("StringType", ODataOperator.Contains, "lc")) with { Unpinned = true });
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;

        OpenMenu(cut);
        cut.InvokeAsync(() => cut.Find(".mud-popover-open .filter-saved-search input").Input("LAND"));
        cut.Render();
        cut.WaitForAssertion(() => Assert.Equal(["Land Cruiser"], MenuNames(cut)));
        Assert.Equal(["Others"], MenuHeadings(cut));

        cut.InvokeAsync(() => cut.Find(".mud-popover-open .filter-saved-search input").Input("zzz"));
        cut.Render();
        cut.WaitForAssertion(() => Assert.Equal("No saved filters match", cut.Find(".mud-popover-open .filter-saved-nomatch").TextContent.Trim()));

        cut.InvokeAsync(() => cut.Find(".mud-popover-open .filter-saved-search input").Input("war"));
        cut.Render();
        cut.InvokeAsync(() => cut.Find(".mud-popover-open .filter-saved-search input").KeyDown("Enter"));
        cut.WaitForAssertion(() => Assert.Equal("w", list.Filters.Values.Single(x => x.Field == "StringType").Value));
        cut.Render();
        Assert.Empty(cut.FindAll(".mud-popover-open.filter-saved-main-menu"));   // putting one back closes the menu
    }

    [Fact]
    public void A_saved_filter_kept_before_pinning_existed_reads_as_pinned()
    {
        // What the browser holds for a filter saved by the old version: no "Unpinned".
        const string old = "{\"Name\":\"Old\",\"Color\":1,\"Filters\":[{\"Field\":\"StringType\",\"Operator\":0,\"Value\":\"x\"}]}";

        var saved = System.Text.Json.JsonSerializer.Deserialize<SavedFilter>(old)!;

        Assert.False(saved.Unpinned);
        Assert.Equal("Old", saved.Name);
        Assert.Equal(Color.Primary, saved.Color);
        Assert.Equal("x", Assert.Single(saved.Filters).Value);
    }

    [Fact]
    public void The_row_is_fitted_to_one_line_on_first_show_and_again_after_a_delete()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")), Saved("Theirs", new BasicFilter("StringType", ODataOperator.Contains, "x")));
        var script = JSInterop.SetupModule(x => x.Arguments.Count > 0 && x.Arguments[0] is string path && path.StartsWith(ScriptPath));
        var cut = Render<FilterPanelFixture>();
        cut.WaitForAssertion(() => Assert.Single(script.Invocations["fitSavedRow"]));

        DeleteChip(cut, "Mine");

        cut.WaitForAssertion(() => Assert.Equal(2, script.Invocations["fitSavedRow"].Count));
        // Loaded once, from its own file, with the package version in its address (so a browser never keeps an old copy).
        var imports = JSInterop.Invocations["import"];
        var path = Assert.Single(imports).Arguments[0] as string;
        Assert.Matches(@"^\./_content/ShiftSoftware\.ShiftBlazor/filterPanel\.js\?v=[^&]+$", path);
    }

    [Fact]
    public void If_the_script_cannot_load_saved_filters_still_show_apply_and_delete()
    {
        // As a browser does when the file can't be fetched: the import fails with a JSException.
        var runtime = new ImportFails(JSInterop.JSRuntime);
        Services.AddSingleton<IJSRuntime>(runtime);
        Services.AddSingleton<IJSInProcessRuntime>(runtime);
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")), Saved("Theirs", new BasicFilter("StringType", ODataOperator.Contains, "x")));
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;

        Assert.Equal(["Mine", "Theirs"], ChipNames(cut));
        ApplyChip(cut, "Theirs");
        cut.WaitForAssertion(() => Assert.Equal("x", list.Filters.Values.Single(x => x.Field == "StringType").Value));
        DeleteChip(cut, "Mine");
        cut.WaitForAssertion(() => Assert.Equal(["Theirs"], ChipNames(cut)));
        Assert.Equal(1, runtime.FailedImports);   // it was tried once, failed, and the panel carried on without it
    }

    [Fact]
    public void The_row_is_fitted_even_when_the_panel_redraws_while_the_script_is_still_loading()
    {
        var script = JSInterop.SetupModule(x => x.Arguments.Count > 0 && x.Arguments[0] is string path && path.StartsWith(ScriptPath));
        var runtime = new SlowImport(JSInterop.JSRuntime);
        Services.AddSingleton<IJSRuntime>(runtime);
        Services.AddSingleton<IJSInProcessRuntime>(runtime);
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")));
        var cut = Render<FilterPanelFixture>();
        var panel = cut.FindComponent<global::ShiftSoftware.ShiftBlazor.Filters.FilterPanel>();

        panel.Render();   // the panel draws again before the file has arrived (as the list loading does in a browser)
        panel.Render();
        runtime.Gate.SetResult();

        cut.WaitForAssertion(() => Assert.NotEmpty(script.Invocations["fitSavedRow"]));
        Assert.Single(JSInterop.Invocations["import"]);   // loaded once
    }

    private sealed class SlowImport(IJSRuntime inner) : IJSInProcessRuntime
    {
        public readonly TaskCompletionSource Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TResult Invoke<TResult>(string identifier, params object?[]? args) => ((IJSInProcessRuntime)inner).Invoke<TResult>(identifier, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            identifier == "import" ? Later<TValue>(identifier, args) : inner.InvokeAsync<TValue>(identifier, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            identifier == "import" ? Later<TValue>(identifier, args) : inner.InvokeAsync<TValue>(identifier, cancellationToken, args);

        private async ValueTask<TValue> Later<TValue>(string identifier, object?[]? args)
        {
            await Gate.Task;
            return await inner.InvokeAsync<TValue>(identifier, args);
        }
    }

    private sealed class ImportFails(IJSRuntime inner) : IJSInProcessRuntime
    {
        // Local storage (saved filters) uses the in-process calls; those pass straight through.
        public TResult Invoke<TResult>(string identifier, params object?[]? args) => ((IJSInProcessRuntime)inner).Invoke<TResult>(identifier, args);

        public int FailedImports;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            identifier == "import" ? Fail<TValue>() : inner.InvokeAsync<TValue>(identifier, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            identifier == "import" ? Fail<TValue>() : inner.InvokeAsync<TValue>(identifier, cancellationToken, args);

        private ValueTask<TValue> Fail<TValue>()
        {
            FailedImports++;
            return ValueTask.FromException<TValue>(new JSException("blocked"));
        }
    }

    private const string ScriptPath = "./_content/ShiftSoftware.ShiftBlazor/filterPanel.js?v=";

    [Fact]
    public void Plus_n_lists_the_pinned_filters_that_did_not_fit_and_each_still_applies()
    {
        Seed(
            Saved("One", new BasicFilter("StringType", ODataOperator.Contains, "1")),
            Saved("Two", new BasicFilter("StringType", ODataOperator.Contains, "2")),
            Saved("Three", new BasicFilter("StringType", ODataOperator.Contains, "3")));
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        var panel = cut.FindComponent<global::ShiftSoftware.ShiftBlazor.Filters.FilterPanel>();

        // What filterPanel.js reports when the last two chips don't fit.
        cut.InvokeAsync(() => panel.Instance.SavedRowFitted(2));
        cut.InvokeAsync(() => cut.Find(".filter-saved-more-btn").Click());
        Assert.Equal("More pinned", cut.WaitForElement(".mud-popover-open.filter-saved-menu .filter-saved-heading").TextContent.Trim());

        cut.Render();   // the click redraws the panel; the list itself is drawn by the popover provider
        var menuNames = () => cut.FindAll(".mud-popover-open.filter-saved-menu .filter-saved-name").Select(x => x.TextContent.Trim()).ToList();
        cut.WaitForAssertion(() => Assert.Equal(["Two", "Three"], menuNames()));
        Assert.Equal("2 more pinned filters", cut.Find(".filter-saved-more-btn").GetAttribute("aria-label"));

        cut.InvokeAsync(() => cut.FindAll(".mud-popover-open.filter-saved-menu .filter-saved-chip")
            .Single(x => x.TextContent.Trim() == "Two").QuerySelector(".filter-saved-apply")!.Click());
        cut.WaitForAssertion(() => Assert.Equal("2", list.Filters.Values.Single(x => x.Field == "StringType").Value));
        cut.Render();
        Assert.Empty(cut.FindAll(".mud-popover-open.filter-saved-menu"));   // putting one back closes the list
    }

    // ---- How the row is used. These change with the row's look; what they check does not. ----

    private static List<string> ChipNames(IRenderedComponent<FilterPanelFixture> cut) =>
        cut.FindAll(".filter-saved-row > .filter-saved-item .filter-saved-name").Select(x => x.TextContent.Trim()).ToList();

    private static IElement Chip(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.FindAll(".filter-saved-row > .filter-saved-item .filter-saved-chip").Single(x => x.QuerySelector(".filter-saved-name")!.TextContent.Trim() == name);

    private static void ApplyChip(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.InvokeAsync(() => Chip(cut, name).QuerySelector(".filter-saved-apply")!.Click());

    private static void DeleteChip(IRenderedComponent<FilterPanelFixture> cut, string name)
    {
        OpenMenu(cut);
        cut.InvokeAsync(() => MenuRow(cut, name).QuerySelector(".filter-saved-remove")!.Click());
        cut.Render();
    }

    private static void OpenMenu(IRenderedComponent<FilterPanelFixture> cut)
    {
        if (cut.FindAll(".mud-popover-open.filter-saved-main-menu").Count > 0)
            return;
        cut.InvokeAsync(() => cut.Find("button.filter-saved-btn").Click());
        cut.Render();   // the click redraws the panel; the menu itself is drawn by the popover provider
        cut.WaitForElement(".mud-popover-open.filter-saved-main-menu");
    }

    private static IElement SaveCurrentItem(IRenderedComponent<FilterPanelFixture> cut) =>
        cut.FindAll(".mud-popover-open.filter-saved-main-menu button.filter-saved-menu-item")
            .Single(x => x.QuerySelector(".filter-saved-menu-label")?.TextContent.Trim() == "Save current filters");

    private static void SaveCurrent(IRenderedComponent<FilterPanelFixture> cut, string name)
    {
        OpenMenu(cut);
        cut.InvokeAsync(() => SaveCurrentItem(cut).Click());
        cut.Render();
        cut.WaitForElement(".mud-popover-open .filter-saved-new input");
        cut.InvokeAsync(() => cut.Find(".mud-popover-open .filter-saved-new input").Input(name));
        cut.InvokeAsync(() => cut.Find(".mud-popover-open .filter-saved-new input").KeyDown("Enter"));
        cut.Render();
    }

    private static IElement MenuRow(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.FindAll(".mud-popover-open .filter-saved-menu-row").Single(x => x.QuerySelector(".filter-saved-menu-name")!.TextContent.Trim() == name);

    private static List<string> MenuNames(IRenderedComponent<FilterPanelFixture> cut) =>
        cut.FindAll(".mud-popover-open .filter-saved-menu-row .filter-saved-menu-name").Select(x => x.TextContent.Trim()).ToList();

    private static List<string> MenuHeadings(IRenderedComponent<FilterPanelFixture> cut) =>
        cut.FindAll(".mud-popover-open.filter-saved-main-menu .filter-saved-heading").Select(x => x.TextContent.Trim()).ToList();

    private static void ClearNumber(IRenderedComponent<FilterPanelFixture> cut)
    {
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.InvokeAsync(() => list.Filters.Values.Single(x => x.Field == "IntType").Value = null);
    }
}
