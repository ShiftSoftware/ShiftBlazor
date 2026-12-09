using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// Labels, cut-off text, sticky columns and sideways scrolling, at every level and in both directions (plan rule 4:
/// right to left needs its own label positions). The demo pages have text in Arabic, Kurdish and Russian.
/// </summary>
[Collection(ViewerCollection.Name)]
public class LayoutTests(ViewerFixture viewer)
{
    public static TheoryData<string, bool> LevelsAndDirections => new()
    {
        { "comfortable", false }, { "comfortable", true },
        { "balanced", false }, { "balanced", true },
        { "compact", false }, { "compact", true },
    };

    public static TheoryData<string, bool, string, string> PagesLevelsAndDirections
    {
        get
        {
            var data = new TheoryData<string, bool, string, string>();
            foreach (var (level, rightToLeft) in new[] { ("comfortable", false), ("comfortable", true), ("balanced", false), ("balanced", true), ("compact", false), ("compact", true) })
            {
                data.Add(level, rightToLeft, Selectors.ListPage, Selectors.ListReady);
                data.Add(level, rightToLeft, Selectors.FormPage, Selectors.FormReady);
                data.Add(level, rightToLeft, Selectors.SurfacesPage, Selectors.SurfacesReady);
                data.Add(level, rightToLeft, Selectors.ShellPage, Selectors.ShellReady);
            }
            return data;
        }
    }

    // A list with a fixed height, and the main demo list, which scrolls inside a box of 65vh less the find bar
    // because it shows 50 rows a page. The column editor starts where the list's scroll box starts, so it must end
    // inside that box. In Comfortable, the 13 columns do not fit there: the column list must then scroll, and still
    // show a few rows. Measured 9 Dec at 1366 x 768: 292px on the height page, 256px on the main list.
    [Theory]
    [MemberData(nameof(LevelsAndDirections))]
    public async Task ColumnEditorStaysInsideTheList(string level, bool rightToLeft)
    {
        foreach (var path in new[] { Selectors.ListWithHeightPage, Selectors.ListPage })
        {
            await using var page = await DensityPage.OpenAsync(viewer, path, level, Selectors.ListReady, rightToLeft);
            await page.OpenColumnEditorAsync();
            var (belowList, belowScreen, columnList, columnListScrolls) = await page.ColumnEditorOverhangAsync();

            Assert.True(belowList <= 0.5, $"On {path}, the column editor ends {belowList}px below the list.");
            Assert.True(belowScreen <= 0.5, $"On {path}, the column editor ends {belowScreen}px below the screen.");
            Assert.True(columnList >= 100, $"On {path}, the column list is only {columnList}px tall.");
            if (level == "comfortable")
                Assert.True(columnListScrolls, $"On {path}, the column list does not scroll, so the test did not need the limit.");
        }
    }

    [Theory]
    [MemberData(nameof(LevelsAndDirections))]
    public async Task FieldLabelsSitAtTheStartAboveTheValue(string level, bool rightToLeft)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, level, Selectors.FormReady, rightToLeft);

        var problems = await page.LabelProblemsAsync("");
        Assert.True(problems.Length == 0, string.Join(Environment.NewLine, problems));
    }

    [Theory]
    [MemberData(nameof(PagesLevelsAndDirections))]
    public async Task NoTextIsCutOff(string level, bool rightToLeft, string path, string ready)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, level, ready, rightToLeft);

        var problems = await page.ClippedTextAsync();
        Assert.True(problems.Length == 0, string.Join(Environment.NewLine, problems));
    }

    [Theory]
    [MemberData(nameof(PagesLevelsAndDirections))]
    public async Task ThePageDoesNotScrollSideways(string level, bool rightToLeft, string path, string ready)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, level, ready, rightToLeft);

        Assert.Equal(0, await page.PageOverflowAsync());
    }

    [Theory]
    [InlineData("comfortable")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task StickyColumnsAndHeaderStayInPlace(string level) =>
        await AssertStickyColumnsStay(level, rightToLeft: false);

    // Found on 8 Dec 2026, already in Comfortable: MudBlazor 9.14 sets "left: 0" on sticky columns and ShiftList
    // set its offsets with "left", so in right to left the selection and ID columns scrolled away with the rest of
    // the row. ShiftList now writes inline-start offsets (fixStickyColumn in main.js).
    [Theory]
    [InlineData("comfortable")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task StickyColumnsAndHeaderStayInPlaceRightToLeft(string level) =>
        await AssertStickyColumnsStay(level, rightToLeft: true);

    private async Task AssertStickyColumnsStay(string level, bool rightToLeft)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady, rightToLeft);

        var problems = await page.StickyProblemsAsync(Baseline.StickyColumns);
        Assert.True(problems.Length == 0, string.Join(Environment.NewLine, problems));
    }
}
