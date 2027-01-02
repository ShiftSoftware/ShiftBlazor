using Microsoft.Playwright;
using System.Globalization;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>One density demo page, open in its own browser context at the size the density plan measures.</summary>
public sealed class DensityPage : IAsyncDisposable
{
    // The screen size of the plan's measurements (PLAN.md, the table at the top).
    public const int Width = 1366;
    public const int Height = 768;

    private readonly IBrowserContext Context;
    public IPage Page { get; }

    private DensityPage(IBrowserContext context, IPage page)
    {
        Context = context;
        Page = page;
    }

    /// <param name="path">For example "density/list".</param>
    /// <param name="level">"comfortable", "balanced" or "compact".</param>
    /// <param name="readySelector">An element that is there only after the page has drawn its content.</param>
    /// <param name="rightToLeft">Open the page in the Viewer's "English RTL" language, which is right to left.</param>
    /// <param name="touch">Open the page as a touch screen, where the main pointer is coarse.</param>
    /// <param name="blockGoogleFonts">Block Google's fonts and their stylesheets, as an offline machine or a firewall
    /// does. The file explorer's icons come from there.</param>
    public static async Task<DensityPage> OpenAsync(ViewerFixture viewer, string path, string level, string readySelector, bool rightToLeft = false, bool touch = false, bool blockGoogleFonts = false)
    {
        // A new context has empty local storage, so every page starts with the same settings (language, drawer).
        var context = await viewer.Browser.NewContextAsync(new()
        {
            ViewportSize = new() { Width = Width, Height = Height },
            HasTouch = touch,
            IsMobile = touch,
        });

        if (blockGoogleFonts)
        {
            await context.RouteAsync("https://fonts.googleapis.com/**", route => route.AbortAsync());
            await context.RouteAsync("https://fonts.gstatic.com/**", route => route.AbortAsync());
        }

        // ShiftBlazor reads the language from its settings in local storage when the app starts.
        if (rightToLeft)
            await context.AddInitScriptAsync(
                """
                localStorage.setItem('ShiftSettings', JSON.stringify({ Language: { CultureName: 'en-US', Label: 'English RTL', RTL: true } }));
                """);

        var page = await context.NewPageAsync();

        var query = level == "comfortable" ? "" : $"?density={level}";
        await page.GotoAsync($"{viewer.BaseUrl}/{path}{query}");
        await page.WaitForSelectorAsync(readySelector, new() { Timeout = 60_000 });

        if (rightToLeft)
            await page.WaitForSelectorAsync(".mud-application-layout-rtl", new() { Timeout = 10_000 });

        return new DensityPage(context, page);
    }

    /// <summary>
    /// Clicks the list's export button and keeps the export running, so the spinner that replaces the button stays.
    /// The page's tableExport function (main.js) would make the file in a worker and then hide the spinner; here it
    /// does nothing, so no file is made and the spinner never goes away.
    /// </summary>
    public async Task StartEndlessExportAsync()
    {
        await Page.EvaluateAsync("() => { window.tableExport = () => {}; }");
        await Page.Locator(Selectors.ExportButton).ClickAsync();
        await Page.Locator(Selectors.ExportSpinner).WaitForAsync();
    }

    /// <summary>The height in pixels of the first visible element that matches the selector.</summary>
    public async Task<double> HeightAsync(string selector)
    {
        var height = await Page.EvaluateAsync<double?>(
            """
            selector => {
                const element = [...document.querySelectorAll(selector)].find(e => e.getBoundingClientRect().height > 0);
                return element ? element.getBoundingClientRect().height : null;
            }
            """, selector);

        return height ?? throw new InvalidOperationException($"No visible element matches {selector}.");
    }

    // The list's data rows. Virtual scrolling adds spacer rows without the mud-table-row class, so those are left out.
    private const string RowHeights =
        "() => [...document.querySelectorAll('.mud-table-body tr.mud-table-row')].map(r => r.getBoundingClientRect()).filter(b => b.height > 0)";

    public async Task<double> TallestRowAsync() =>
        (await Page.EvaluateAsync<double[]>($"() => ({RowHeights})().map(b => b.height)")).Max();

