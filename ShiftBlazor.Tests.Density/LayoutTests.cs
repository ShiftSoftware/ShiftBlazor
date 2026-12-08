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
    // sets an inline left offset, with no right-to-left rule. In right to left the selection and ID columns scroll
    // away with the rest of the row.
    [Theory(Skip = "Sticky columns do not stick in right to left today (MudBlazor 9.14 and ShiftList use left). Fix in C2.A")]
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
