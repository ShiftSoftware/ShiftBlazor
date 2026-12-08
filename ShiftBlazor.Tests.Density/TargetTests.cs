using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// Click targets. A tighter level must not make any target smaller than 24px that was big enough in Comfortable,
/// and must not make a target that is already too small any smaller. Today some MudBlazor parts are already smaller
/// than 24px in Comfortable (see <see cref="ComfortableSmallTargets"/>); C4.C3 makes them big enough.
/// </summary>
[Collection(ViewerCollection.Name)]
public class TargetTests(ViewerFixture viewer)
{
    private const double Minimum = 24;
    private const double Tolerance = 0.5;

    public static TheoryData<string, string> Pages => new()
    {
        { Selectors.ListPage, Selectors.ListReady },
        { Selectors.ListWithButtonsPage, Selectors.ListReady },
        { Selectors.FormPage, Selectors.FormReady },
        { Selectors.SurfacesPage, Selectors.SurfacesReady },
        { Selectors.ShellPage, Selectors.ShellReady },
    };

    public static TheoryData<string, string, bool> PagesAndDirections
    {
        get
        {
            var data = new TheoryData<string, string, bool>();
            foreach (var rightToLeft in new[] { false, true })
                foreach (var (path, ready) in new[] { (Selectors.ListPage, Selectors.ListReady), (Selectors.FormPage, Selectors.FormReady), (Selectors.SurfacesPage, Selectors.SurfacesReady), (Selectors.ShellPage, Selectors.ShellReady) })
                    data.Add(path, ready, rightToLeft);
            return data;
        }
    }

    /// <summary>
    /// The kinds of target smaller than 24px in Comfortable, measured on 8 Dec 2026. A kind is the element, its most telling
    /// MudBlazor class and its name; row numbers are written as #. The ID links open a row (the plan calls them row
    /// edit buttons), and the combobox picks the page size.
    /// </summary>
    private static readonly Dictionary<string, string[]> ComfortableSmallTargets = new()
    {
        [Selectors.ListPage] = ["a.[#####]", "combobox.mud-input-slot[##]"],
        [Selectors.ListWithButtonsPage] = ["a.[#####]", "combobox.mud-input-slot[##]"],
        [Selectors.FormPage] = ["button.mud-button[Decrement]", "button.mud-button[Increment]"],
        [Selectors.SurfacesPage] = ["button.mud-button[Decrement]", "button.mud-button[Increment]", "button.mud-chip-close-button[Close]"],
        [Selectors.ShellPage] = [],
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task ComfortableHasOnlyTheKnownSmallTargets(string path, string ready)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, "comfortable", ready);

        Assert.Equal(ComfortableSmallTargets[path].Order(), (await SmallestByKindAsync(page)).Keys.Order());
    }

    [Theory]
    [MemberData(nameof(PagesAndDirections))]
    public async Task TighterLevelsMakeNoTargetSmaller(string path, string ready, bool rightToLeft)
    {
        Dictionary<string, (double Width, double Height)> comfortable;
        await using (var page = await DensityPage.OpenAsync(viewer, path, "comfortable", ready, rightToLeft))
            comfortable = await SmallestByKindAsync(page);

        foreach (var level in new[] { "balanced", "compact" })
        {
            await using var page = await DensityPage.OpenAsync(viewer, path, level, ready, rightToLeft);

            var problems = new List<string>();
            foreach (var (kind, size) in await SmallestByKindAsync(page))
            {
                if (!comfortable.TryGetValue(kind, out var before))
                    problems.Add($"{kind} is {size.Width}x{size.Height}, smaller than {Minimum}px");
                else if (size.Width < before.Width - Tolerance || size.Height < before.Height - Tolerance)
                    problems.Add($"{kind} is {size.Width}x{size.Height}, smaller than {before.Width}x{before.Height} in Comfortable");
            }

            Assert.True(problems.Count == 0, $"{level} on {path}: {string.Join(", ", problems)}");
        }
    }

    [Theory(Skip = "C4.C3 makes chip close buttons, row links, spin buttons and the page size box big enough")]
    [MemberData(nameof(Pages))]
    public async Task TighterLevelsHaveNoSmallTarget(string path, string ready)
    {
        foreach (var level in new[] { "balanced", "compact" })
        {
            await using var page = await DensityPage.OpenAsync(viewer, path, level, ready);
            var minimum = await page.TokenPixelsAsync(Tokens.TargetMin);

            var small = await page.SmallTargetsAsync(minimum);
            Assert.True(small.Length == 0, $"{level} on {path}: {string.Join(", ", small.Distinct())}");
        }
    }

    // "a.[38603] 40x17" becomes the kind "a.[#####]". For each kind, the smallest width and the smallest height.
    private static async Task<Dictionary<string, (double Width, double Height)>> SmallestByKindAsync(DensityPage page) =>
        (await page.SmallTargetsAsync(Minimum))
            .Select(target =>
            {
                var space = target.LastIndexOf(' ');
                var size = target[(space + 1)..].Split('x');
                return (Kind: Regex.Replace(target[..space], @"\d", "#"),
                        Width: double.Parse(size[0], CultureInfo.InvariantCulture),
                        Height: double.Parse(size[1], CultureInfo.InvariantCulture));
            })
            .GroupBy(target => target.Kind)
            .ToDictionary(group => group.Key, group => (group.Min(t => t.Width), group.Min(t => t.Height)));
}
