using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.TypeAuth.Core;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

/// <summary>Which rows the export takes, and the name of its file.</summary>
public class ShiftListExportTests : ShiftBlazorTestContext
{
    private string suffix = "";

    private IRenderedComponent<ShiftList<User>> List(string? title = "Users", List<User>? values = null)
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new ODataDTO<User>
            {
                Count = 40,
                Value = [.. new[] { "Sara", "Omar", "Samir" }.Select((x, i) => new User { ID = $"{i + 1}", Name = x + suffix, Email = "" })],
            }),
        });

        var cut = Render<ShiftList<User>>(p =>
        {
            if (values == null) p.Add(x => x.EntitySet, "Users"); else p.Add(x => x.Values, values);
            p.Add(x => x.Title, title).Add(x => x.EnableSelection, true).Add(x => x.EnableExport, true);
        });
        cut.WaitForAssertion(() => Assert.Contains("Select", cut.Markup));
        cut.WaitForState(() => values != null || cut.Instance.PageItems.Count == 3);
        return cut;
    }

    private static User[] Page(IRenderedComponent<ShiftList<User>> cut) => [.. cut.Instance.PageItems];

    [Theory]
    [InlineData("قائمة الزبائن", "قائمة الزبائن.csv")]
    [InlineData("لیستی کڕیاران", "لیستی کڕیاران.csv")]
    [InlineData("Список клиентов", "Список клиентов.csv")]
    [InlineData("Sales 2026 - List", "Sales 2026 - List.csv")]
    [InlineData("In/Out: \"all\"", "In Out all.csv")]
    [InlineData("???", "Users.csv")]
    [InlineData(null, "Users.csv")]
    public void TheFileHasTheTitleOfTheList(string? title, string fileName)
    {
        Assert.Equal(fileName, List(title).Instance.BuildExportPayload().FileName);
    }

    [Fact]
    public void WithoutASelectionTheWholeListIsExported()
    {
        var export = List().Instance.BuildExportPayload();

        Assert.Empty(export.Values!);
        Assert.Contains("/Users", export.UrlValue);
        Assert.DoesNotContain("$top", export.UrlValue);
        Assert.Null(export.Description);
    }

    [Fact]
    public async Task OnlyTheSelectedRowsAreExported()
    {
        var cut = List();
        await cut.InvokeAsync(() => cut.Instance.SelectRow(Page(cut)[1]));

        var export = cut.Instance.BuildExportPayload();

        Assert.Equal("Omar", Assert.Single(export.Values!).Name);
        Assert.Empty(export.UrlValue);
        Assert.NotNull(export.Description);
    }

    /// <summary>The test context registers TypeAuth without granting anything, so here nobody may export.</summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task TheShortcutExportsOnlyWithThePermission(bool mayExport, int exports)
    {
        // An app without TypeAuth has no export permission to check.
        if (mayExport)
            Services.RemoveAll<ITypeAuthService>();
        JSInterop.SetupVoid("tableExport", _ => true).SetVoidResult();
        var cut = List();

        await cut.InvokeAsync(() => cut.Instance.HandleShortcut(ShiftSoftware.ShiftBlazor.Enums.KeyboardKeys.KeyE).AsTask());

        Assert.Equal(exports, JSInterop.Invocations["tableExport"].Count);
    }

    [Fact]
    public async Task TheLastMessageSaysThatOnlySomeRowsWereExported()
    {
        JSInterop.SetupVoid("tableExport", _ => true).SetVoidResult();
        var cut = List();
        await cut.InvokeAsync(() => cut.Instance.SelectRow(Page(cut)[1]));
        var export = cut.Instance.BuildExportPayload();

        await cut.InvokeAsync(() => cut.Instance.ExportList());
        await cut.InvokeAsync(() => cut.Instance.OnExportProcessed(true, "", export.Name));

        // A fast export replaces its first message at once, so the last one has to say it too.
        var message = Assert.Single(Services.GetRequiredService<MudBlazor.ISnackbar>().ShownSnackbars).Message;
        Assert.Contains(export.Description!, message);
    }

    [Fact]
    public async Task TheExportScriptGetsTheNamesOfTheColumns()
    {
        var cut = List();
        await cut.InvokeAsync(() => cut.Instance.SelectRow(Page(cut)[1]));
        var export = cut.Instance.BuildExportPayload();

        // The options Blazor uses for JavaScript calls.
        var sent = System.Text.Json.JsonSerializer.SerializeToElement(new { export.Rows }, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        Assert.Equal("Omar", sent.GetProperty("rows")[0].GetProperty(nameof(User.Name)).GetString());
    }

    [Fact]
    public async Task ASelectedRowIsExportedWithItsNewValues()
    {
        var cut = List();
        await cut.InvokeAsync(() => cut.Instance.SelectRow(Page(cut)[1]));

        suffix = " (changed)";
        await cut.InvokeAsync(() => cut.Instance.DataGrid!.ReloadServerData());

        Assert.Equal("Omar (changed)", Assert.Single(cut.Instance.BuildExportPayload().Values!).Name);
    }

    [Fact]
    public async Task SelectAllWithoutOneRowExportsTheOthers()
    {
        var cut = List();
        await cut.InvokeAsync(() => cut.Instance.SelectAll(true));
        await cut.InvokeAsync(() => cut.Instance.SelectRow(Page(cut)[1]));

        var export = cut.Instance.BuildExportPayload();

        Assert.Empty(export.Values!);
        Assert.Contains("not (ID in ('2'))", Uri.UnescapeDataString(export.UrlValue));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(export.UrlValue, @"\$filter="));
    }

    [Fact]
    public async Task SelectAllWithoutOneRowKeepsTheFilterOfTheList()
    {
        var cut = List();
        await cut.InvokeAsync(() =>
        {
            cut.Instance.AddFilter(Guid.NewGuid(), nameof(User.Name), ShiftSoftware.ShiftBlazor.Enums.ODataOperator.Contains, "a&b");
            return cut.Instance.DataGrid!.ReloadServerData();
        });
        await cut.InvokeAsync(() => cut.Instance.SelectAll(true));
        await cut.InvokeAsync(() => cut.Instance.SelectRow(Page(cut)[1]));

        var url = cut.Instance.BuildExportPayload().UrlValue;

        Assert.Contains("a&b", Uri.UnescapeDataString(url));
        Assert.Contains("not (ID in ('2'))", Uri.UnescapeDataString(url));
        Assert.Equal(1, url.Split("$filter=").Length - 1);
        Assert.DoesNotContain("a&b", url);
    }

    [Fact]
    public async Task SelectAllInALocalListExportsTheTickedRows()
    {
        var cut = List(values: [new User { ID = "1", Name = "Sara", Email = "" }, new User { ID = "2", Name = "Omar", Email = "" }]);
        await cut.InvokeAsync(() => cut.Instance.SelectAll(true));
        await cut.InvokeAsync(() => cut.Instance.SelectRow(cut.Instance.Values![1]));

        Assert.Equal("Sara", Assert.Single(cut.Instance.BuildExportPayload().Values!).Name);
    }

    [Fact]
    public async Task TheFindBoxAlsoNarrowsTheExport()
    {
        var cut = List();
        await cut.InvokeAsync(() => cut.Find(".shift-list-find input").Input("sa"));
        cut.WaitForState(() => cut.Instance.IsFindActive, TimeSpan.FromSeconds(3));

        var export = cut.Instance.BuildExportPayload();

        Assert.Equal(["Sara", "Samir"], export.Values!.Select(x => x.Name));
        Assert.Empty(export.UrlValue);
        Assert.NotNull(export.Description);
    }
}