    /// <summary>The lowest row that has tag chips: a chip row with no wrapped text.</summary>
    public async Task<double> ChipRowAsync() =>
        (await Page.EvaluateAsync<double[]>(
            "() => [...document.querySelectorAll('.mud-table-body tr.mud-table-row')].filter(r => r.querySelector('.mud-chip')).map(r => r.getBoundingClientRect().height).filter(h => h > 0)"))
        .Min();

    public async Task<double> ShortestRowAsync() =>
        (await Page.EvaluateAsync<double[]>($"() => ({RowHeights})().map(b => b.height)")).Min();

    /// <summary>
    /// How many data rows a user sees without scrolling: fully inside the list's scroll box, below its header, and
    /// on screen. Virtual scrolling draws extra rows below the box, so the screen edge alone counts too many.
    /// </summary>
    public Task<int> RowsInFoldAsync() =>
        Page.EvaluateAsync<int>(
            $$"""
            () => {
                const box = document.querySelector('.mud-table-container').getBoundingClientRect();
                const header = document.querySelector('.mud-table-head').getBoundingClientRect();
                const bottom = Math.min(box.bottom, innerHeight);
                return ({{RowHeights}})().filter(b => b.top >= header.bottom - 0.5 && b.bottom <= bottom + 0.5).length;
            }
            """);

    /// <summary>
    /// Every visible element a user can click or focus that is narrower or lower than <paramref name="minimum"/> px,
    /// described as "kind name width×height", for example "button[Remove] 16×16".
    /// </summary>
    public Task<string[]> SmallTargetsAsync(double minimum) =>
        Page.EvaluateAsync<string[]>(
            """
            minimum => {
                const targets = 'button, a[href], input:not([type=hidden]), select, textarea, '
                    + '[role=button], [role=checkbox], [role=radio], [role=switch], [role=tab], [role=menuitem], '
                    + '[tabindex]:not([tabindex="-1"])';
                // The kind keeps the element's first MudBlazor class, so a chip's close button and an alert's close
                // button are different kinds even though both are called "Close".
                const describe = e => {
                    const name = e.getAttribute('aria-label') || e.getAttribute('title') || e.textContent.trim().slice(0, 30);
                    // The most telling class: one like mud-chip-close-button, else the first MudBlazor class.
                    const classes = [...e.classList].filter(c => c.startsWith('mud-'));
                    const kind = classes.find(c => c.endsWith('-button') && c !== 'mud-icon-button') || classes[0] || '';
                    return `${e.getAttribute('role') || e.tagName.toLowerCase()}.${kind}[${name}]`;
                };
                const small = [];
                for (const e of document.querySelectorAll(targets)) {
                    // Hidden elements are skipped. A visible element with no width or no height is reported as small.
                    if (!e.checkVisibility({ visibilityProperty: true })) continue;
                    const box = e.getBoundingClientRect();
                    if (box.width === 0 && box.height === 0) continue;
                    if (box.width < minimum - 0.5 || box.height < minimum - 0.5)
                        small.push(`${describe(e)} ${Math.round(box.width)}x${Math.round(box.height)}`);
                }
                return small;
            }
            """, minimum);

