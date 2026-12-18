using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Services;
using static ShiftSoftware.ShiftBlazor.Filters.FilterPanel;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// A hidden filter is the page's own limit on its list (only one company's rows, only one parent's items...). The user
/// never sees it, so nothing the user does in the filter panel may clear it.
/// </summary>
public class HiddenFilterTests : ShiftBlazorTestContext
{
    private readonly List<string> requests = [];

    public HiddenFilterTests()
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
    }

    private string LastRequest { get { lock (requests) return requests.Count > 0 ? requests[^1] : string.Empty; } }

    [Fact]
    public void Applying_a_saved_filter_keeps_the_pages_hidden_filter()
    {
        Services.GetRequiredService<SettingManager>().SetSavedFilters("TestItem_TestItem",
            [new SavedFilter("Mine", Color.Primary, [new BasicFilter("StringType", ODataOperator.Contains, "abc")])]);
        var cut = Render<HiddenFilterFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        var hidden = list.Filters.Values.Single(x => x.IsHidden);
        cut.WaitForAssertion(() => Assert.Contains("'42'", LastRequest));

        cut.InvokeAsync(() => cut.Find(".filter-saved-row .filter-saved-apply").Click());

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("abc", LastRequest);
            Assert.Contains("'42'", LastRequest);   // the page's own limit is still sent
        });
        Assert.Equal("42", hidden.Value);
    }
}
