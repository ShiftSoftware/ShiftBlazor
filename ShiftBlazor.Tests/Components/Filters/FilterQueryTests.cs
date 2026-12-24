using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Filters;
using ShiftSoftware.ShiftBlazor.Filters.Models;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// Pins the OData $filter text each filter type produces today. The panel redesign must not change
/// what is sent to the API, so every one of these strings has to stay exactly the same.
/// </summary>
public class FilterQueryTests : ShiftBlazorTestContext
{
    private static string Query(FilterModelBase filter) => filter.ToODataFilter().ToString() ?? string.Empty;

    // ---------- Text ----------

    [Theory]
    [InlineData(ODataOperator.Equal, "Name eq 'red'")]
    [InlineData(ODataOperator.NotEqual, "Name ne 'red'")]
    [InlineData(ODataOperator.StartsWith, "startswith(Name,'red')")]
    // The "not" versions are written as "... eq false", not "not ...".
    [InlineData(ODataOperator.NotStartsWith, "startswith(Name,'red') eq false")]
    [InlineData(ODataOperator.EndsWith, "endswith(Name,'red')")]
    [InlineData(ODataOperator.NotEndsWith, "endswith(Name,'red') eq false")]
    [InlineData(ODataOperator.Contains, "contains(Name,'red')")]
    [InlineData(ODataOperator.NotContains, "contains(Name,'red') eq false")]
    public void Text_filter_query(ODataOperator op, string expected)
    {
        var filter = new StringFilterModel { Field = "Name", Operator = op, Value = "red" };

        Assert.Equal(expected, Query(filter));
    }

