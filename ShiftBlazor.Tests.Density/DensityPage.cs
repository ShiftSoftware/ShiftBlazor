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
    public static async Task<DensityPage> OpenAsync(ViewerFixture viewer, string path, string level, string readySelector)
    {
        // A new context has empty local storage, so every page starts with the same settings (language, drawer).
        var context = await viewer.Browser.NewContextAsync(new() { ViewportSize = new() { Width = Width, Height = Height } });
        var page = await context.NewPageAsync();

        var query = level == "comfortable" ? "" : $"?density={level}";
        await page.GotoAsync($"{viewer.BaseUrl}/{path}{query}");
        await page.WaitForSelectorAsync(readySelector, new() { Timeout = 60_000 });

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
