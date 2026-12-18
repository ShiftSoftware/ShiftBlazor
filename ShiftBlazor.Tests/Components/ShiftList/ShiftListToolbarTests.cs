using System.Net;
using System.Net.Http.Json;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

public class ShiftListToolbarTests : ShiftBlazorTestContext
{
    private IRenderedComponent<ShiftList<User>> List(bool disableFind = false, bool everything = false)
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new ODataDTO<User> { Count = 1, Value = [new User { ID = "1", Name = "Sara", Email = "" }] }),
        });
        var cut = Render<ShiftList<User>>(p => p.Add(x => x.EntitySet, "Users").Add(x => x.DisableFind, disableFind)
            .Add(x => x.EnableSelection, everything).Add(x => x.EnableFilterPanel, everything));
        cut.WaitForState(() => cut.Instance.PageItems.Count == 1);
        return cut;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheListSaysWhenItHoldsDeletedRows(bool disableFind)
    {
        var cut = List(disableFind);
        Assert.Empty(cut.FindAll(".shift-list-deleted-chip"));

        await cut.InvokeAsync(() => cut.Instance.FilterDeleted(true));
        cut.WaitForAssertion(() => Assert.Contains("Only deleted", cut.Find(".shift-list-deleted-chip").TextContent));

        await cut.InvokeAsync(() => cut.Instance.FilterDeleted());
        cut.WaitForAssertion(() => Assert.DoesNotContain("Only", cut.Find(".shift-list-deleted-chip").TextContent));

        await cut.InvokeAsync(() => cut.FindComponent<MudChip<string>>().Find(".mud-chip-close-button").Click());
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".shift-list-deleted-chip")));
        Assert.False(cut.Instance.DeletedFilter);
    }

    [Fact]
    public async Task EveryButtonAndCheckboxHasAName()
    {
        var cut = List(everything: true);
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-table-body input[type=checkbox]")));
        await cut.InvokeAsync(() => cut.Find(".mud-table-body input[type=checkbox]").Change(true));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".shift-list-clear-selection")));
        var nameless = cut.FindAll(".shift-toolbar-header .menu-items button, .shift-list-clear-selection, .mud-table input[type=checkbox]")
            .Where(x => string.IsNullOrWhiteSpace(x.GetAttribute("aria-label") ?? x.Closest("[aria-label]")?.GetAttribute("aria-label")))
            .Select(x => x.OuterHtml);
        Assert.Empty(nameless);
        Assert.NotEmpty(cut.FindAll("[aria-label='Select row 1']"));
    }

    [Fact]
    public async Task TheMenuMarksTheActiveChoice()
    {
        var popovers = Render<MudPopoverProvider>();
        var cut = List();
        await cut.InvokeAsync(() => cut.Instance.FilterDeleted(true));

        await cut.InvokeAsync(() => cut.Find(".menu-items .shift-list-more button").Click());

        popovers.WaitForAssertion(() =>
        {
            var marked = popovers.FindAll("[role=menuitemradio][aria-checked=true]");
            Assert.Equal("Show Deleted Only", Assert.Single(marked).TextContent.Trim());
        });
    }
}