    [Theory]
    [InlineData(ODataOperator.IsEmpty)]
    [InlineData(ODataOperator.IsNotEmpty)]
    public void Text_filter_empty_checks_ignore_the_value(ODataOperator op)
    {
        var withValue = new StringFilterModel { Field = "Name", Operator = op, Value = "red" };
        var withoutValue = new StringFilterModel { Field = "Name", Operator = op };

        Assert.NotEmpty(Query(withoutValue));
        Assert.Equal(Query(withoutValue), Query(withValue));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Text_filter_without_a_value_sends_nothing(string? value)
    {
        var filter = new StringFilterModel { Field = "Name", Operator = ODataOperator.Contains, Value = value };

        Assert.Equal(string.Empty, Query(filter));
    }

    [Theory]
    [InlineData(ODataOperator.In, "Name in ('a','b')")]
    [InlineData(ODataOperator.NotIn, "not (Name in ('a','b'))")]
    public void Text_filter_pick_from_list_query(ODataOperator op, string expected)
    {
        var filter = new StringFilterModel { Field = "Name", Operator = op, Value = new List<string> { "a", "b" } };

        Assert.Equal(expected, Query(filter));
    }

    [Fact]
    public void Text_filter_inside_a_collection_query()
    {
        // Same shape as the "Tag" filter on the StockPlusPlus product list.
        var filter = new StringFilterModel
        {
            Field = "Name",
            Operator = ODataOperator.Contains,
            Value = "red",
            Prefix = "Tags",
            IsCollection = true,
        };

        Assert.Equal("Tags/any(item: contains(item/Name,'red'))", Query(filter));
    }

    // ---------- Protected (PII) text ----------

    [Fact]
    public void Protected_field_with_no_allowed_operators_sends_nothing()
    {
        var filter = new StringFilterModel { Field = "Phone", Operator = ODataOperator.Equal, Value = "0750" };
        filter.QueryRule = () => new FieldQueryRule([], false);

        Assert.Equal(string.Empty, Query(filter));
    }

    [Fact]
    public void Protected_field_falls_back_to_its_first_allowed_operator()
    {
        var filter = new StringFilterModel { Field = "Phone", Operator = ODataOperator.Contains, Value = "0750" };
        filter.QueryRule = () => new FieldQueryRule([ODataOperator.Equal], false);

        Assert.Equal(ODataOperator.Equal, filter.Operator);
        Assert.Equal("Phone eq '0750'", Query(filter));
    }

    // ---------- Number ----------

    [Theory]
    [InlineData(ODataOperator.Equal, "Price eq 12")]
    [InlineData(ODataOperator.NotEqual, "Price ne 12")]
    [InlineData(ODataOperator.GreaterThan, "Price gt 12")]
    [InlineData(ODataOperator.GreaterThanOrEqual, "Price ge 12")]
    [InlineData(ODataOperator.LessThan, "Price lt 12")]
    [InlineData(ODataOperator.LessThanOrEqual, "Price le 12")]
    public void Number_filter_query(ODataOperator op, string expected)
    {
        var filter = new NumericFilterModel { Field = "Price", Operator = op, Value = 12d };

        Assert.Equal(expected, Query(filter));
    }

    [Theory]
    [InlineData(ODataOperator.StartsWith, "startswith(cast(Price, 'Edm.String'),'12')")]
    [InlineData(ODataOperator.EndsWith, "endswith(cast(Price, 'Edm.String'),'12')")]
    [InlineData(ODataOperator.Contains, "contains(cast(Price, 'Edm.String'),'12')")]
    [InlineData(ODataOperator.NotContains, "contains(cast(Price, 'Edm.String'),'12') eq false")]
    public void Number_filter_text_operators_compare_as_text(ODataOperator op, string expected)
    {
        var filter = new NumericFilterModel { Field = "Price", Operator = op, Value = 12d };

        Assert.Equal(expected, Query(filter));
    }

    [Fact]
    public void Number_filter_without_a_value_sends_nothing()
    {
        var filter = new NumericFilterModel { Field = "Price", Operator = ODataOperator.GreaterThan };

        Assert.Equal(string.Empty, Query(filter));
    }

    // ---------- Date ----------

    private static readonly DateRange January = new(new DateTime(2026, 1, 1), new DateTime(2026, 1, 31));

    // Dates are sent with the computer's own time-zone offset (+03:00 in Iraq), with "+" escaped as %2B.
    // Build the expected text the same way so the test passes in any time zone.
    private static string Stamp(int year, int month, int day) =>
        new DateTime(year, month, day).ToString("yyyy-MM-ddTHH:mm:ss.fffzzz").Replace("+", "%2B");

    [Fact]
    public void Date_filter_equal_is_a_range_up_to_the_day_after_the_end()
    {
        var filter = new DateFilterModel { Field = "ReleaseDate", Operator = ODataOperator.Equal, Value = January };

        Assert.Equal($"ReleaseDate ge {Stamp(2026, 1, 1)} and ReleaseDate lt {Stamp(2026, 2, 1)}", Query(filter));
    }

    [Fact]
    public void Date_filter_not_equal_swaps_the_two_ends()
    {
        // Today's behavior, pinned as it is: "not in January" becomes ">= Feb 1 and < Jan 1",
        // which no date can match. Worth raising separately; the redesign must not change it silently.
        var filter = new DateFilterModel { Field = "ReleaseDate", Operator = ODataOperator.NotEqual, Value = January };

        Assert.Equal($"ReleaseDate ge {Stamp(2026, 2, 1)} and ReleaseDate lt {Stamp(2026, 1, 1)}", Query(filter));
    }

    [Theory]
    [InlineData(ODataOperator.IsEmpty)]
    [InlineData(ODataOperator.IsNotEmpty)]
    public void Date_filter_empty_checks_ignore_the_value(ODataOperator op)
    {
        var withValue = new DateFilterModel { Field = "ReleaseDate", Operator = op, Value = January };
        var withoutValue = new DateFilterModel { Field = "ReleaseDate", Operator = op };

        Assert.NotEmpty(Query(withoutValue));
        Assert.Equal(Query(withoutValue), Query(withValue));
    }

    [Fact]
    public void Date_filter_without_a_value_sends_nothing()
    {
        var filter = new DateFilterModel { Field = "ReleaseDate", Operator = ODataOperator.Equal };

        Assert.Equal(string.Empty, Query(filter));
    }

    // ---------- Choice (enum) ----------

    [Theory]
    [InlineData(ODataOperator.In, "EnumType in ('enum1','enum3')")]
    [InlineData(ODataOperator.NotIn, "not (EnumType in ('enum1','enum3'))")]
    // Any other operator with values is sent as In.
    [InlineData(ODataOperator.Equal, "EnumType in ('enum1','enum3')")]
    // VOLTS's three status filters declare Contains; it is not in the menu, and it is sent as In.
    [InlineData(ODataOperator.Contains, "EnumType in ('enum1','enum3')")]
    public void Choice_filter_query(ODataOperator op, string expected)
    {
        var filter = new EnumFilterModel
        {
            Field = "EnumType",
            EnumType = typeof(TestItemEnum),
            Operator = op,
            Value = new List<object> { TestItemEnum.enum1, TestItemEnum.enum3 },
        };

        Assert.Equal(expected, Query(filter));
    }

    [Fact]
    public void Choice_filter_with_nothing_picked_sends_nothing()
    {
        var filter = new EnumFilterModel { Field = "EnumType", EnumType = typeof(TestItemEnum), Operator = ODataOperator.In, Value = new List<object>() };

        Assert.Equal(string.Empty, Query(filter));
    }

    // ---------- Yes / no ----------

    [Theory]
    [InlineData(true, "Active eq true")]
    [InlineData(false, "Active eq false")]
    public void Yes_or_no_filter_query(bool value, string expected)
    {
        // The operator is ignored: a yes/no filter is always "equals".
        var filter = new BooleanFilterModel { Field = "Active", Operator = ODataOperator.NotEqual, Value = value };

        Assert.Equal(expected, Query(filter));
    }

    [Fact]
    public void Yes_or_no_filter_without_a_value_sends_nothing()
    {
        var filter = new BooleanFilterModel { Field = "Active" };

        Assert.Equal(string.Empty, Query(filter));
    }

    // ---------- The whole path: panel value to API request ----------

    [Fact]
    public async Task Panel_filter_reaches_the_api_request()
    {
        var requests = new List<string>();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/TestItem").Respond(request =>
        {
            requests.Add(Uri.UnescapeDataString(request.RequestUri!.Query));
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("{\"value\":[],\"@odata.count\":0}", System.Text.Encoding.UTF8, "application/json"),
            };
        });

        var cut = Render<FilterPanelFixture>();
        var list = cut.FindComponent<ShiftList<TestItem>>().Instance;
        var text = list.Filters.Values.Single(x => x.Field == "StringType");

        text.Operator = ODataOperator.Contains;
        text.Value = "red";
        await cut.InvokeAsync(list.Reload);

        cut.WaitForAssertion(() => Assert.Contains(requests, q => q.Contains("contains(StringType,'red')")));
    }
}