    /// <summary>
    /// Text that is cut off: cut at the top or bottom, or cut at the side without "…". Also input boxes lower than
    /// their text. Each entry is "what [text]: problem".
    /// </summary>
    public Task<string[]> ClippedTextAsync() =>
        Page.EvaluateAsync<string[]>(
            """
            () => {
                const parts = '.mud-input-label, .mud-nav-link-text, .mud-button-label, .mud-tab, .mud-chip-content, '
                    + '.mud-table-cell, .mud-alert-message, .mud-list-item-text, .mud-typography, .mud-input-slot, '
                    + '.mud-toolbar, .mud-table-pagination-caption, .mud-select-input';
                const hides = value => value === 'hidden' || value === 'clip';
                const name = e => `${[...e.classList].find(c => c.startsWith('mud-')) || e.tagName.toLowerCase()}[${(e.value || e.textContent).trim().slice(0, 25)}]`;
                const problems = [];
                for (const e of document.querySelectorAll(parts)) {
                    const box = e.getBoundingClientRect();
                    const style = getComputedStyle(e);
                    if (box.width === 0 || box.height === 0 || style.visibility === 'hidden') continue;
                    if ((e.value || e.textContent).trim() === '') continue;
                    // A closed (icons only) drawer hides its menu text on purpose.
                    if (e.closest('.mud-drawer--closed')) continue;
                    if (hides(style.overflowY) && e.scrollHeight > e.clientHeight + 1)
                        problems.push(`${name(e)}: cut at the top or bottom (${e.scrollHeight} > ${e.clientHeight})`);
                    if (hides(style.overflowX) && style.textOverflow !== 'ellipsis' && e.scrollWidth > e.clientWidth + 1)
                        problems.push(`${name(e)}: cut at the side without … (${e.scrollWidth} > ${e.clientWidth})`);
                    // An ancestor that hides overflow can cut the text too.
                    for (let parent = e.parentElement; parent && parent !== document.body; parent = parent.parentElement) {
                        const parentStyle = getComputedStyle(parent);
                        const cutsY = hides(parentStyle.overflowY), cutsX = hides(parentStyle.overflowX);
                        if (!cutsX && !cutsY) continue;
                        const outer = parent.getBoundingClientRect();
                        if (cutsY && (box.top < outer.top - 1 || box.bottom > outer.bottom + 1)) {
                            problems.push(`${name(e)}: cut at the top or bottom by ${[...parent.classList].find(c => c.startsWith('mud-')) || parent.tagName.toLowerCase()}`);
                            break;
                        }
                        if (cutsX && style.textOverflow !== 'ellipsis' && (box.left < outer.left - 1 || box.right > outer.right + 1)) {
                            problems.push(`${name(e)}: cut at the side by ${[...parent.classList].find(c => c.startsWith('mud-')) || parent.tagName.toLowerCase()}`);
                            break;
                        }
                    }
                    if (e.tagName === 'INPUT') {
                        const inner = e.clientHeight - parseFloat(style.paddingTop) - parseFloat(style.paddingBottom);
                        if (inner + 0.5 < parseFloat(style.fontSize))
                            problems.push(`${name(e)}: the box (${inner}px) is lower than the text (${style.fontSize})`);
                    }
                }
                return [...new Set(problems)];
            }
            """);

    /// <summary>
    /// Floating labels of fields that have a value, in the groups whose data-density-group starts with
    /// <paramref name="groupPrefix"/> ("" for all): each label must be inside its field, start at the field's start
    /// side (left, or right in right to left), and end above the value's text.
    /// </summary>
    public async Task<string[]> LabelProblemsAsync(string groupPrefix)
    {
        var result = await Page.EvaluateAsync<string[]>(
            """
            prefix => {
                const problems = [];
                let checkedLabels = 0;
                // [attr^=''] matches nothing, so an empty prefix needs the plain attribute selector.
                const groups = prefix === '' ? '[data-density-group]' : `[data-density-group^='${prefix}']`;
                for (const group of document.querySelectorAll(groups)) {
                    for (const control of group.querySelectorAll('.mud-input-control')) {
                        const label = control.querySelector('label.mud-input-label');
                        const input = control.querySelector('input:not([type=hidden]), textarea');
                        if (!label || !input || input.value === '') continue;

                        checkedLabels++;
                        const where = `${group.dataset.densityGroup} [${label.textContent.trim().slice(0, 25)}]`;
                        const field = control.querySelector('.mud-input').getBoundingClientRect();
                        const text = label.getBoundingClientRect();
                        const inputBox = input.getBoundingClientRect();
                        const inputStyle = getComputedStyle(input);
                        const textTop = inputBox.top + parseFloat(inputStyle.paddingTop);
                        const rightToLeft = getComputedStyle(control).direction === 'rtl';

                        if (text.left < field.left - 1 || text.right > field.right + 1)
                            problems.push(`${where}: the label goes outside the field`);
                        const fromStart = rightToLeft ? field.right - text.right : text.left - field.left;
                        if (fromStart > 16)
                            problems.push(`${where}: the label starts ${Math.round(fromStart)}px from the field's start side`);
                        if (text.bottom > textTop + 1)
                            problems.push(`${where}: the label covers the value (${Math.round(text.bottom)} > ${Math.round(textTop)})`);
                    }
                }
                return [String(checkedLabels), ...problems];
            }
            """, groupPrefix);

        // A check that finds no label would pass without checking anything.
        if (int.Parse(result[0]) == 0)
            return [$"no field label found in the groups that start with \"{groupPrefix}\""];

        return result[1..];
    }

