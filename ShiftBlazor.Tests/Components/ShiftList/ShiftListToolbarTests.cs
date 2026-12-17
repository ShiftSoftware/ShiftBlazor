using System.Net;
using System.Net.Http.Json;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

public class ShiftListToolbarTests : ShiftBlazorTestContext
{
    private IRenderedComponent<ShiftList<User>> List(bool disableFind = false)
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new ODataDTO<User> { Count = 1, Value = [new User { ID = "1", Name = "Sara", Email = "" }] }),
        });
        var cut = Render<ShiftList<User>>(p => p.Add(x => x.EntitySet, "Users").Add(x => x.DisableFind, disableFind));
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
