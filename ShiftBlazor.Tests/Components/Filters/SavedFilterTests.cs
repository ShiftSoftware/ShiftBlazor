using System.Net;
using System.Text;
using AngleSharp.Dom;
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

    // ---- How the row is used. These change with the row's look; what they check does not. ----

    private static List<string> ChipNames(IRenderedComponent<FilterPanelFixture> cut) =>
        cut.FindAll(".filter-panel-actions .mud-chip .mud-chip-content").Select(x => x.TextContent.Trim()).ToList();

    private static IElement Chip(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.FindAll(".filter-panel-actions .mud-chip-container").Single(x => x.QuerySelector(".mud-chip-content")!.TextContent.Trim() == name);

    private static void ApplyChip(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.InvokeAsync(() => Chip(cut, name).QuerySelector(".mud-chip")!.Click());

    private static void DeleteChip(IRenderedComponent<FilterPanelFixture> cut, string name) =>
        cut.InvokeAsync(() => Chip(cut, name).QuerySelector(".mud-chip-close-button")!.Click());

    private static void ClickSave(IRenderedComponent<FilterPanelFixture> cut) =>
        cut.FindAll(".filter-panel-actions button").Single(x => x.TextContent.Trim() == "Save Filter").Click();

    private static void SaveDialog(IRenderedComponent<MudDialogProvider> dialogs, string name)
    {
        dialogs.WaitForElement(".mud-dialog input").Input(name);
        dialogs.FindAll(".mud-dialog button").Single(x => x.TextContent.Trim() == "Save").Click();
    }
}
