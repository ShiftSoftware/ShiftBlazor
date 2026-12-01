using System.Net;
using System.Text;
using AngleSharp.Dom;
using Microsoft.JSInterop;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Services;
using Microsoft.Extensions.DependencyInjection;
using ShiftSoftware.ShiftBlazor.Enums;
using static ShiftSoftware.ShiftBlazor.Filters.FilterPanel;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// What saved filters do: saving the panel's filters under a name, showing them as chips, putting a saved filter's
/// values back in the panel, deleting one, and keeping them in the browser's settings. A new look must keep all of it.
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
    public void Saving_with_no_filter_set_saves_nothing()
    {
        Render<MudDialogProvider>();
        var cut = Render<FilterPanelFixture>();

        ClickSave(cut);

        Assert.Null(Settings.GetSavedFilters(ListId));
        Assert.Empty(ChipNames(cut));
    }

    [Fact]
    public void Saving_puts_the_new_filter_first_and_a_same_name_replaces_the_old_one()
    {
        Seed(Saved("Old", new BasicFilter("StringType", ODataOperator.Contains, "x")), Saved("mine", new BasicFilter("StringType", ODataOperator.Contains, "y")));
        var dialogs = Render<MudDialogProvider>();
        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        cut.InvokeAsync(() => list.Filters.Values.Single(x => x.Field == "StringType").Value = "abc");

        ClickSave(cut);
        SaveDialog(dialogs, "Mine");

        cut.WaitForAssertion(() => Assert.Equal(["Mine", "Old"], ChipNames(cut)));
        var saved = Settings.GetSavedFilters(ListId)!;
        Assert.Equal(["Mine", "Old"], saved.Select(x => x.Name));
        // Every field with a value is saved with its operator (the empty Number box is saved as 0: a known old bug,
        // a non-nullable number filter starts at 0).
        Assert.Contains(new BasicFilter("StringType", ODataOperator.Equal, "abc"), saved[0].Filters);
    }

    [Fact]
    public void The_delete_x_comes_first_so_the_next_chips_x_lands_under_the_mouse()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")), Saved("Theirs", new BasicFilter("StringType", ODataOperator.Contains, "x")));
        var cut = Render<FilterPanelFixture>();

        Assert.All(cut.FindAll(".filter-saved-chip"), chip => Assert.Contains("filter-saved-delete", chip.Children[0].ClassList));
    }

    [Fact]
    public void Delete_or_backspace_on_a_saved_filter_deletes_it_as_the_old_chip_did()
    {
        Seed(Saved("Mine", new BasicFilter("StringType", ODataOperator.Contains, "abc")), Saved("Theirs", new BasicFilter("StringType", ODataOperator.Contains, "x")));
        var cut = Render<FilterPanelFixture>();

        cut.InvokeAsync(() => Chip(cut, "Mine").QuerySelector(".filter-saved-apply")!.KeyDown("Delete"));

        cut.WaitForAssertion(() => Assert.Equal(["Theirs"], ChipNames(cut)));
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
    public void Plus_n_lists_the_saved_filters_that_did_not_fit_and_each_still_applies_and_deletes()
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

        cut.Render();   // the click redraws the panel; the list itself is drawn by the popover provider
        var menuNames = () => cut.FindAll(".mud-popover-open.filter-saved-menu .filter-saved-name").Select(x => x.TextContent.Trim()).ToList();
        cut.WaitForAssertion(() => Assert.Equal(["Two", "Three"], menuNames()));
        Assert.Equal("2 more saved filters", cut.Find(".filter-saved-more-btn").GetAttribute("aria-label"));

        cut.InvokeAsync(() => cut.FindAll(".mud-popover-open.filter-saved-menu .filter-saved-chip")
            .Single(x => x.TextContent.Trim() == "Two").QuerySelector(".filter-saved-apply")!.Click());
        cut.WaitForAssertion(() => Assert.Equal("2", list.Filters.Values.Single(x => x.Field == "StringType").Value));

        cut.InvokeAsync(() => cut.Find(".filter-saved-more-btn").Click());
        cut.Render();
        cut.WaitForAssertion(() => Assert.Equal(["Two", "Three"], menuNames()));
        cut.InvokeAsync(() => cut.FindAll(".mud-popover-open.filter-saved-menu .filter-saved-chip")
            .Single(x => x.TextContent.Trim() == "Three").QuerySelector(".filter-saved-delete")!.Click());
        cut.WaitForAssertion(() => Assert.Equal(["One", "Two"], Settings.GetSavedFilters(ListId)!.Select(x => x.Name)));
    }

    // ---- How the row is used. These change with the row's look; what they check does not. ----

    private static List<string> ChipNames(IRenderedComponent<FilterPanelFixture> cut) =>
        cut.FindAll(".filter-saved-row > .filter-saved-item .filter-saved-name").Select(x => x.TextContent.Trim()).ToList();

    private static IElement Chip(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.FindAll(".filter-saved-row > .filter-saved-item .filter-saved-chip").Single(x => x.QuerySelector(".filter-saved-name")!.TextContent.Trim() == name);

    private static void ApplyChip(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.InvokeAsync(() => Chip(cut, name).QuerySelector(".filter-saved-apply")!.Click());

    private static void DeleteChip(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.InvokeAsync(() => Chip(cut, name).QuerySelector(".filter-saved-delete")!.Click());

    private static void ClickSave(IRenderedComponent<FilterPanelFixture> cut) =>
        cut.FindAll(".filter-panel-actions button").Single(x => x.TextContent.Trim() == "Save Filter").Click();

    private static void SaveDialog(IRenderedComponent<MudDialogProvider> dialogs, string name)
    {
        dialogs.WaitForElement(".mud-dialog input").Input(name);
        dialogs.FindAll(".mud-dialog button").Single(x => x.TextContent.Trim() == "Save").Click();
    }
}
