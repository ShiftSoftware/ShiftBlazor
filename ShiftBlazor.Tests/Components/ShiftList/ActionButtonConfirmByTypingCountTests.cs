using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftBlazor.Tests.Viewer.Components.ShiftList;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftEntity.Core;
using ShiftSoftware.ShiftEntity.Model;
using ShiftSoftware.TypeAuth.Core;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

/// <summary>
/// An ActionButton confirms its action with a dialog by default. The dialog asks the user to type the
/// number of selected items only when ConfirmByTypingCountFrom is set and the selection reaches it.
/// </summary>
public class ActionButtonConfirmByTypingCountTests : ShiftBlazorTestContext
{
    private readonly List<SelectStateDTO<User>> requests = [];

    public ActionButtonConfirmByTypingCountTests()
    {
        // The default test user can take 5 rows in one action (GeneralActionTree.DataGridBulkActionLimit). These tests
        // select up to the whole list of 50.
        Services.RemoveAll<ITypeAuthService>();
        Services.AddSingleton<ITypeAuthService>(new TypeAuthContextBuilder()
            .AddActionTree<GeneralActionTree>()
            .AddAccessTree("""{ "GeneralActionTree": { "DataGridBulkActionLimit": 50 } }""")
            .Build());

        MockHttp.When(HttpMethod.Post, $"{BaseUrl}/Users/bulk").Respond(async request =>
        {
            requests.Add((await request.Content!.ReadFromJsonAsync<SelectStateDTO<User>>())!);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new ShiftEntityResponse<IList<User>>()),
            };
        });
    }

    [Theory]
    [InlineData(null, 1, null)]
    [InlineData(null, 3, null)]
    [InlineData(0, 3, null)]
    [InlineData(-1, 3, null)]
    [InlineData(1, 1, "one")]
    [InlineData(2, 1, null)]
    [InlineData(2, 2, "two")]
    [InlineData(2, 3, "three")]
    [InlineData(4, 3, null)]
    public void TheDialogAsksToTypeTheCountOnlyFromTheSetNumber(int? from, int selected, string? expected)
    {
        var cut = RenderList(from);
        Select(cut, selected);

        Click(cut);

        var popup = cut.WaitForComponent<PopupMessage>();
        Assert.Equal(expected, popup.Instance.TypeToConfirm);
    }

    [Fact]
    public void ByDefault_TheDialogIsShownWithoutTheTypingField()
    {
        var cut = RenderList(from: null);
        Select(cut, 30);

        Click(cut);

        var popup = cut.WaitForComponent<PopupMessage>();
        Assert.Empty(popup.FindAll("input"));
        Assert.False(ConfirmButton(popup).Instance.Disabled);

        ConfirmButton(popup).Find("button").Click();
        cut.WaitForAssertion(() => Assert.Equal(30, Assert.Single(requests).Items.Count));
    }

    [Fact]
    public void FromTheSetNumber_TheActionRunsOnlyAfterTheCountIsTyped()
    {
        var cut = RenderList(from: 2);
        Select(cut, 3);

        Click(cut);

        var popup = cut.WaitForComponent<PopupMessage>();
        Assert.True(ConfirmButton(popup).Instance.Disabled);

        popup.Find("input").Input("two");
        Assert.True(ConfirmButton(popup).Instance.Disabled);

        popup.Find("input").Input("three");
        ConfirmButton(popup).Find("button").Click();

        cut.WaitForAssertion(() => Assert.Equal(3, Assert.Single(requests).Items.Count));
    }

    // With "select all" the count is the list's total, not the rows on the page.
    [Fact]
    public void AllRowsSelected_AsksToTypeTheTotal()
    {
        var cut = RenderList(from: 2);
        Change(cut, list => list.SelectState.All = true);

        Click(cut);

        Assert.Equal("fifty", cut.WaitForComponent<PopupMessage>().Instance.TypeToConfirm);
    }

    [Fact]
    public void DisableConfirm_RunsTheActionWithoutADialog()
    {
        var cut = RenderList(from: 1, disableConfirm: true);
        Select(cut, 3);

        Click(cut);

        cut.WaitForAssertion(() => Assert.Equal(3, Assert.Single(requests).Items.Count));
        Assert.Empty(cut.FindComponents<PopupMessage>());
    }

    private IRenderedComponent<IncludeMudProviders> RenderList(int? from, bool disableConfirm = false)
    {
        var users = Enumerable.Range(1, 50).Select(x => new User { ID = x.ToString(), Name = $"User {x}", Email = $"user{x}@example.com" }).ToList();

        var buttonParameters = new Dictionary<string, object?>
        {
            ["Endpoint"] = "Users/bulk",
            ["ConfirmByTypingCountFrom"] = from,
            ["DisableConfirm"] = disableConfirm,
        };

        var cut = Render<IncludeMudProviders>(host => host.AddChildContent<ShiftListTestActionButton>(list =>
        {
            list.Add(x => x.Users, users);
            foreach (var parameter in buttonParameters)
                list.AddUnmatched(parameter.Key, parameter.Value);
        }));

        cut.WaitForAssertion(() => Assert.True(Button(cut).Instance.Disabled));

        return cut;
    }

    private static IRenderedComponent<ActionButton<User>> Button(IRenderedComponent<IncludeMudProviders> cut)
        => cut.FindComponent<ActionButton<User>>();

    private static IRenderedComponent<MudButtonExtended> ConfirmButton(IRenderedComponent<PopupMessage> popup)
        => popup.FindComponents<MudButtonExtended>().First(x => x.Instance.KeyboardKey == KeyboardKeys.KeyS);

    private static void Select(IRenderedComponent<IncludeMudProviders> cut, int count)
        => Change(cut, list =>
        {
            foreach (var user in list.Values!.Take(count))
                list.SelectState.Toggle(user);
        });

    private static void Change(IRenderedComponent<IncludeMudProviders> cut, Action<ShiftList<User>> change)
    {
        change(cut.FindComponent<ShiftList<User>>().Instance);
        cut.FindComponent<ShiftListTestActionButton>().Render();
        cut.WaitForAssertion(() => Assert.False(Button(cut).Instance.Disabled));
    }

    private static void Click(IRenderedComponent<IncludeMudProviders> cut)
        => cut.Find("button.action-button").Click();
}
