using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// In Balanced and Compact, each part is as tall as its token and smaller than in Comfortable. The second check
/// matters: when a level does not set a token, the token falls back to the Comfortable value, and the part would
/// match it without anything getting smaller.
/// A test is skipped until the plan task that adds its rule; the skip reason names that task. Remove the skip in
/// the same change as the rule.
/// </summary>
[Collection(ViewerCollection.Name)]
public class TighterLevelTests(ViewerFixture viewer)
{
    private const double Tolerance = 0.5;
    private const double RowTolerance = 0.01;
    private const double Minimum = 24;

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task AppBarIsTheAppBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.AppBar, Tokens.AppBar, Baseline.AppBar);

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task FindBarIsTheFindBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.FindBar, Tokens.FindBar, Baseline.FindBar);

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task ListToolbarIsTheBarToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.ListToolbar, Tokens.Bar, Baseline.ListToolbar);

    [Theory]
    [InlineData("balanced", Selectors.ListPage)]
    [InlineData("compact", Selectors.ListPage)]
    [InlineData("balanced", Selectors.ListWithButtonsPage)]
    [InlineData("compact", Selectors.ListWithButtonsPage)]
    [InlineData("balanced", Selectors.ListWithContentPage)]
    [InlineData("compact", Selectors.ListWithContentPage)]
    public async Task EveryRowIsTheRowToken(string level, string path)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, level, Selectors.ListReady);
        var row = await page.TokenPixelsAsync(Tokens.Row);

        // Each variant page must really have its content, or this test would check plain rows twice.
        if (path == Selectors.ListWithButtonsPage)
            Assert.True(await page.Page.Locator(Selectors.RowButton).CountAsync() > 0, "The list has no View or Print buttons.");
        if (path == Selectors.ListWithContentPage)
        {
            Assert.True(await page.Page.Locator(Selectors.RowBodyText).CountAsync() > 0, "The list has no body2 text in its rows.");
            Assert.True(await page.Page.Locator(Selectors.RowSpinner).CountAsync() > 0, "The list has no spinner in its rows.");
        }

        // Rows with chips, buttons or body text must not grow: every row has the same height, so virtual scrolling
        // can count rows. Exactly, not within half a pixel: body2 text once made rows 25.02px, and over 500 rows
        // that is 10px. Chrome lays out in steps of 1/64px, so 0.01px means "equal". If a new Chrome version
        // rounds differently and this fails, look at it: the virtual scrolling would be off by the same amount.
        Assert.True(row < Baseline.ShortestRow, $"The row token is {row}px, not smaller than Comfortable.");
        Assert.Equal(row, await page.TallestRowAsync(), RowTolerance);
        Assert.Equal(row, await page.ShortestRowAsync(), RowTolerance);
        Assert.Equal(row, await page.HeightAsync(Selectors.HeaderRow), RowTolerance);

        // The grid's empty footer row adds nothing under the last row. It once got the row height.
        Assert.Equal(0, await page.Page.Locator(Selectors.TableFoot).EvaluateAsync<double>("e => e.getBoundingClientRect().height"), RowTolerance);
    }

    // The file explorer (detailed view): its three bars are the bar and find bar tokens, its header and every file
    // row are exactly one row token (the file icons too fit), and its empty footer adds nothing. The icons come from
    // Google's icon font and stylesheet, on the internet. The rows must not depend on them: with them blocked, as on
    // an offline machine or behind a firewall, the rows are still the token.
    [Theory]
    [InlineData("balanced", false, false)]
    [InlineData("compact", false, false)]
    [InlineData("balanced", true, false)]
    [InlineData("compact", true, false)]
    [InlineData("balanced", false, true)]
    [InlineData("compact", false, true)]
    public async Task FileExplorerIsTheTokens(string level, bool rightToLeft, bool blockGoogleFonts)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FilesPage, level, Selectors.FilesReady, rightToLeft, blockGoogleFonts: blockGoogleFonts);
        var row = await page.TokenPixelsAsync(Tokens.Row);
        var bar = await page.TokenPixelsAsync(Tokens.Bar);

        Assert.Equal(bar, await page.HeightAsync(Selectors.FilesTitleBar), Tolerance);
        Assert.Equal(await page.TokenPixelsAsync(Tokens.FindBar), await page.HeightAsync(Selectors.FilesPathBar), Tolerance);
        Assert.Equal(bar, await page.HeightAsync(Selectors.FilesBottomBar), Tolerance);

        Assert.Equal(row, await page.TallestRowAsync(), RowTolerance);
        Assert.Equal(row, await page.ShortestRowAsync(), RowTolerance);
        Assert.Equal(row, await page.HeightAsync(Selectors.HeaderRow), RowTolerance);
        Assert.Equal(0, await page.Page.Locator(Selectors.TableFoot).EvaluateAsync<double>("e => e.getBoundingClientRect().height"), RowTolerance);

        var iconsOutside = await page.Page.EvaluateAsync<int>(
            """
            selector => [...document.querySelectorAll(selector)].filter(i => {
                const b = i.getBoundingClientRect(), c = i.closest('td').getBoundingClientRect();
                return b.top < c.top - 0.5 || b.bottom > c.bottom + 0.5;
            }).length
            """, Selectors.FileIcon);
        Assert.True(await page.Page.Locator(Selectors.FileIcon).CountAsync() > 0, "The file explorer shows no file icons.");
        Assert.Equal(0, iconsOutside);
    }

    // The file explorer's grid scrolls by the row token: its scroll area is the header and one row token for each
    // file, and after a jump far down a row covers the top of the box (no blank space). This is a check of the whole
    // result. The row height that virtual scrolling starts from is checked exactly in a unit test
    // (FileExplorerDensityTests), because after each scroll Blazor's Virtualize measures the drawn rows and uses
    // that instead, which can hide a wrong start value here.
    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task FileExplorerScrollsByTheRowToken(string level)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FilesPage, level, Selectors.FilesReady);
        var row = await page.TokenPixelsAsync(Tokens.Row);

        var scrollHeight = await page.Page.Locator(Selectors.FilesScrollBox).EvaluateAsync<double>("e => e.scrollHeight");
        Assert.Equal(row + Selectors.FilesCount * row, scrollHeight, Tolerance);

        // The header is not sticky, so after the jump it is out of view, and a row must start at or above the top of
        // the box. Waits up to 10 seconds for the rows to be drawn; the test fails if they never cover the top.
        await page.Page.Locator(Selectors.FilesScrollBox).EvaluateAsync("e => e.scrollTop = 3000");
        await page.Page.WaitForFunctionAsync(
            """
            selector => {
                const box = document.querySelector(selector), top = box.getBoundingClientRect().top;
                return [...box.querySelectorAll('tbody tr.mud-table-row')].map(r => r.getBoundingClientRect())
                    .some(b => b.top <= top + 0.5 && b.bottom > top + 0.5);
            }
            """, Selectors.FilesScrollBox, new() { Timeout = 10_000 });
    }

    // Selecting rows and finding text change what the rows show (checked boxes, fewer rows, a match count in the find
    // bar), but no row, no header and no bar may change its height. The checkboxes stay inside their rows.
    [Theory]
    [InlineData("balanced", false)]
    [InlineData("compact", false)]
    [InlineData("balanced", true)]
    [InlineData("compact", true)]
    public async Task SelectionAndFindKeepEveryHeight(string level, bool rightToLeft)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady, rightToLeft);
        var row = await page.TokenPixelsAsync(Tokens.Row);

        await page.Page.Locator(".mud-table-head .mud-checkbox").First.ClickAsync();
        await page.Page.Locator(".mud-table-body tr.mud-table-row .mud-checkbox input:checked").First.WaitForAsync(new() { State = Microsoft.Playwright.WaitForSelectorState.Attached });
        await page.Page.Locator(".shift-list-find input").FillAsync("Basra");
        await page.Page.Locator(".shift-list-find-count").WaitForAsync();

        // The rows measured below are found rows that are still selected, not plain rows.
        Assert.True(await page.Page.Locator(".mud-table-body tr.mud-table-row .mud-checkbox input:checked").CountAsync() > 0,
            "No row is selected after the find.");
        Assert.Contains("Basra", await page.Page.Locator(".mud-table-body tr.mud-table-row").First.InnerTextAsync());

        Assert.Equal(row, await page.TallestRowAsync(), RowTolerance);
        Assert.Equal(row, await page.ShortestRowAsync(), RowTolerance);
        Assert.Equal(row, await page.HeightAsync(Selectors.HeaderRow), RowTolerance);
        Assert.Equal(await page.TokenPixelsAsync(Tokens.FindBar), await page.HeightAsync(Selectors.FindBar), Tolerance);
        Assert.Equal(await page.TokenPixelsAsync(Tokens.Bar), await page.HeightAsync(Selectors.ListToolbar), Tolerance);

        var outside = await page.Page.EvaluateAsync<double>(
            """
            () => Math.max(0, ...[...document.querySelectorAll('.mud-table-body tr.mud-table-row .mud-checkbox .mud-icon-button')]
                .map(b => { const c = b.getBoundingClientRect(), r = b.closest('tr').getBoundingClientRect();
                            return Math.max(r.top - c.top, c.bottom - r.bottom); }))
            """);
        Assert.True(outside <= Tolerance, $"A checkbox reaches {outside}px outside its row.");
    }

    // While a file is made, a spinner replaces the export button. It takes the button's place exactly: the same size
    // and the same centre, with a circle as wide as the button's icon. So no other toolbar button moves, and the bar
    // keeps its height. The spinner turns, and the box of a turned square is larger than the square. So the test
    // stops the turning (at its start, where it is not turned) before it measures the spinner.
    [Theory]
    [InlineData("balanced", false)]
    [InlineData("compact", false)]
    [InlineData("balanced", true)]
    [InlineData("compact", true)]
    public async Task ExportSpinnerTakesTheButtonPlace(string level, bool rightToLeft)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady, rightToLeft);

        // Each visible toolbar control as "name centre-x,centre-y widthxheight". The toolbar also has the "more"
        // button of its overflow menu. CSS moves it far off the screen while the buttons fit, so it is left out.
        const string Controls =
            """
            exportButton => [...document.querySelectorAll('.shift-toolbar-header button, .shift-toolbar-header .mud-progress-circular')]
                .map(e => ({ e, b: e.getBoundingClientRect() }))
                .filter(({ b }) => b.width > 0 && b.right > 0 && b.left < innerWidth)
                .map(({ e, b }) => {
                    const r = v => Math.round(v * 10) / 10;
                    const name = e.matches('.mud-progress-circular') || e.matches(exportButton) ? 'export' : e.getAttribute('aria-label') ?? e.className;
                    return `${name} ${r(b.left + b.width / 2)},${r(b.top + b.height / 2)} ${e.offsetWidth}x${e.offsetHeight}`;
                })
            """;
        var icon = await page.Page.Locator($"{Selectors.ExportButton} svg").EvaluateAsync<double>("e => e.getBoundingClientRect().width");
        var before = await page.Page.EvaluateAsync<string[]>(Controls, Selectors.ExportButton);

        await page.StartEndlessExportAsync();
        await page.Page.Locator(Selectors.ExportSpinner).EvaluateAsync(
            "e => e.getAnimations({ subtree: true }).forEach(a => { a.pause(); a.currentTime = 0; })");

        var during = await page.Page.EvaluateAsync<string[]>(Controls, Selectors.ExportButton);
        var circle = await page.Page.Locator($"{Selectors.ExportSpinner} svg").EvaluateAsync<double>("e => parseFloat(getComputedStyle(e).width)");

        Assert.Contains(before, c => c.StartsWith("export "));
        Assert.Equal(before, during);
        Assert.Equal(icon, circle, Tolerance);
        Assert.Equal(await page.TokenPixelsAsync(Tokens.Bar), await page.HeightAsync(Selectors.ListToolbar), Tolerance);
    }

    // Body text (MudText body1 or body2) in a row has the text size and line height of the other text in the row.
    // The line height is what makes this check mean something in Balanced: there body2 text is already 14px, like
    // the cells, but MudBlazor's line height for it is 20.02px, not the cell's 20px.
    [Theory]
    [InlineData("balanced", Selectors.RowBodyText)]
    [InlineData("compact", Selectors.RowBodyText)]
    [InlineData("balanced", Selectors.RowBody1Text)]
    [InlineData("compact", Selectors.RowBody1Text)]
    public async Task BodyTextInRowsIsTheCellText(string level, string text)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListWithContentPage, level, Selectors.ListReady);

        var problems = await page.Page.EvaluateAsync<string[]>(
            """
            selector => [...document.querySelectorAll(selector)].flatMap(text => {
                const own = getComputedStyle(text), cell = getComputedStyle(text.closest('.mud-table-cell'));
                return own.fontSize === cell.fontSize && own.lineHeight === cell.lineHeight ? []
                    : [`"${text.textContent.trim()}" is ${own.fontSize} / ${own.lineHeight}, the cell ${cell.fontSize} / ${cell.lineHeight}`];
            })
            """, text);

        Assert.True(await page.Page.Locator(text).CountAsync() > 0, $"The list has no {text}.");
        Assert.Equal(await page.TokenPixelsAsync(Tokens.DataFont), await page.Page.EvaluateAsync<double>(
            "selector => parseFloat(getComputedStyle(document.querySelector(selector).closest('.mud-table-cell')).fontSize)", text), Tolerance);
        Assert.Empty(problems);
    }

    // The demo list scrolls inside a box of 65% of the screen height, less the find bar: 463px at 1366 x 768 with
    // a 36px find bar. Under the header row, that box holds 17 rows of 25px in Compact, where Comfortable holds 9.
    // The Balanced values are not final (C0.A3), so Balanced only has to show more rows than Comfortable. The plan's
    // 17 and 20 rows were measured on a list without its own scroll box, where the whole screen height counts.
    [Fact]
    public async Task CompactShows17RowsInTheFold()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "compact", Selectors.ListReady);

        Assert.Equal(17, await page.RowsInFoldAsync());
    }

    [Fact]
    public async Task BalancedShowsMoreRowsInTheFold()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "balanced", Selectors.ListReady);

        Assert.True(await page.RowsInFoldAsync() > Baseline.RowsInFold);
    }

    // The column editor is a popover outside the list (plan step C2.B1). Every row of it is one row token tall.
    // Its switches stay 24px or more to click and stay inside their rows: a switch that reaches into the next row
    // can take that row's clicks, and one below the last row makes the column list scroll.
    [Theory]
    [InlineData("balanced", false)]
    [InlineData("compact", false)]
    [InlineData("balanced", true)]
    [InlineData("compact", true)]
    public async Task ColumnEditorRowsAreTheRowToken(string level, bool rightToLeft)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady, rightToLeft);
        var row = await page.TokenPixelsAsync(Tokens.Row);
        await page.OpenColumnEditorAsync();
        var rows = await page.HeightsAsync(Selectors.ColumnEditorRow);
        var switches = await page.HeightsAsync(Selectors.ColumnEditorSwitch);
        var outside = await page.OutsideContainerAsync(Selectors.ColumnEditorSwitch, ".d-flex.flex-row");

        // The header row, the selection row and at least one column row.
        Assert.True(rows.Length >= 3, $"The column editor has {rows.Length} rows.");
        Assert.True(row < Baseline.ColumnEditorRow, $"The row token is {row}px, not smaller than the editor's column rows in Comfortable.");
        Assert.All(rows, height => Assert.Equal(row, height, Tolerance));
        Assert.NotEmpty(switches);
        Assert.All(switches, height => Assert.True(height >= Minimum - Tolerance, $"A switch is {height}px tall, less than {Minimum}px to click."));
        Assert.True(outside.Length == 0, $"Switches reach outside their rows: {string.Join(", ", outside)}");
    }

    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task PagerIsThePagerToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.Pager, Tokens.Pager, Baseline.Pager);

    [Theory(Skip = "C4.A3 adds the nav link rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task NavLinkIsTheNavLinkToken(string level) =>
        await AssertHeightIsToken(level, Selectors.ListPage, Selectors.ListReady, Selectors.NavLink, Tokens.NavLink, Baseline.NavLink);

    [Theory(Skip = "C4.C1 adds the tab rule")]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task TabIsTheTabToken(string level) =>
        await AssertHeightIsToken(level, Selectors.SurfacesPage, Selectors.SurfacesReady, Selectors.Tab, Tokens.Tab, Baseline.Tab);

    [Theory]
    [InlineData("balanced", "outlined-none", Baseline.OutlinedField)]
    [InlineData("balanced", "filled-none", Baseline.FilledField)]
    [InlineData("balanced", "text-none", Baseline.TextField)]
    [InlineData("balanced", "outlined-dense", Baseline.OutlinedDense)]
    [InlineData("compact", "outlined-none", Baseline.OutlinedField)]
    [InlineData("compact", "filled-none", Baseline.FilledField)]
    [InlineData("compact", "text-none", Baseline.TextField)]
    [InlineData("compact", "outlined-dense", Baseline.OutlinedDense)]
    public async Task FieldIsTheControlToken(string level, string group, double comfortable) =>
        await AssertHeightIsToken(level, Selectors.FormPage, Selectors.FormReady, Selectors.Field(group), Tokens.Control, comfortable);

    // Every field on the form page, in every variant, margin and state, with Arabic, Kurdish and Russian text: one
    // control token tall (a multi-line field one text line more for each extra line), its label in place and its
    // start icon on the text line (C3.A1).
    [Theory]
    [InlineData("balanced", false)]
    [InlineData("balanced", true)]
    [InlineData("compact", false)]
    [InlineData("compact", true)]
    public async Task EveryFieldFollowsTheControlToken(string level, bool rightToLeft)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, level, Selectors.FormReady, rightToLeft);

        var problems = await page.FieldProblemsAsync(await page.TokenPixelsAsync(Tokens.Control), FieldButton, await page.TokenPixelsAsync(Tokens.TargetMin));
        Assert.True(problems.Length == 0, string.Join(Environment.NewLine, problems));
    }

    // Icon buttons in fields: a 24px icon with 4px padding (density.css, C3.A2). MudBlazor's are 48px.
    private const double FieldButton = 32;

    // Check boxes and radio buttons: MudBlazor's Dense size, a 24px icon with 4px padding, with or without Dense.
    // Medium switches are as tall (C3.A2).
    private const double Choice = 32;

    // Check boxes, radio buttons and switches are 32px, not taller than a field, in both directions; a switch keeps
    // its track and thumb and moves its thumb to the right side (C3.A2).
    [Theory]
    [InlineData("balanced", false)]
    [InlineData("balanced", true)]
    [InlineData("compact", false)]
    [InlineData("compact", true)]
    public async Task ChoicesAreTheDenseSize(string level, bool rightToLeft)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, level, Selectors.FormReady, rightToLeft);

        var control = await page.TokenPixelsAsync(Tokens.Control);
        Assert.True(Choice <= control, "A choice would be taller than a field.");
        var problems = await page.ChoiceProblemsAsync(Choice, control);
        Assert.True(problems.Length == 0, string.Join(Environment.NewLine, problems));
    }

    // The icon buttons in fields are smaller, but each icon stays exactly where it is in Comfortable, at the start and
    // at the end of a field, in both directions (C3.A2).
    [Theory]
    [InlineData("balanced", false)]
    [InlineData("balanced", true)]
    [InlineData("compact", false)]
    [InlineData("compact", true)]
    public async Task FieldButtonIconsStayInPlace(string level, bool rightToLeft)
    {
        Dictionary<string, double> comfortable, tighter;
        await using (var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, "comfortable", Selectors.FormReady, rightToLeft))
            comfortable = await page.FieldButtonIconPositionsAsync();
        await using (var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, level, Selectors.FormReady, rightToLeft))
            tighter = await page.FieldButtonIconPositionsAsync();

        // Buttons at both sides, or the check would miss one.
        Assert.Contains(comfortable.Keys, k => k.EndsWith(" start"));
        Assert.Contains(comfortable.Keys, k => k.EndsWith(" end"));
        Assert.Equal(comfortable.Keys.Order(), tighter.Keys.Order());
        var moved = comfortable.Where(c => Math.Abs(c.Value - tighter[c.Key]) > Tolerance)
            .Select(c => $"{c.Key}: {tighter[c.Key]:0.0}px from the side, {c.Value:0.0}px in Comfortable").ToArray();
        Assert.True(moved.Length == 0, string.Join(Environment.NewLine, moved));
    }

    // The find box keeps its own size from main.css: the control token would make it 37px in Balanced, taller
    // than the 36px find bar.
    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task FindBoxKeepsItsOwnSize(string level)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady);

        Assert.Equal(Baseline.FindBox, await page.HeightAsync(Selectors.FindBox), Tolerance);
    }

    // The plan measured a 14-field form at 708px today, 533px in Balanced and 501px in Compact. The demo form has a
    // different layout, so the test keeps the same shares of the Comfortable height, within 5% (milestone C3.M).
    [Theory(Skip = "C3.C adds the form rules")]
    [InlineData("balanced", 533.0 / 708)]
    [InlineData("compact", 501.0 / 708)]
    public async Task SampleFormShrinksAsPlanned(string level, double share)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.FormPage, level, Selectors.FormReady);
        var expected = Baseline.SampleForm * share;

        Assert.InRange(await page.HeightAsync(Selectors.SampleForm), expected * 0.95, expected * 1.05);
    }

    private async Task AssertHeightIsToken(string level, string path, string ready, string selector, string token, double comfortable)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, level, ready);
        var height = await page.HeightAsync(selector);

        Assert.True(height < comfortable - Tolerance, $"{selector} is {height}px in {level}, not smaller than {comfortable}px in Comfortable.");
        Assert.Equal(await page.TokenPixelsAsync(token), height, Tolerance);
    }
}
