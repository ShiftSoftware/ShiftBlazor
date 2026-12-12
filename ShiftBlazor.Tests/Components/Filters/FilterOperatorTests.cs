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

        PickOperator(cut, "StringType", ODataOperator.Contains);

        cut.WaitForAssertion(() => Assert.True(FilterOf(cut, "StringType").IsOperatorChanged));

        FilterOf(cut, "StringType").Reset();

        Assert.False(FilterOf(cut, "StringType").IsOperatorChanged);
    }

    [Fact]
    public void Yes_or_no_filter_has_no_operator_menu()
    {
        var cut = Render<FilterPanelFixture>();

        var ui = cut.FindComponents<BooleanFilterUI>().Single();
        Assert.Empty(ui.FindAll(OperatorButton));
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
        PickOperator(cut, field, ODataOperator.IsEmpty);

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(ODataOperator.IsEmpty, FilterOf(cut, field).Operator);
            Assert.Empty(UiOf(cut, field).FindAll("input"));
            // The field says what it filters on instead of going blank.
            Assert.Equal(ODataOperator.IsEmpty.Describe(), UiOf(cut, field).Find(".filter-no-value").TextContent.Trim());
        });
    }

    [Fact]
    public void Yes_or_no_filter_shows_yes_and_no()
    {
        var cut = Render<FilterPanelFixture>();

        foreach (var (value, text) in new[] { (true, "Yes"), (false, "No") })
        {
            FilterOf(cut, "BoolType").Value = value;
            cut.Render();

            cut.WaitForAssertion(() =>
                Assert.Equal(text, cut.FindComponents<BooleanFilterUI>().Single().Find("input").GetAttribute("value")));
        }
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

    [Fact]
    public void Changed_operator_is_highlighted_until_reset()
    {
        var cut = Render<FilterPanelFixture>();
        Assert.DoesNotContain("changed", UiOf(cut, "StringType").Find(OperatorButton).ClassList);

        PickOperator(cut, "StringType", ODataOperator.Contains);
        cut.WaitForAssertion(() => Assert.Contains("changed", UiOf(cut, "StringType").Find(OperatorButton).ClassList));

        FilterOf(cut, "StringType").Reset();
        cut.Render();
        cut.WaitForAssertion(() => Assert.DoesNotContain("changed", UiOf(cut, "StringType").Find(OperatorButton).ClassList));
    }

    [Fact]
    public void Menu_marks_the_default_and_the_current_operator()
    {
        var cut = Render<FilterPanelFixture>();
        PickOperator(cut, "StringType", ODataOperator.Contains);

        UiOf(cut, "StringType").Find(OperatorButton).Click();
        var items = cut.WaitForElements(".filter-operator-item");

        var withHint = Assert.Single(items, x => x.QuerySelector(".filter-operator-hint") != null);
        Assert.Equal(ODataOperator.Equal.Describe(), NameOf(withHint));

        var current = Assert.Single(items, x => x.ClassList.Contains("on"));
        Assert.Equal(ODataOperator.Contains.Describe(), NameOf(current));
    }

    [Fact]
    public void When_the_menu_closes_the_cursor_goes_back_to_the_operator_button_if_it_was_left_nowhere()
    {
        // Escape (or a pick with the keyboard) took the menu, and the cursor in it, away: the cursor was left on the page.
        var script = JSInterop.SetupModule(x => x.Arguments.Count > 0 && x.Arguments[0] is string path && path.Contains("filterPanel.js"));
        var cut = Render<FilterPanelFixture>();

        PickOperator(cut, "StringType", ODataOperator.Contains);

        // Asked once the menu has closed, with the button itself (no selector: that is the Saved menu's wrapper).
        cut.WaitForAssertion(() => Assert.Single(script.Invocations["refocusIfLost"]));
        var back = script.Invocations["refocusIfLost"].Single();
        Assert.IsType<Microsoft.AspNetCore.Components.ElementReference>(back.Arguments[0]);
        Assert.Single(back.Arguments);
        Assert.Empty(cut.FindAll(".mud-popover-open .filter-operator-item"));
    }

    [Fact]
    public void Operator_button_says_the_operator_in_words()
    {
        var cut = Render<FilterPanelFixture>();

        Assert.Equal($"Text: {ODataOperator.Equal.Describe()}", UiOf(cut, "StringType").Find(OperatorButton).GetAttribute("aria-label"));
    }

    [Fact]
    public void Every_operator_a_filter_can_offer_has_its_own_icon()
    {
        FilterModelBase[] models =
        [
            new StringFilterModel(), new StringFilterModel { CanPickFromList = true }, new StringFilterModel { AutocompleteOptions = new() },
            new NumericFilterModel(), new DateFilterModel(), new EnumFilterModel(),
        ];

        foreach (var op in models.SelectMany(x => x.AvailableOperators).Distinct())
            Assert.NotEqual(MudBlazor.Icons.Material.Filled.FilterAlt, FilterOperatorPicker.IconFor(op));
    }

    // The only parts tied to the picker's markup. If the picker's look changes again, update these, not the lists above.
    private const string OperatorButton = "button.filter-operator-button";

    private static string NameOf(AngleSharp.Dom.IElement item) =>
        item.QuerySelector(".filter-operator-name")!.TextContent.Trim();

    /// <summary>Opens the filter's operator menu and reads the operator names in it, in order.</summary>
    private static List<string> OfferedOperators(IRenderedComponent<FilterPanelFixture> cut, string field)
    {
        UiOf(cut, field).Find(OperatorButton).Click();

        return cut.WaitForElements(".filter-operator-item").Select(NameOf).ToList();
    }

    /// <summary>Picks an operator the way a user does: open the menu and click it.</summary>
    private static void PickOperator(IRenderedComponent<FilterPanelFixture> cut, string field, ODataOperator op)
    {
        UiOf(cut, field).Find(OperatorButton).Click();

        cut.WaitForElements(".filter-operator-item")
            .Single(x => NameOf(x) == op.Describe())
            .Click();
    }
}
