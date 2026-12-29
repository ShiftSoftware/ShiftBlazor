using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Filters.Models;
using ShiftSoftware.ShiftBlazor.Filters.UI;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Filters;

/// <summary>
/// The compact field look ("A compact" in the prototype): every filter is one outlined box, and its label moves
/// from inside the box into the top border once the box shows something of its own.
/// </summary>
public class FilterFieldTests : ShiftBlazorTestContext
{
    public FilterFieldTests()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl + "/TestItem")
            .Respond("application/json", "{\"value\":[],\"@odata.count\":0}");
    }

    public static TheoryData<string> Fields => new() { "StringType", "IntType", "DateTimeType", "EnumType", "BoolType" };

    [Theory]
    [MemberData(nameof(Fields))]
    public void Each_filter_is_one_outlined_box(string field)
    {
        var cut = Render<FilterPanelFixture>();

        var box = Assert.Single(UiOf(cut, field).FindAll(".filter-field"));
        Assert.Contains("mud-input-control-margin-dense", box.ClassList);
        Assert.NotNull(box.QuerySelector(".mud-input-outlined"));
        Assert.NotNull(box.QuerySelector("label.mud-input-label-outlined"));
    }

    [Theory]
    [InlineData("StringType")]
    [InlineData("DateTimeType")]
    [InlineData("EnumType")]
    [InlineData("BoolType")]
    public void An_empty_filter_keeps_its_label_inside_the_box(string field)
    {
        var cut = Render<FilterPanelFixture>();

        Assert.DoesNotContain("filled", FieldOf(cut, field).ClassList);
        Assert.DoesNotContain("active", FieldOf(cut, field).ClassList);
    }

    /// <summary>
    /// Today's behaviour, pinned (possibly a bug): a NumberFilter on a non-nullable number starts at 0, not empty.
    /// Its box looks empty (the input reads the value as double?), but it filters on "eq 0", so its label is in
    /// the border. Reset clears it to null. If this is fixed, the field joins the test above.
    /// </summary>
    [Fact]
    public void Number_filter_on_a_whole_number_starts_at_zero()
    {
        var cut = Render<FilterPanelFixture>();
        var filter = FilterOf(cut, "IntType");

        Assert.Equal(0, filter.Value);
        Assert.Equal("IntType eq 0", filter.ToODataFilter().ToString());
        Assert.Contains("filled", FieldOf(cut, "IntType").ClassList);
        Assert.Contains("active", FieldOf(cut, "IntType").ClassList);
    }

    public static TheoryData<string, object> Values => new()
    {
        { "StringType", "red" },
        { "IntType", 5d },
        { "DateTimeType", new MudBlazor.DateRange(new DateTime(2026, 1, 1), new DateTime(2026, 1, 31)) },
        { "EnumType", new List<object> { global::ShiftBlazor.Tests.Shared.DTOs.TestItemEnum.enum1 } },
        { "BoolType", false },
    };

    [Theory]
    [MemberData(nameof(Values))]
    public void A_value_moves_the_label_into_the_border_and_tints_it_until_reset(string field, object value)
    {
        var cut = Render<FilterPanelFixture>();

        FilterOf(cut, field).Value = value;
        cut.Render();
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("filled", FieldOf(cut, field).ClassList);
            Assert.Contains("active", FieldOf(cut, field).ClassList);
        });

        FilterOf(cut, field).Reset();
        cut.Render();
        cut.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("filled", FieldOf(cut, field).ClassList);
            Assert.DoesNotContain("active", FieldOf(cut, field).ClassList);
        });
    }

    [Theory]
    [InlineData("StringType")]
    [InlineData("IntType")]
    [InlineData("DateTimeType")]
    [InlineData("EnumType")]
    public void Is_empty_moves_the_label_into_the_border(string field)
    {
        var cut = Render<FilterPanelFixture>();

        FilterOf(cut, field).Operator = ODataOperator.IsEmpty;
        cut.Render();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("filled", FieldOf(cut, field).ClassList);
            Assert.Contains("active", FieldOf(cut, field).ClassList);
        });
    }

    [Fact]
    public void The_panel_grid_has_the_compact_gaps()
    {
        var cut = Render<FilterPanelFixture>();

        // A compact: 8 px side gaps (MudGrid spacing 2); main.css sets 7 px between rows on this class.
        var grid = Assert.Single(cut.FindAll(".filter-panel-grid"));
        Assert.Contains("mud-grid-spacing-xs-2", grid.ClassList);
    }

    [Fact]
    public void Number_filter_has_no_up_down_buttons()
    {
        var cut = Render<FilterPanelFixture>();

        Assert.Empty(UiOf(cut, "IntType").FindAll(".mud-input-numeric-spin"));
    }

    [Fact]
    public void Choice_filter_without_a_value_shows_no_chips()
    {
        var cut = Render<FilterPanelFixture>();

        Assert.Empty(UiOf(cut, "EnumType").FindAll(".filter-chip"));
    }

    [Fact]
    public void Choice_filter_with_one_value_shows_it_as_a_chip()
    {
        var cut = Render<FilterPanelFixture>();

        FilterOf(cut, "EnumType").Value = new List<object> { TestItemEnum.enum2 };
        cut.Render();

        cut.WaitForAssertion(() =>
        {
            var chip = Assert.Single(UiOf(cut, "EnumType").FindAll(".filter-chip"));
            Assert.Equal(TestItemEnum.enum2.Describe(), chip.TextContent.Trim());
        });
    }

    [Fact]
    public void Choice_filter_with_several_values_shows_the_first_and_plus_the_rest()
    {
        var cut = Render<FilterPanelFixture>();
        var picked = new List<object> { TestItemEnum.enum1, TestItemEnum.enum2, TestItemEnum.enum3 };

        FilterOf(cut, "EnumType").Value = picked;
        cut.Render();

        cut.WaitForAssertion(() =>
        {
            var chips = UiOf(cut, "EnumType").FindAll(".filter-chip");
            Assert.Equal([TestItemEnum.enum1.Describe(), "+2"], chips.Select(x => x.TextContent.Trim()));
            Assert.Contains("more", chips[1].ClassList);
            // Its own text decides its direction: in right-to-left, a long Latin value is cut at its end, not its start.
            Assert.Equal("auto", chips[0].GetAttribute("dir"));
            // The chips are only a picture: screen readers read the select, which still holds every value.
            Assert.Equal("true", UiOf(cut, "EnumType").Find(".filter-chips").GetAttribute("aria-hidden"));
        });
        Assert.Equal(picked, FilterOf(cut, "EnumType").Value);
    }

    [Fact]
    public void Operator_menu_uses_the_dense_menu_class()
    {
        var cut = Render<FilterPanelFixture>();

        UiOf(cut, "StringType").Find("button.filter-operator-button").Click();

        Assert.NotEmpty(cut.WaitForElements(".mud-popover.filter-menu .filter-operator-item"));
    }

    private static FilterModelBase FilterOf(IRenderedComponent<FilterPanelFixture> cut, string field) =>
        cut.FindComponent<ShiftList<global::ShiftBlazor.Tests.Shared.DTOs.TestItem>>().Instance.Filters.Values
            .Single(x => x.Field == field);

    private static IRenderedComponent<FilterUIBase> UiOf(IRenderedComponent<FilterPanelFixture> cut, string field) =>
        cut.FindComponents<FilterUIBase>().Single(x => x.Instance.Filter.Field == field);

    private static AngleSharp.Dom.IElement FieldOf(IRenderedComponent<FilterPanelFixture> cut, string field) =>
        UiOf(cut, field).Find(".filter-field");
}
