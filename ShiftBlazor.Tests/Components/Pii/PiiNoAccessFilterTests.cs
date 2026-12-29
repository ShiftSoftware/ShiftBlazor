using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Filters.UI;
using ShiftSoftware.ShiftEntity.Core;
using ShiftSoftware.ShiftEntity.Core.Pii;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Pii;

/// <summary>
/// A protected field this user cannot search: the box says "No access" (as in the prototype) instead of showing an
/// empty, disabled input. Nothing about the filtering changes: such a filter is never sent to the server.
/// </summary>
public class PiiNoAccessFilterTests : ShiftBlazorTestContext
{
    public PiiNoAccessFilterTests()
    {
        Services.AddShiftEntityPii();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/protected-contacts")
            .Respond("application/json", "{\"value\":[],\"@odata.count\":0}");
    }

    [Fact]
    public void No_access_field_says_so_and_is_never_sent()
    {
        var cut = Render<PiiNoAccessFilterList>();
        var ui = SecretFilter(cut);

        Assert.Empty(ui.Instance.Filter.AllowedOperators!);
        Assert.Equal("No access", ui.Find(".filter-no-access").TextContent.Trim());
        Assert.Empty(ui.FindAll("input"));
        Assert.NotEmpty(ui.FindAll(".filter-operator-button.locked"));
        // A screen reader hears what the box shows, not an operator the user cannot use.
        Assert.Equal("Secret: No access", ui.Find(".filter-operator-button.locked").GetAttribute("aria-label"));
        // The label sits in the border (the box shows something), but the filter is not "in use".
        Assert.Contains("filled", ui.Find(".filter-field").ClassList);
        Assert.DoesNotContain("active", ui.Find(".filter-field").ClassList);
        Assert.True(string.IsNullOrEmpty(ui.Instance.Filter.ToODataFilter().ToString()));
    }

    [Fact]
    public void No_access_field_with_a_restored_value_still_shows_it_in_a_disabled_box()
    {
        var cut = Render<PiiNoAccessFilterList>();
        var ui = SecretFilter(cut);

        ui.Instance.Filter.Value = "restored";
        cut.Render();

        cut.WaitForAssertion(() =>
        {
            var input = SecretFilter(cut).Find("input");
            Assert.Equal("restored", input.GetAttribute("value"));
            Assert.True(input.HasAttribute("disabled"));
            Assert.Empty(SecretFilter(cut).FindAll(".filter-no-access"));
        });
        Assert.True(string.IsNullOrEmpty(ui.Instance.Filter.ToODataFilter().ToString()));
    }

    private static IRenderedComponent<StringFilterUI> SecretFilter(IRenderedComponent<PiiNoAccessFilterList> cut) =>
        cut.FindComponents<StringFilterUI>().Single(x => x.Instance.Filter.Field == "Secret/Display");
}
