using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.TypeAuth.Core;
using ShiftSoftware.TypeAuth.Core.Actions;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.AuthorizedNavs;

[ActionTree("Boolean access test", "")]
public class BooleanAccessTestActions
{
    // A yes/no right. TypeAuth stores "yes" as Maximum ("m"), and the server checks it with CanAccess.
    public static readonly BooleanAction Logs = new("Logs", "");

    // A normal right with Read, Write and Delete.
    public static readonly ReadWriteDeleteAction Cars = new("Cars", "");
}

/// <summary>
/// The list, the menu link and the menu group must ask the same question as the server.
/// For a boolean action that question is CanAccess (Maximum). Read, Write and Delete do not count.
/// For every other action the old check stays.
/// </summary>
public class BooleanActionAccessTests : ShiftBlazorTestContext
{
    // The user has the yes/no right.
    private const string HasLogs = "{\"BooleanAccessTestActions\":{\"Logs\":[\"m\"]}}";

    // The user has nothing.
    private const string HasNothing = "{}";

    // The user has only Read on the parent group. TypeAuth copies that Read to every child, the yes/no right too.
    private const string ParentReadOnly = "{\"BooleanAccessTestActions\":[\"r\"]}";

    private void GiveUser(string accessTree)
    {
        Services.RemoveAll<ITypeAuthService>();
        Services.AddSingleton<ITypeAuthService>(new TypeAuthContextBuilder()
            .AddActionTree<BooleanAccessTestActions>()
            .AddAccessTree(accessTree)
            .Build());
    }

    private bool LinkIsVisible(ShiftSoftware.TypeAuth.Core.Actions.Action action)
        => Render<AuthorizedMudNavLink>(p => p
            .Add(x => x.TypeAuthAction, action)
            .AddChildContent("LINK"))
            .Markup.Contains("LINK");

    private bool GroupIsVisible(ShiftSoftware.TypeAuth.Core.Actions.Action action)
        => Render<AuthorizedMudNavGroup>(p => p
            .Add(x => x.TypeAuthActions, [action])
            .Add(x => x.Title, "GROUP"))
            .Markup.Contains("GROUP");

    private IRenderedComponent<ShiftList<SampleDTO>> RenderList(ShiftSoftware.TypeAuth.Core.Actions.Action action)
        => Render<ShiftList<SampleDTO>>(p => p
            .Add(x => x.EntitySet, "Product")
            .Add(x => x.Title, "LIST")
            .Add(x => x.ComponentType, typeof(DummyComponent))
            .Add(x => x.TypeAuthAction, action));

    // ---- The user has the yes/no right ----

    [Fact]
    public void A_user_with_the_yes_right_sees_the_link()
    {
        GiveUser(HasLogs);
        Assert.True(LinkIsVisible(BooleanAccessTestActions.Logs));
    }

    [Fact]
    public void A_user_with_the_yes_right_sees_the_group()
    {
        GiveUser(HasLogs);
        Assert.True(GroupIsVisible(BooleanAccessTestActions.Logs));
    }

    [Fact]
    public void A_user_with_the_yes_right_sees_the_list()
    {
        GiveUser(HasLogs);
        Assert.True(RenderList(BooleanAccessTestActions.Logs).HasComponent<MudDataGrid<SampleDTO>>());
    }

    // ---- The user does not have the yes/no right ----

    [Fact]
    public void A_user_without_the_right_does_not_see_the_link_the_group_or_the_list()
    {
        GiveUser(HasNothing);
        Assert.False(LinkIsVisible(BooleanAccessTestActions.Logs));
        Assert.False(GroupIsVisible(BooleanAccessTestActions.Logs));
        Assert.False(RenderList(BooleanAccessTestActions.Logs).HasComponent<MudDataGrid<SampleDTO>>());
    }

    // ---- The user has only Read on the parent group ----

    [Fact]
    public void Read_on_the_parent_group_does_not_show_a_boolean_link_group_or_list()
    {
        GiveUser(ParentReadOnly);
        // Control: the server says no to this user.
        Assert.False(Services.GetRequiredService<ITypeAuthService>().CanAccess(BooleanAccessTestActions.Logs));

        Assert.False(LinkIsVisible(BooleanAccessTestActions.Logs));
        Assert.False(GroupIsVisible(BooleanAccessTestActions.Logs));
        Assert.False(RenderList(BooleanAccessTestActions.Logs).HasComponent<MudDataGrid<SampleDTO>>());
    }

    // ---- The Add button ----

    [Fact]
    public void The_add_button_stays_hidden_for_a_boolean_action()
    {
        // Even when the user also has Write on it, "yes" means "may see", not "may add".
        GiveUser("{\"BooleanAccessTestActions\":{\"Logs\":[\"m\",\"r\",\"w\",\"d\"]}}");
        Assert.False(RenderList(BooleanAccessTestActions.Logs).Instance.RenderAddButton);
    }

    [Fact]
    public void A_group_with_a_boolean_and_a_normal_action_shows_for_the_yes_right_alone()
    {
        GiveUser(HasLogs);
        var group = Render<AuthorizedMudNavGroup>(p => p
            .Add(x => x.TypeAuthActions, [BooleanAccessTestActions.Cars, BooleanAccessTestActions.Logs])
            .Add(x => x.Title, "GROUP"));
        Assert.Contains("GROUP", group.Markup);
    }

    // ---- Normal actions: nothing changes ----

    // bUnit allows one user per test, because services cannot change after the first render.
    [Theory]
    [InlineData("r")]
    [InlineData("w")]
    [InlineData("d")]
    public void A_normal_action_still_shows_the_link_and_group_for_read_write_or_delete(string access)
    {
        GiveUser($"{{\"BooleanAccessTestActions\":{{\"Cars\":[\"{access}\"]}}}}");
        Assert.True(LinkIsVisible(BooleanAccessTestActions.Cars), "link");
        Assert.True(GroupIsVisible(BooleanAccessTestActions.Cars), "group");
    }

    [Theory]
    [InlineData("\"r\"", true, false)]
    [InlineData("\"r\",\"w\"", true, true)]
    [InlineData("\"w\"", false, false)]
    public void A_normal_action_still_needs_read_for_the_list_and_write_for_the_add_button(string accessList, bool listShown, bool addShown)
    {
        GiveUser($"{{\"BooleanAccessTestActions\":{{\"Cars\":[{accessList}]}}}}");
        var list = RenderList(BooleanAccessTestActions.Cars);
        Assert.Equal(listShown, list.HasComponent<MudDataGrid<SampleDTO>>());
        if (listShown)
            Assert.Equal(addShown, list.Instance.RenderAddButton);
    }

    [Fact]
    public void A_normal_action_without_any_right_hides_the_link_the_group_and_the_list()
    {
        GiveUser(HasNothing);
        Assert.False(LinkIsVisible(BooleanAccessTestActions.Cars));
        Assert.False(GroupIsVisible(BooleanAccessTestActions.Cars));
        Assert.False(RenderList(BooleanAccessTestActions.Cars).HasComponent<MudDataGrid<SampleDTO>>());
    }
}
