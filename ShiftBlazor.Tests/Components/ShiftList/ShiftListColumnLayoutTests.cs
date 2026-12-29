using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftBlazor.Tests.Viewer.Components.ShiftList;
using ShiftSoftware.ShiftBlazor.Services;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

/// <summary>
/// A saved column layout must find its columns again when their titles are in another language.
/// </summary>
public class ShiftListColumnLayoutTests : ShiftBlazorTestContext
{
    private SettingManager Settings => Services.GetRequiredService<SettingManager>();

    private IRenderedComponent<ShiftListTestColumnLayout> RenderList(bool arabic = false, string? listId = null)
    {
        var cut = Render<ShiftListTestColumnLayout>(p =>
        {
            p.Add(x => x.ListId, listId);
            if (!arabic) return;
            p.Add(x => x.NameTitle, "الاسم").Add(x => x.EmailTitle, "البريد").Add(x => x.NoteTitle, "ملاحظة");
        });
        cut.WaitForAssertion(() => Assert.False(cut.FindComponent<ShiftList<User>>().Instance.IsLoading));
        return cut;
    }

    private static Column<User> Column(IRenderedComponent<ShiftListTestColumnLayout> cut, string title) =>
        cut.FindComponent<ShiftList<User>>().Instance.DataGrid!.RenderedColumns.Single(x => x.Title == title);

    private static Task Hide(IRenderedComponent<ShiftListTestColumnLayout> cut, string title) =>
        cut.InvokeAsync(() => Column(cut, title).HideAsync());

    [Fact]
    public async Task AHiddenColumnStaysHiddenInAnotherLanguage()
    {
        var english = RenderList();
        await Hide(english, "Email");
        english.WaitForAssertion(() => Assert.NotEmpty(Settings.GetColumnState(english.FindComponent<ShiftList<User>>().Instance.GetIdentifier())));

        var arabic = RenderList(arabic: true);

        arabic.WaitForAssertion(() => Assert.True(Column(arabic, "البريد").Hidden));
        Assert.False(Column(arabic, "الاسم").Hidden);
    }

    [Fact]
    public async Task AColumnThatThePageRemovesAndAddsKeepsItsLayout()
    {
        var cut = RenderList();
        cut.Render(p => p.Add(x => x.RemoveEmail, true));
        cut.Render(p => p.Add(x => x.RemoveEmail, false));
        var list = cut.FindComponent<ShiftList<User>>().Instance;

        await cut.InvokeAsync(() => list.MoveColumn(Column(cut, "Email"), 0));

        Assert.Equal("Email", Settings.GetColumnState(list.GetIdentifier())[0].Key);
    }

    [Fact]
    public async Task ATemplateColumnWithATagStaysHiddenInAnotherLanguage()
    {
        var english = RenderList();
        await Hide(english, "Note");

        var arabic = RenderList(arabic: true);

        arabic.WaitForAssertion(() => Assert.True(Column(arabic, "ملاحظة").Hidden));
    }

    [Fact]
    public void ALayoutSavedByAnOlderVersionStillWorks()
    {
        // Older versions saved the title only.
        Settings.SetColumnState("Users_User",
        [
            new ColumnState { Title = "Name", Visible = true },
            new ColumnState { Title = "Email", Visible = false },
        ]);

        var cut = RenderList();

        cut.WaitForAssertion(() => Assert.True(Column(cut, "Email").Hidden));
    }

    [Fact]
    public async Task TheColumnOrderIsKeptInAnotherLanguage()
    {
        var english = RenderList();
        await Hide(english, "Email");
        var saved = Settings.GetColumnState("Users_User");
        var name = saved.Single(x => x.Title == "Name");
        Settings.SetColumnState("Users_User", [.. saved.Where(x => x != name), name]);

        var arabic = RenderList(arabic: true);

        arabic.WaitForAssertion(() => Assert.Equal("الاسم",
            arabic.FindComponent<ShiftList<User>>().Instance.DataGrid!.RenderedColumns.Last().Title));
    }

    [Fact]
    public async Task AListWithItsOwnIdHasItsOwnLayout()
    {
        await Hide(RenderList(), "Email");

        // It starts from the shared layout, and then goes its own way.
        var own = RenderList(listId: "archive");
        own.WaitForAssertion(() => Assert.True(Column(own, "Email").Hidden));
        await own.InvokeAsync(() => Column(own, "Email").ShowAsync());
        await Hide(own, "Name");

        var shared = RenderList();
        shared.WaitForAssertion(() => Assert.True(Column(shared, "Email").Hidden));
        Assert.False(Column(shared, "Name").Hidden);

        var ownAgain = RenderList(listId: "archive");
        ownAgain.WaitForAssertion(() => Assert.True(Column(ownAgain, "Name").Hidden));
        Assert.False(Column(ownAgain, "Email").Hidden);
    }
}
