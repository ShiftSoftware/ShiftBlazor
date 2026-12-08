using System.Text.RegularExpressions;
using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// Click targets. A tighter level must not make anything smaller than 24px that was big enough in Comfortable.
/// Today some MudBlazor parts are already smaller than 24px in Comfortable (see <see cref="ComfortableSmallTargets"/>);
/// C4.C3 makes them big enough in the tighter levels.
/// </summary>
[Collection(ViewerCollection.Name)]
public class TargetTests(ViewerFixture viewer)
{
    private const double Minimum = 24;

    public static TheoryData<string, string> Pages => new()
    {
        { Selectors.ListPage, Selectors.ListReady },
        { Selectors.FormPage, Selectors.FormReady },
        { Selectors.SurfacesPage, Selectors.SurfacesReady },
        { Selectors.ShellPage, Selectors.ShellReady },
    };

    /// <summary>
    /// The kinds of target smaller than 24px in Comfortable, measured on 7 Dec 2026. Row numbers are written as #.
    /// The ID links open a row (the plan calls them row edit buttons); the combobox picks the page size.
    /// </summary>
    private static readonly Dictionary<string, string[]> ComfortableSmallTargets = new()
    {
        [Selectors.ListPage] = ["a[#####]", "combobox[##]"],
        [Selectors.FormPage] = ["button[Increment]", "button[Decrement]"],
        [Selectors.SurfacesPage] = ["button[Close]", "button[Increment]", "button[Decrement]"],
        [Selectors.ShellPage] = [],
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task ComfortableHasOnlyTheKnownSmallTargets(string path, string ready)
    {
        await using var page = await DensityPage.OpenAsync(viewer, path, "comfortable", ready);

        Assert.Equal(ComfortableSmallTargets[path].Order(), await SmallKindsAsync(page));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task TighterLevelsAddNoSmallTarget(string path, string ready)
    {
        foreach (var level in new[] { "balanced", "compact" })
        {
            await using var page = await DensityPage.OpenAsync(viewer, path, level, ready);

            var added = (await SmallKindsAsync(page)).Except(ComfortableSmallTargets[path]).ToArray();
            Assert.True(added.Length == 0, $"{level} on {path} makes these smaller than {Minimum}px: {string.Join(", ", added)}");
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

    // "a[38603] 40x17" becomes "a[#####]": one entry for each kind of target, whatever its row and size.
    private static async Task<string[]> SmallKindsAsync(DensityPage page) =>
        (await page.SmallTargetsAsync(Minimum))
            .Select(target => Regex.Replace(target[..target.LastIndexOf(' ')], @"\d", "#"))
            .Distinct()
            .Order()
            .ToArray();
}
