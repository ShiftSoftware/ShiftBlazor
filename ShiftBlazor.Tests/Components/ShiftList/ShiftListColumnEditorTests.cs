using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftBlazor.Tests.Viewer.Components.ShiftList;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftBlazor.Services;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

public class ShiftListColumnEditorTests : ShiftBlazorTestContext
{
    private IRenderedComponent<MudPopoverProvider> popovers = default!;

    private async Task<IRenderedComponent<ShiftList<User>>> OpenEditor()
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new ODataDTO<User> { Count = 1, Value = [new User { ID = "1", Name = "Sara", Email = "" }] }),
        });
        popovers = Render<MudPopoverProvider>();
        var list = Render<ShiftListTestSelection>().FindComponent<ShiftList<User>>();
        list.WaitForState(() => list.Instance.PageItems.Count == 1);

        await list.InvokeAsync(() => list.Instance.HandleShortcut(KeyboardKeys.KeyC).AsTask());
        await list.InvokeAsync(() => list.Instance.GridStateHasChanged());
        popovers.WaitForAssertion(() => Assert.NotEmpty(popovers.FindAll(".shift-column-editor-row")));
        return list;
    }

    private static string[] Titles(IRenderedComponent<ShiftList<User>> list) =>
        [.. list.Instance.DataGrid!.RenderedColumns.Where(x => !x.Hidden).Select(x => x.Title ?? "")];

    private string[] EditorTitles() =>
        [.. popovers.FindAll(".mud-drop-item .shift-column-editor-name").Select(x => x.TextContent)];

    private AngleSharp.Dom.IElement Labelled(string label) => popovers.Find($"[aria-label=\"{label}\"]");

    [Fact]
    public async Task AColumnMovesWithTheButtons()
    {
        var list = await OpenEditor();
        Assert.Equal(["Select", "ID", "Name"], Titles(list));
        Assert.True(Labelled("Move column ID up").HasAttribute("disabled"));

        await popovers.InvokeAsync(() => Labelled("Move column ID down").Click());
        Assert.Equal(["Select", "Name", "ID"], Titles(list));
        popovers.WaitForAssertion(() => Assert.Equal(["Name", "ID"], EditorTitles()[..2]));

        // The select column is not part of the editor's order, so it must stay the first one.
        await popovers.InvokeAsync(() => Labelled("Move column ID up").Click());
        Assert.Equal(["Select", "ID", "Name"], Titles(list));
    }

    [Fact]
    public async Task EverySwitchHasAName()
    {
        await OpenEditor();

        Assert.All(popovers.FindAll(".shift-column-editor input[type=checkbox]"), x =>
            Assert.False(string.IsNullOrWhiteSpace(x.GetAttribute("aria-label") ?? x.Closest("[aria-label]:not([role=dialog])")?.GetAttribute("aria-label"))));
    }

    [Fact]
    public async Task EscapeClosesTheEditor()
    {
        var list = await OpenEditor();

        await list.InvokeAsync(() => list.Instance.HandleShortcut(KeyboardKeys.Escape).AsTask());

        popovers.WaitForAssertion(() => Assert.Empty(popovers.FindAll(".mud-popover-open .shift-column-editor")));
    }

    [Fact]
    public async Task ResetPutsTheColumnsBackWithoutReloadingThePage()
    {
        var list = await OpenEditor();
        var columns = list.Instance.DataGrid!.RenderedColumns;
        var id = columns.Single(x => x.Title == "ID");
        await list.InvokeAsync(() => list.Instance.MoveColumn(columns.Single(x => x.Title == "Name"), 0));
        await list.InvokeAsync(() => id.HideAsync());
        Assert.Equal(["Select", "Name"], Titles(list));
        var address = Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>() as Bunit.TestDoubles.BunitNavigationManager;

        await list.InvokeAsync(() => list.Instance.ResetColumnSettings());

        Assert.Equal(["Select", "ID", "Name"], Titles(list));
        popovers.WaitForAssertion(() => Assert.Equal(["ID", "Name"], EditorTitles()[..2]));
        Assert.True(id.StickyLeft);
        Assert.Empty(Services.GetRequiredService<SettingManager>().GetColumnState(list.Instance.GetIdentifier()));
        Assert.Empty(address!.History);
    }

    [Fact]
    public async Task ResetHidesAColumnThatThePageDeclaresHidden()
    {
        var list = await OpenEditor();
        var deleted = list.Instance.DataGrid!.RenderedColumns.Single(x => x.PropertyName == nameof(User.IsDeleted));
        await list.InvokeAsync(() => deleted.ShowAsync());
        await list.InvokeAsync(() => list.Instance.DataGrid!.ReloadServerData());
        list.WaitForAssertion(() => Assert.Contains("Is Deleted", list.Find(".mud-table-head").TextContent));

        await list.InvokeAsync(() => list.Instance.ResetColumnSettings());

        list.WaitForAssertion(() => Assert.DoesNotContain("Is Deleted", list.Find(".mud-table-head").TextContent));
    }

    [Fact]
    public async Task AShownColumnIsStillSavedAsShownAfterAReload()
    {
        var list = await OpenEditor();
        var columns = list.Instance.DataGrid!.RenderedColumns;
        await list.InvokeAsync(() => columns.Single(x => x.PropertyName == nameof(User.IsDeleted)).ShowAsync());
        await list.InvokeAsync(() => list.Instance.DataGrid!.ReloadServerData());

        await list.InvokeAsync(() => list.Instance.MoveColumn(columns.Single(x => x.Title == "Name"), 0));

        var saved = Services.GetRequiredService<SettingManager>().GetColumnState(list.Instance.GetIdentifier());
        Assert.True(saved.Single(x => x.Key == nameof(User.IsDeleted)).Visible);
    }
}
