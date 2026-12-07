using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>Each tighter level sets every token, and Comfortable sets none (plan rule 1).</summary>
[Collection(ViewerCollection.Name)]
public class TokenTests(ViewerFixture viewer)
{
    [Theory]
    [InlineData("balanced")]
    [InlineData("compact")]
    public async Task TighterLevelSetsEveryToken(string level)
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, level, Selectors.ListReady);

        var missing = new List<string>();
        foreach (var token in Tokens.All)
        {
            if (await page.TokenAsync(token) == "")
                missing.Add(token);
        }

        Assert.True(missing.Count == 0, $"{level} does not set: {string.Join(", ", missing)}");
    }

    [Fact]
    public async Task ComfortableSetsNoDensityToken()
    {
        await using var page = await DensityPage.OpenAsync(viewer, Selectors.ListPage, "comfortable", Selectors.ListReady);

        var set = new List<string>();
        foreach (var token in Tokens.DensityOnly)
        {
            if (await page.TokenAsync(token) != "")
                set.Add(token);
        }

        Assert.True(set.Count == 0, $"Comfortable sets: {string.Join(", ", set)}");
    }
}