    /// <summary>
    /// Every MudBlazor field on the page that is not built inside a MudField (C3.B1 adapts those): the field without its
    /// helper text must be <paramref name="control"/> px tall, one text line more for each line after the first of a
    /// multi-line field. A one-line input must fill the whole field height, so the part a user clicks is as tall as
    /// the field (and the number field's up and down buttons, half of it each, are as big as they can be). A resting label
    /// (empty field) must have the input's text size and sit in the middle of an outlined or filled box, or on the text
    /// line of a text field. A shrunk label must keep the 1rem text size that MudBlazor scales to 12px, and sit across
    /// the top border (outlined), at the top of the box (filled) or at the top of the field (text). A plain icon at the
    /// start must sit on the text line. An icon button in the field (a picker's button, the autocomplete arrow) must
    /// be <paramref name="fieldButton"/> px, between the target-min token and the field height, sit in the middle and
    /// inside the box of an outlined or filled field, and on the text line of a text field (C3.A2).
    /// </summary>
    public async Task<string[]> FieldProblemsAsync(double control, double fieldButton, double targetMin)
    {
        var result = await Page.EvaluateAsync<string[]>(
            """
            ([control, fieldButton, targetMin]) => {
                const problems = [];
                let checkedFields = 0, restingLabels = 0, shrunkLabels = 0, fieldButtons = 0, startIcons = 0;
                const rem = parseFloat(getComputedStyle(document.documentElement).fontSize);
                const middle = r => (r.top + r.bottom) / 2;
                for (const group of document.querySelectorAll('[data-density-group]')) {
                    group.querySelectorAll('.mud-input-control').forEach((c, i) => {
                        const container = c.querySelector(':scope > .mud-input-control-input-container');
                        const field = container?.querySelector(':scope > .mud-input');
                        const input = field?.querySelector(':scope > input:not([type=hidden]), :scope > div.mud-input-slot, :scope > textarea');
                        if (!input || c.matches('.mud-field, .mud-field *')) return;

                        checkedFields++;
                        const where = `${group.dataset.densityGroup} #${i}`;
                        const label = container.querySelector(':scope > label.mud-input-label');
                        // A multi-line field has one more text line for each line after the first.
                        let expected = control;
                        if (input.matches('textarea')) expected += (input.rows - 1) * parseFloat(getComputedStyle(field).lineHeight);
                        const height = container.getBoundingClientRect().height;
                        if (Math.abs(height - expected) > 0.5)
                            problems.push(`${where}: the field is ${height.toFixed(1)}px, not ${expected.toFixed(1)}px`);

                        const box = field.getBoundingClientRect();
                        const inputBox = input.getBoundingClientRect();
                        if (!input.matches('textarea') && Math.abs(inputBox.height - height) > 0.5)
                            problems.push(`${where}: the input is ${inputBox.height.toFixed(1)}px, not the whole field (${height.toFixed(1)}px)`);
                        const inputStyle = getComputedStyle(input);
                        const line = { top: inputBox.top + parseFloat(inputStyle.paddingTop), bottom: inputBox.bottom - parseFloat(inputStyle.paddingBottom) };

                        if (label) {
                            const labelSize = parseFloat(getComputedStyle(label).fontSize);
                            const shrunk = field.classList.contains('mud-shrink') || field.matches(':focus-within');
                            if (shrunk) {
                                shrunkLabels++;
                                if (Math.abs(labelSize - rem) > 0.1)
                                    problems.push(`${where}: the shrunk label's text size is ${labelSize}px, not ${rem}px`);
                                // Outlined: across the top border (MudBlazor itself puts the label's middle 0.9px
                                // below it, so 1.5px is allowed there). Filled: at the top of the box. Text: at the
                                // top of the field, above the text line.
                                const labelBox = label.getBoundingClientRect();
                                const outlined = field.classList.contains('mud-input-outlined');
                                const off = outlined ? middle(labelBox) - box.top
                                    : field.classList.contains('mud-input-filled') ? labelBox.top - box.top
                                    : labelBox.top - container.getBoundingClientRect().top;
                                if (Math.abs(off) > (outlined ? 1.5 : 1))
                                    problems.push(`${where}: the shrunk label is ${off.toFixed(1)}px from its place`);
                            } else {
                                restingLabels++;
                                const inputSize = parseFloat(inputStyle.fontSize);
                                if (Math.abs(labelSize - inputSize) > 0.1)
                                    problems.push(`${where}: the resting label is ${labelSize}px, the input text ${inputSize}px`);
                                const inBox = field.matches('.mud-input-outlined, .mud-input-filled');
                                const target = inBox ? middle(box) : middle(line);
                                const off = middle(label.getBoundingClientRect()) - target;
                                if (Math.abs(off) > 1)
                                    problems.push(`${where}: the resting label is ${off.toFixed(1)}px from the ${inBox ? "box's middle" : 'text line'}`);
                            }
                        }

                        // A plain start icon. An icon inside a start button is checked with the icon buttons below.
                        const icon = field.querySelector(':scope > .mud-input-adornment-start > svg');
                        if (icon) {
                            startIcons++;
                            const off = middle(icon.getBoundingClientRect()) - middle(line);
                            if (Math.abs(off) > 1)
                                problems.push(`${where}: the start icon is ${off.toFixed(1)}px from the text line`);
                        }

                        field.querySelectorAll(':scope > .mud-input-adornment .mud-icon-button').forEach(button => {
                            fieldButtons++;
                            const b = button.getBoundingClientRect();
                            if (Math.abs(b.height - fieldButton) > 0.5 || b.height < targetMin || b.height > height + 0.5)
                                problems.push(`${where}: an icon button is ${b.height.toFixed(1)}px, not ${fieldButton}px (at least ${targetMin}px and at most the field, ${height.toFixed(1)}px)`);
                            // In the middle of an outlined or filled box, as MudBlazor puts it (a filled field's text
                            // line is lower, under the label; there the button would reach below the box). On the text
                            // line of a text field.
                            const inBox = field.matches('.mud-input-outlined, .mud-input-filled');
                            const off = middle(b) - (inBox ? middle(box) : middle(line));
                            if (Math.abs(off) > 1)
                                problems.push(`${where}: an icon button is ${off.toFixed(1)}px from the ${inBox ? "box's middle" : 'text line'}`);
                            if (inBox && (b.top < box.top - 0.5 || b.bottom > box.bottom + 0.5))
                                problems.push(`${where}: an icon button reaches outside the box (${(box.top - b.top).toFixed(1)}px above, ${(b.bottom - box.bottom).toFixed(1)}px below)`);
                        });
                    });
                }
                return [String(checkedFields), String(restingLabels), String(shrunkLabels), String(fieldButtons), String(startIcons), ...problems];
            }
            """, new[] { control, fieldButton, targetMin });

        // A check that finds no field, no label, no icon button or no plain start icon would pass without checking it.
        if (result[..5].Any(count => int.Parse(count) == 0))
            return [$"found {result[0]} fields, {result[1]} resting labels, {result[2]} shrunk labels, {result[3]} icon buttons and {result[4]} plain start icons; each must be more than 0"];

        return result[5..];
    }

