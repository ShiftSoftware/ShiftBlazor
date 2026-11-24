using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Filters.UI;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// Pins what each filter in the panel offers today: its default operator and the operators in its menu.
/// The panel redesign changes how the operator is shown, not which operators exist, so these lists must
/// not change. Only <see cref="OfferedOperators"/> should need updating when the menu markup changes.
/// </summary>
public class FilterOperatorTests : ShiftBlazorTestContext
{
    public FilterOperatorTests()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl + "/TestItem")
            .Respond("application/json", "{\"value\":[],\"@odata.count\":0}");
    }

    public static TheoryData<string, ODataOperator> DefaultOperators => new()
    {
        { "StringType", ODataOperator.Equal },
        { "ID", ODataOperator.Equal },
        { "IntType", ODataOperator.Equal },
        { "DateTimeType", ODataOperator.Equal },
        { "EnumType", ODataOperator.In },
        { "BoolType", ODataOperator.Equal },
        { "GuidType", ODataOperator.In },
    };

    [Theory]
    [MemberData(nameof(DefaultOperators))]
    public void Each_filter_starts_with_its_default_operator(string field, ODataOperator expected)
    {
        var cut = Render<FilterPanelFixture>();

        Assert.Equal(expected, FilterOf(cut, field).Operator);
    }

    public static TheoryData<string, ODataOperator[]> MenuOperators => new()
    {
        {
            "StringType",
            [
                ODataOperator.Equal, ODataOperator.NotEqual,
                ODataOperator.StartsWith, ODataOperator.NotStartsWith,
                ODataOperator.EndsWith, ODataOperator.NotEndsWith,
                ODataOperator.Contains, ODataOperator.NotContains,
                ODataOperator.IsNotEmpty, ODataOperator.IsEmpty,
            ]
        },
        {
            // Same as plain text, plus In / Not In because the DTO has ShiftEntityKeyAndName.
            "ID",
            [
                ODataOperator.Equal, ODataOperator.NotEqual,
                ODataOperator.StartsWith, ODataOperator.NotStartsWith,
                ODataOperator.EndsWith, ODataOperator.NotEndsWith,
                ODataOperator.Contains, ODataOperator.NotContains,
                ODataOperator.IsNotEmpty, ODataOperator.IsEmpty,
                ODataOperator.In, ODataOperator.NotIn,
            ]
        },
        {
            // Numbers have no "Not starts with" / "Not ends with".
            "IntType",
            [
                ODataOperator.Equal, ODataOperator.NotEqual,
                ODataOperator.GreaterThan, ODataOperator.GreaterThanOrEqual,
                ODataOperator.LessThan, ODataOperator.LessThanOrEqual,
                ODataOperator.StartsWith, ODataOperator.EndsWith,
                ODataOperator.Contains, ODataOperator.NotContains,
                ODataOperator.IsNotEmpty, ODataOperator.IsEmpty,
            ]
        },
        {
            "DateTimeType",
            [ODataOperator.Equal, ODataOperator.NotEqual, ODataOperator.IsNotEmpty, ODataOperator.IsEmpty]
        },
        {
            "EnumType",
            [ODataOperator.In, ODataOperator.NotIn, ODataOperator.IsNotEmpty, ODataOperator.IsEmpty]
        },
        {
            // ForeignFilter (pick from another entity set) only picks; it never types text.
            "GuidType",
            [ODataOperator.In, ODataOperator.NotIn]
        },
    };

    [Theory]
    [MemberData(nameof(MenuOperators))]
    public void Each_filter_offers_the_same_operators(string field, ODataOperator[] expected)
    {
        var cut = Render<FilterPanelFixture>();

        Assert.Equal(expected.Select(x => x.Describe()), OfferedOperators(cut, field));
    }

    [Theory]
    [MemberData(nameof(MenuOperators))]
    public void Each_filter_model_lists_the_operators_its_menu_shows(string field, ODataOperator[] expected)
    {
        var cut = Render<FilterPanelFixture>();

        Assert.Equal(expected, FilterOf(cut, field).MenuOperators);
    }

    [Fact]
    public void Yes_or_no_filter_model_lists_no_operators()
    {
        var cut = Render<FilterPanelFixture>();

        Assert.Empty(FilterOf(cut, "BoolType").MenuOperators);
    }

    [Fact]
    public void Operator_changed_flag_follows_the_users_pick_and_reset()
    {
        var cut = Render<FilterPanelFixture>();
        Assert.False(FilterOf(cut, "StringType").IsOperatorChanged);

        UiOf(cut, "StringType").Find("div[style*='cursor:pointer']").Click();
        cut.WaitForElements(".mud-menu-item")
            .Single(x => x.TextContent.Trim() == ODataOperator.Contains.Describe())
            .Click();

        cut.WaitForAssertion(() => Assert.True(FilterOf(cut, "StringType").IsOperatorChanged));

        FilterOf(cut, "StringType").Reset();

        Assert.False(FilterOf(cut, "StringType").IsOperatorChanged);
    }

    [Fact]
    public void Yes_or_no_filter_has_no_operator_menu()
    {
        var cut = Render<FilterPanelFixture>();

        var ui = cut.FindComponents<BooleanFilterUI>().Single();
        Assert.Empty(ui.FindAll("div[style*='cursor:pointer']"));
    }

    [Theory]
    [InlineData("StringType")]
    [InlineData("IntType")]
    [InlineData("DateTimeType")]
    [InlineData("EnumType")]
    public void Is_empty_hides_the_value_input(string field)
    {
        var cut = Render<FilterPanelFixture>();

        Assert.NotEmpty(UiOf(cut, field).FindAll("input"));

        // Pick "Is empty" the way a user does: open the menu and click it.
        UiOf(cut, field).Find("div[style*='cursor:pointer']").Click();
        cut.WaitForElements(".mud-menu-item")
            .Single(x => x.TextContent.Trim() == ODataOperator.IsEmpty.Describe())
            .Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(ODataOperator.IsEmpty, FilterOf(cut, field).Operator);
            Assert.Empty(UiOf(cut, field).FindAll("input"));
        });
    }

    [Fact]
    public void Reset_puts_back_the_default_operator_and_clears_the_value()
    {
        var cut = Render<FilterPanelFixture>();
        var filter = FilterOf(cut, "StringType");

        filter.Operator = ODataOperator.Contains;
        filter.Value = "abc";
        filter.Reset();

        Assert.Equal(ODataOperator.Equal, filter.Operator);
        Assert.Null(filter.Value);
    }

    private static FilterModelBase FilterOf(IRenderedComponent<FilterPanelFixture> cut, string field) =>
        cut.FindComponent<ShiftList<global::ShiftBlazor.Tests.Shared.DTOs.TestItem>>().Instance.Filters.Values
            .Single(x => x.Field == field);

    private static IRenderedComponent<FilterUIBase> UiOf(IRenderedComponent<FilterPanelFixture> cut, string field) =>
        cut.FindComponents<FilterUIBase>().Single(x => x.Instance.Filter.Field == field);

    /// <summary>
    /// Opens the filter's operator menu and reads the operator names in it, in order.
    /// This is the only part tied to today's markup; the redesign replaces it with the new picker.
    /// </summary>
    private static List<string> OfferedOperators(IRenderedComponent<FilterPanelFixture> cut, string field)
    {
        UiOf(cut, field).Find("div[style*='cursor:pointer']").Click();

        return cut.WaitForElements(".mud-menu-item")
            .Select(x => x.TextContent.Trim())
            .ToList();
    }
}
