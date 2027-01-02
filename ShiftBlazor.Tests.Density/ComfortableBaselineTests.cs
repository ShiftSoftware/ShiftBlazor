using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>Comfortable is today's look and must not change. A failure here means a density rule reaches Comfortable.</summary>
[Collection(ViewerCollection.Name)]
public class ComfortableBaselineTests(ViewerFixture viewer)
{
    private const double Tolerance = 0.5;

    [Theory]
    [InlineData(Selectors.AppBar, Baseline.AppBar)]
    [InlineData(Selectors.ListToolbar, Baseline.ListToolbar)]
    [InlineData(Selectors.FindBar, Baseline.FindBar)]
    [InlineData(Selectors.HeaderRow, Baseline.HeaderRow)]
    [InlineData(Selectors.Pager, Baseline.Pager)]
    [InlineData(Selectors.NavLink, Baseline.NavLink)]
    public async Task ListPageSizes(string selector, double expected)
    {
        foreach (var rightToLeft in new[] { false, true })
        {
            await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "comfortable", Selectors.ListReady, rightToLeft);

            Assert.Equal(expected, await page.HeightAsync(selector), Tolerance);
        }
    }

    [Fact]
    public async Task ListRows()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "comfortable", Selectors.ListReady);

        Assert.Equal(Baseline.ChipRow, await page.ChipRowAsync(), Tolerance);
        Assert.Equal(Baseline.ShortestRow, await page.ShortestRowAsync(), Tolerance);
        Assert.Equal(Baseline.RowsInFold, await page.RowsInFoldAsync());
    }

    // The file rows are not checked here: their height depends on whether Google's icon stylesheet has loaded yet
    // (38px with it, two lines without it). The bars and the row height that virtual scrolling expects do not.
    [Fact]
    public async Task FileExplorer()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FilesPage, "comfortable", Selectors.FilesReady);

        Assert.Equal(Baseline.FilesTitleBar, await page.HeightAsync(Selectors.FilesTitleBar), Tolerance);
        Assert.Equal(Baseline.FilesPathBar, await page.HeightAsync(Selectors.FilesPathBar), Tolerance);
        Assert.Equal(Baseline.FilesBottomBar, await page.HeightAsync(Selectors.FilesBottomBar), Tolerance);

        // At the top of the grid, the space under the drawn rows stands for the files that are not drawn yet, at the
        // row height that virtual scrolling expects for each.
        var itemSize = await page.Page.Locator(Selectors.FilesScrollBox).EvaluateAsync<double>(
            """
            (box, count) => {
                const drawn = box.querySelectorAll('tbody tr.mud-table-row').length;
                const spacer = [...box.querySelectorAll('tbody > tr')].at(-1).getBoundingClientRect().height;
                return spacer / (count - drawn);
            }
            """, Selectors.FilesCount);
        Assert.Equal(Baseline.FilesItemSize, itemSize, Tolerance);
    }

    [Fact]
    public async Task ExportSpinner()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "comfortable", Selectors.ListReady);
        await page.StartEndlessExportAsync();

        // offsetWidth and offsetHeight, not getBoundingClientRect: the spinner turns, and the box of a turned square is larger.
        Assert.Equal(Baseline.ExportSpinner, await page.Page.Locator(Selectors.ExportSpinner).EvaluateAsync<double>("e => e.offsetHeight"), Tolerance);
        Assert.Equal(Baseline.ExportSpinner, await page.Page.Locator(Selectors.ExportSpinner).EvaluateAsync<double>("e => e.offsetWidth"), Tolerance);
        Assert.True(await page.Page.Locator(Selectors.ExportSpinner).EvaluateAsync<bool>("e => e.classList.contains('pa-2')"),
            "The Comfortable export spinner lost its pa-2 class.");
    }

    [Theory]
    [InlineData("text-none", Baseline.TextField)]
    [InlineData("filled-none", Baseline.FilledField)]
    [InlineData("outlined-none", Baseline.OutlinedField)]
    [InlineData("outlined-dense", Baseline.OutlinedDense)]
    [InlineData("outlined-normal", Baseline.OutlinedNormal)]
    [InlineData("text-dense", Baseline.TextDense)]
    [InlineData("filled-dense", Baseline.FilledDense)]
    public async Task FieldHeights(string group, double expected)
    {
        foreach (var rightToLeft in new[] { false, true })
        {
            await using var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, "comfortable", Selectors.FormReady, rightToLeft);

            Assert.Equal(expected, await page.HeightAsync(Selectors.Field(group)), Tolerance);
        }
    }

    [Fact]
    public async Task FindBoxHeight()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "comfortable", Selectors.ListReady);

        Assert.Equal(Baseline.FindBox, await page.HeightAsync(Selectors.FindBox), Tolerance);
    }

    [Fact]
    public async Task SampleFormHeight()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, "comfortable", Selectors.FormReady);

        Assert.Equal(Baseline.SampleForm, await page.HeightAsync(Selectors.SampleForm), Tolerance);
    }

    [Fact]
    public async Task ColumnEditorRows()
    {
        foreach (var rightToLeft in new[] { false, true })
        {
            await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "comfortable", Selectors.ListReady, rightToLeft);
            await page.OpenColumnEditorAsync();
            var rows = await page.HeightsAsync(Selectors.ColumnEditorRow);
            var switches = await page.HeightsAsync(Selectors.ColumnEditorSwitch);

            // The header row, the selection row and at least one column row.
            Assert.True(rows.Length >= 3, $"The column editor has {rows.Length} rows.");
            Assert.Equal(Baseline.ColumnEditorHeaderRow, rows[0], Tolerance);
            Assert.All(rows.Skip(1), row => Assert.Equal(Baseline.ColumnEditorRow, row, Tolerance));
            Assert.NotEmpty(switches);
            Assert.All(switches, height => Assert.Equal(Baseline.ColumnEditorSwitch, height, Tolerance));
        }
    }

    // Check boxes and radio buttons keep 48px (32px with Dense), medium switches 38 × 58px, and the icon buttons in
    // fields 48px (C3.A2 changes them only in Balanced and Compact).
    [Fact]
    public async Task ChoicesAndFieldButtons()
    {
        foreach (var rightToLeft in new[] { false, true })
        {
            await using var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, "comfortable", Selectors.FormReady, rightToLeft);

            var choices = await page.HeightsAsync(".mud-checkbox > .mud-icon-button:not(.mud-checkbox-dense), .mud-radio > .mud-icon-button:not(.mud-radio-dense)");
            var denseChoices = await page.HeightsAsync(".mud-checkbox > .mud-checkbox-dense, .mud-radio > .mud-radio-dense");
            var switchHeights = await page.HeightsAsync(".mud-switch-span-medium");
            var switchWidths = await page.Page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('.mud-switch-span-medium')].map(e => e.getBoundingClientRect().width)");
            // The same buttons as the density rule reaches: not those inside a MudField (ShiftDateTimePicker), and not
            // small ones.
            var fieldButtons = await page.HeightsAsync("[data-density-group] .mud-input-adornment .mud-icon-button:not(.mud-field *, .mud-icon-button-size-small)");

            foreach (var (name, found) in new[] { ("check boxes and radios", choices), ("Dense ones", denseChoices), ("switches", switchHeights), ("field buttons", fieldButtons) })
                Assert.True(found.Length > 0, $"The form page has no {name}.");
            Assert.All(choices, h => Assert.Equal(Baseline.Choice, h, Tolerance));
            Assert.All(denseChoices, h => Assert.Equal(Baseline.DenseChoice, h, Tolerance));
            Assert.All(switchHeights, h => Assert.Equal(Baseline.SwitchHeight, h, Tolerance));
            Assert.All(switchWidths, w => Assert.Equal(Baseline.SwitchWidth, w, Tolerance));
            Assert.All(fieldButtons, h => Assert.Equal(Baseline.FieldButton, h, Tolerance));
        }
    }

    [Fact]
    public async Task TabHeight()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.SurfacesPage, "comfortable", Selectors.SurfacesReady);

        Assert.Equal(Baseline.Tab, await page.HeightAsync(Selectors.Tab), Tolerance);
    }
}