    /// <summary>
    /// Checks the check boxes, radio buttons and medium switches on the form page (C3.A2), outside list rows. Each
    /// check box and radio button must be <paramref name="choice"/> px, with or without Dense. Each medium switch must
    /// be <paramref name="choice"/> px tall and 20px wider than that; its track (34 × 14px) and thumb (20px) keep their
    /// Comfortable sizes, the thumb's middle is on the track's middle, and the thumb button is at the start side when
    /// the switch is off and at the end side when it is on. Each whole check box, radio button and switch, its text
    /// included, must be at most <paramref name="control"/> px tall (a field's height), so a form row with a choice is
    /// not taller than a row with fields. The choice itself is measured, not its grid item: MudGrid makes every item
    /// in a row as tall as the tallest one.
    /// </summary>
    public async Task<string[]> ChoiceProblemsAsync(double choice, double control)
    {
        var result = await Page.EvaluateAsync<string[]>(
            """
            ([choice, control]) => {
                const problems = [], r = e => e.getBoundingClientRect(), middle = b => (b.top + b.bottom) / 2;
                let buttons = 0, dense = 0, switches = 0, on = 0;
                document.querySelectorAll('.mud-checkbox > .mud-icon-button, .mud-radio > .mud-icon-button').forEach((b, i) => {
                    if (b.closest('.mud-table-cell, .mud-popover')) return;
                    buttons++;
                    if (b.matches('.mud-checkbox-dense, .mud-radio-dense')) dense++;
                    const h = r(b).height;
                    if (Math.abs(h - choice) > 0.5)
                        problems.push(`check box or radio #${i}: ${h.toFixed(1)}px, not ${choice}px`);
                });
                document.querySelectorAll('.mud-switch-span.mud-switch-span-medium').forEach((span, i) => {
                    if (span.closest('.mud-table-cell, .mud-popover')) return;
                    switches++;
                    const base = span.querySelector('.mud-switch-base'), s = r(span), b = r(base);
                    const track = r(span.querySelector('.mud-switch-track')), thumb = r(span.querySelector('.mud-switch-thumb-medium'));
                    if (Math.abs(s.height - choice) > 0.5 || Math.abs(s.width - choice - 20) > 0.5)
                        problems.push(`switch #${i}: ${s.height.toFixed(1)} × ${s.width.toFixed(1)}px, not ${choice} × ${choice + 20}px`);
                    if (Math.abs(track.height - 14) > 0.5 || Math.abs(track.width - 34) > 0.5 || Math.abs(thumb.height - 20) > 0.5)
                        problems.push(`switch #${i}: track ${track.height.toFixed(1)} × ${track.width.toFixed(1)}px and thumb ${thumb.height.toFixed(1)}px, not 14 × 34px and 20px`);
                    if (Math.abs(middle(thumb) - middle(track)) > 0.5)
                        problems.push(`switch #${i}: the thumb is ${(middle(thumb) - middle(track)).toFixed(1)}px from the track's middle`);
                    const checked = base.classList.contains('mud-checked');
                    if (checked) on++;
                    const rightToLeft = getComputedStyle(span).direction === 'rtl';
                    const atStart = rightToLeft ? Math.abs(s.right - b.right) <= 0.5 : Math.abs(b.left - s.left) <= 0.5;
                    const atEnd = rightToLeft ? Math.abs(b.left - s.left) <= 0.5 : Math.abs(s.right - b.right) <= 0.5;
                    if (checked ? !atEnd : !atStart)
                        problems.push(`switch #${i}: the thumb is not at the ${checked ? 'end' : 'start'} side while the switch is ${checked ? 'on' : 'off'}`);
                });
                let inSample = 0;
                document.querySelectorAll('.mud-checkbox, .mud-radio, .mud-switch').forEach((c, i) => {
                    if (c.closest('.mud-table-cell, .mud-popover')) return;
                    if (c.closest("[data-density-group='sample-form']")) inSample++;
                    const h = r(c).height;
                    if (h > control + 0.5)
                        problems.push(`choice #${i} (${c.textContent.trim()}): ${h.toFixed(1)}px with its text, taller than a field (${control}px)`);
                });
                return [String(buttons), String(dense), String(switches), String(on), String(inSample), ...problems];
            }
            """, new[] { choice, control });

        // A check that finds no check box or radio (Dense and normal), no switch (on), or no choice in the sample form
        // would pass without checking it.
        var counts = result[..5].Select(int.Parse).ToArray();
        if (counts.Any(c => c == 0) || counts[1] == counts[0] || counts[3] == counts[2])
            return [$"found {counts[0]} check boxes and radios ({counts[1]} Dense), {counts[2]} switches ({counts[3]} on) and {counts[4]} choices in the sample form; each must be more than 0, not every check box may be Dense, and not every switch may be on"];

        return result[5..];
    }

