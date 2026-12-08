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
    public static async Task<DensityPage> OpenAsync(ViewerFixture viewer, string path, string level, string readySelector, bool rightToLeft = false)
    {
        // A new context has empty local storage, so every page starts with the same settings (language, drawer).
        var context = await viewer.Browser.NewContextAsync(new() { ViewportSize = new() { Width = Width, Height = Height } });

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
                const describe = e => {
                    const name = e.getAttribute('aria-label') || e.getAttribute('title') || e.textContent.trim().slice(0, 30)
                        || [...e.classList].filter(c => c.startsWith('mud-')).slice(0, 2).join(' ');
                    return `${e.getAttribute('role') || e.tagName.toLowerCase()}[${name}]`;
                };
                const small = [];
                for (const e of document.querySelectorAll(targets)) {
                    const box = e.getBoundingClientRect();
                    const style = getComputedStyle(e);
                    if (box.width === 0 || box.height === 0 || style.visibility === 'hidden') continue;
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
    /// Scrolls the list to its far end sideways and then down, and checks that the sticky columns stay at the start
    /// side and the header row stays at the top.
    /// </summary>
    public Task<string[]> StickyProblemsAsync() =>
        Page.EvaluateAsync<string[]>(
            """
            async () => {
                const box = document.querySelector('.mud-table-container');
                const rightToLeft = getComputedStyle(box).direction === 'rtl';
                const frame = () => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
                const problems = [];
                if (box.scrollWidth <= box.clientWidth + 1)
                    problems.push('the list is not wider than its box, so sticky columns cannot be checked');

                box.scrollLeft = rightToLeft ? -box.scrollWidth : box.scrollWidth;
                await frame();
                const area = box.getBoundingClientRect();
                const row = document.querySelector('.mud-table-body tr.mud-table-row');
                const sticky = [...row.children].filter(c => getComputedStyle(c).position === 'sticky');
                if (sticky.length === 0) problems.push('no sticky column');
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
                // The header cells are sticky, not the header row element, so measure a cell.
                const header = document.querySelector('.mud-table-head th').getBoundingClientRect();
                if (Math.abs(header.top - box.getBoundingClientRect().top) > 1)
                    problems.push(`the header row is at ${Math.round(header.top)}, not at the top of the list`);
                return problems;
            }
            """);

    /// <summary>How many px the page is wider than the window. Above 0, the whole page scrolls sideways.</summary>
    public Task<double> PageOverflowAsync() =>
        Page.EvaluateAsync<double>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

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
