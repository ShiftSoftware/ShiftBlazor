using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftBlazor.Utils;
using ShiftSoftware.TypeAuth.Core;
using ShiftSoftware.TypeAuth.Core.Actions;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

[ActionTree("List state tests", "Actions used by ShiftListStateTests")]
public class ListStateActions
{
    public static readonly ReadAction Users = new("Users");
}

/// <summary>What the list shows when it has no rows to show, and why it has none.</summary>
public class ShiftListStateTests : ShiftBlazorTestContext
{
    private IRenderedComponent<ShiftList<User>> RenderList(Func<HttpResponseMessage> answer)
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(_ => answer());
        return Render<ShiftList<User>>(p => p.Add(x => x.EntitySet, "Users"));
    }

    private static HttpResponseMessage Rows(params User[] users) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new ODataDTO<User> { Count = users.Length, Value = [.. users] }),
    };

    private static HttpResponseMessage Broken() => new(HttpStatusCode.InternalServerError) { Content = new StringContent("oops") };

    [Fact]
    public async Task AnErrorIsShownOnceAndCanBeRetried()
    {
        var works = false;
        var cut = RenderList(() => works ? Rows(new User { ID = "7", Name = "Sara", Email = "" }) : Broken());

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[role=alert]")));
        Assert.Empty(Services.GetRequiredService<ISnackbar>().ShownSnackbars);

        works = true;
        await cut.InvokeAsync(() => cut.Find("button.shift-data-state-retry").Click());

        cut.WaitForAssertion(() => Assert.Contains("7", cut.Find(".mud-table-body tr.mud-table-row").TextContent));
        Assert.Empty(cut.FindAll("[role=alert]"));
    }

    [Theory]
    [InlineData("<html>Bad gateway</html>")]
    [InlineData("""{"title":"An error occurred while processing your request.","status":502}""")]
    public void AnErrorWithoutAMessageForTheUserGivesTheStatus(string body)
    {
        var cut = RenderList(() => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent(body) });

        cut.WaitForAssertion(() => Assert.Contains("502", cut.Instance.ErrorMessage));
        Assert.Single(cut.FindAll("[role=alert]"));
    }

    [Fact]
    public void AnEmptyListSaysSo()
    {
        var cut = RenderList(() => Rows());

        cut.WaitForAssertion(() => Assert.Contains("No Items Found", cut.Find(".shift-data-state-empty").TextContent));
        Assert.Empty(cut.FindAll("[role=alert]"));
    }

    [Fact]
    public void ALoadingListShowsPlaceholdersAndTellsScreenReaders()
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(_ => new TaskCompletionSource<HttpResponseMessage>().Task);
        var cut = Render<ShiftList<User>>(p => p.Add(x => x.EntitySet, "Users"));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".shift-data-state-loading .mud-skeleton")));
        Assert.Contains("Loading", cut.Find("[role=status]").TextContent);
    }

    private void DenyEverything()
    {
        Services.RemoveAll<ITypeAuthService>();
        Services.AddSingleton<ITypeAuthService>(new TypeAuthContextBuilder()
            .AddActionTree<ListStateActions>()
            .AddAccessTree("{}")
            .Build());
    }

    [Fact]
    public void AUserWithoutPermissionIsTold()
    {
        DenyEverything();
        var requests = 0;
        MockHttp.Clear();
        MockHttp.When("*").Respond(_ => { requests++; return Rows(); });

        var cut = Render<ShiftList<User>>(p => p
            .Add(x => x.EntitySet, "Users")
            .Add(x => x.Title, "Customers")
            .Add(x => x.TypeAuthAction, ListStateActions.Users));

        var notice = cut.Find(".shift-data-state-noaccess");
        Assert.Contains("permission", notice.TextContent);
        Assert.Contains("Customers", cut.Markup);
        Assert.Equal(0, requests);
    }

    [Fact]
    public void AListInsideAFormStaysHiddenWithoutPermission()
    {
        DenyEverything();

        var cut = Render<ShiftList<User>>(p => p
            .Add(x => x.EntitySet, "Users")
            .Add(x => x.TypeAuthAction, ListStateActions.Users)
            .AddCascadingValue(FormHelper.ParentReadOnlyName, (bool?)false));

        Assert.Empty(cut.Markup.Trim());
    }
}