    /// <summary>
    /// For each icon button in a field on the form page (not inside a MudField), the distance in px from its icon to the
    /// field's side that the button is at: the start side for a start button, the end side for an end button, in the
    /// page's direction. The keys name the group, the field and the side, so two levels can be compared (C3.A2).
    /// </summary>
    public async Task<Dictionary<string, double>> FieldButtonIconPositionsAsync()
    {
        var pairs = await Page.EvaluateAsync<string[][]>(
            """
            () => {
                const result = [];
                for (const group of document.querySelectorAll('[data-density-group]')) {
                    group.querySelectorAll('.mud-input-control').forEach((c, i) => {
                        if (c.matches('.mud-field, .mud-field *')) return;
                        const container = c.querySelector(':scope > .mud-input-control-input-container');
                        if (!container) return;
                        const f = container.getBoundingClientRect();
                        const rightToLeft = getComputedStyle(container).direction === 'rtl';
                        container.querySelectorAll(':scope > .mud-input > .mud-input-adornment .mud-icon-button svg').forEach(svg => {
                            const atStart = !!svg.closest('.mud-input-adornment-start');
                            const s = svg.getBoundingClientRect();
                            const fromLeft = s.left - f.left, fromRight = f.right - s.right;
                            const distance = atStart !== rightToLeft ? fromLeft : fromRight;
                            result.push([`${group.dataset.densityGroup} #${i} ${atStart ? 'start' : 'end'}`, String(distance)]);
                        });
                    });
                }
                return result;
            }
            """);

        return pairs.ToDictionary(p => p[0], p => double.Parse(p[1], CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Scrolls the list to its far end sideways and then down, and checks that the sticky columns stay at the start
    /// side and the header row stays at the top.
    /// </summary>
    /// <param name="stickyColumns">How many columns must be sticky (the selection and ID columns).</param>
    public Task<string[]> StickyProblemsAsync(int stickyColumns) =>
        Page.EvaluateAsync<string[]>(
            """
            async stickyColumns => {
                const box = document.querySelector('.mud-table-container');
                const rightToLeft = getComputedStyle(box).direction === 'rtl';
                const frame = () => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
                const problems = [];
                if (box.scrollWidth <= box.clientWidth + 1)
                    problems.push('the list is not wider than its box, so sticky columns cannot be checked');

                box.scrollLeft = rightToLeft ? -box.scrollWidth : box.scrollWidth;
                await frame();
                if (Math.abs(box.scrollLeft) < 1)
                    problems.push('the list did not scroll sideways, so sticky columns cannot be checked');
                const area = box.getBoundingClientRect();
                const row = document.querySelector('.mud-table-body tr.mud-table-row');
                const sticky = [...row.children].filter(c => getComputedStyle(c).position === 'sticky');
                if (sticky.length !== stickyColumns)
                    problems.push(`${sticky.length} sticky columns, not ${stickyColumns}`);
                let edge = rightToLeft ? area.right : area.left;
                for (const cell of sticky) {
                    const b = cell.getBoundingClientRect();
                    const start = rightToLeft ? b.right : b.left;
                    if (Math.abs(start - edge) > 1)
                        problems.push(`sticky column ${cell.cellIndex} is at ${Math.round(start)}, not at ${Math.round(edge)} (the start side)`);
                    edge = rightToLeft ? b.left : b.right;
                }

                box.scrollTop = box.scrollHeight;
                await frame();
                if (box.scrollTop < 1)
                    problems.push('the list did not scroll down, so the header row cannot be checked');
                // The header cells are sticky, not the header row element, so measure a cell.
                const header = document.querySelector('.mud-table-head th').getBoundingClientRect();
                if (Math.abs(header.top - box.getBoundingClientRect().top) > 1)
                    problems.push(`the header row is at ${Math.round(header.top)}, not at the top of the list`);
                return problems;
            }
            """, stickyColumns);

    /// <summary>
    /// How many px of the page are outside the window at the side, where nobody can see them. The html element stays
    /// left to right even in right to left (MudRTLProvider sets the direction on a div), so content that is too wide
    /// in right to left goes off the left edge, which scrollWidth does not count. Content inside a box that scrolls
    /// or hides overflow is that box's business, not the page's.
    /// </summary>
    public Task<double> PageOverflowAsync() =>
        Page.EvaluateAsync<double>(
            """
            () => {
                const page = document.documentElement;
                let overflow = Math.max(0, page.scrollWidth - page.clientWidth);
                const inBox = e => {
                    for (let parent = e.parentElement; parent && parent !== document.body; parent = parent.parentElement)
                        if (getComputedStyle(parent).overflowX !== 'visible') return true;
                    return false;
                };
                for (const e of document.body.querySelectorAll('*')) {
                    if (!e.checkVisibility({ opacityProperty: true, visibilityProperty: true })) continue;
                    const box = e.getBoundingClientRect();
                    if (box.width === 0 || box.height === 0) continue;
                    if ((box.left < -1 || box.right > page.clientWidth + 1) && !inBox(e))
                        overflow = Math.max(overflow, -box.left, box.right - page.clientWidth);
                }
                return Math.round(overflow);
            }
            """);

    /// <summary>The heights in pixels of all visible elements that match the selector.</summary>
    public Task<double[]> HeightsAsync(string selector) =>
        Page.EvaluateAsync<double[]>(
            "selector => [...document.querySelectorAll(selector)].map(e => e.getBoundingClientRect().height).filter(h => h > 0)",
            selector);

    /// <summary>
    /// Elements that match <paramref name="selector"/> and reach outside the closest ancestor that matches
    /// <paramref name="container"/>, described as "text: top/bottom by Npx". An element that reaches into the next
    /// row can take that row's clicks, and one that reaches below the last row makes a scroll box scroll.
    /// </summary>
    public Task<string[]> OutsideContainerAsync(string selector, string container) =>
        Page.EvaluateAsync<string[]>(
            """
            ([selector, container]) => {
                const problems = [];
                for (const e of document.querySelectorAll(selector)) {
                    const box = e.getBoundingClientRect();
                    if (box.height === 0) continue;
                    const owner = e.parentElement.closest(container);
                    const row = owner.getBoundingClientRect();
                    const name = owner.textContent.trim().slice(0, 30);
                    if (box.top < row.top - 0.5) problems.push(`${name}: top by ${(row.top - box.top).toFixed(1)}px`);
                    if (box.bottom > row.bottom + 0.5) problems.push(`${name}: bottom by ${(box.bottom - row.bottom).toFixed(1)}px`);
                }
                return problems;
            }
            """, new[] { selector, container });

    /// <summary>
    /// How far the open column editor reaches below the list's scroll box, and below the screen, in pixels. Zero
    /// or less means it ends inside. The lowest of the editor's box and its Reset and Close buttons counts: content
    /// that does not fit spills out of the box, and the box alone would still end inside.
    /// </summary>
    public async Task<(double BelowList, double BelowScreen, double ColumnList, bool ColumnListScrolls)> ColumnEditorOverhangAsync()
    {
        var overhang = await Page.EvaluateAsync<double[]>(
            """
            () => {
                const editor = document.querySelector('.mud-popover-open.shift-column-editor');
                const buttons = editor.querySelector('.mud-button-group-root');
                const bottom = Math.max(editor.getBoundingClientRect().bottom, buttons.getBoundingClientRect().bottom);
                const list = document.querySelector('.mud-table-container').getBoundingClientRect();
                const columns = editor.querySelector('.mud-drop-zone');
                return [bottom - list.bottom, bottom - innerHeight, columns.clientHeight, columns.scrollHeight > columns.clientHeight ? 1 : 0];
            }
            """);
        return (overhang[0], overhang[1], overhang[2], overhang[3] == 1);
    }

    /// <summary>Clicks the list toolbar's "Edit Columns" button and waits for the editor's column rows.</summary>
    public async Task OpenColumnEditorAsync()
    {
        await Page.ClickAsync(Selectors.ColumnEditorButton);
        await Page.WaitForSelectorAsync(Selectors.ColumnEditorColumnRow, new() { Timeout = 10_000 });
    }

    /// <summary>The level on the html element (data-shift-density), or null when none is there (Comfortable).</summary>
    public Task<string?> LevelOnPageAsync() =>
        Page.EvaluateAsync<string?>("() => document.documentElement.getAttribute('data-shift-density')");

    /// <summary>The value of a CSS custom property on the html element, or "" when no rule sets it.</summary>
    public Task<string> TokenAsync(string name) =>
        Page.EvaluateAsync<string>("name => getComputedStyle(document.documentElement).getPropertyValue(name).trim()", name);

    /// <summary>A token in px. Every length token in density.css is in px or rem (16px).</summary>
    public async Task<double> TokenPixelsAsync(string name)
    {
        var value = await TokenAsync(name);
        if (value.EndsWith("px"))
            return double.Parse(value[..^2], CultureInfo.InvariantCulture);
        if (value.EndsWith("rem"))
            return double.Parse(value[..^3], CultureInfo.InvariantCulture) * 16;

        throw new FormatException($"{name} is \"{value}\", which is not a length in px or rem.");
    }

    public async ValueTask DisposeAsync() => await Context.DisposeAsync();
}
