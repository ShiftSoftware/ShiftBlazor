using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftBlazor.Tests.Viewer.Components.ShiftList;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

public class ActionButtonTests : ShiftBlazorTestContext
{
    private async Task<IRenderedComponent<ShiftListTestActionButtonRun>> RenderWithASelectedRow(
        Action<ComponentParameterCollectionBuilder<ShiftListTestActionButtonRun>> parameters)
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new ODataDTO<User> { Count = 1, Value = [new User { ID = "1", Name = "Sara", Email = "" }] }),
        });
        MockHttp.When(HttpMethod.Post, BaseUrl + "/Broken").Respond(HttpStatusCode.InternalServerError, "text/plain", "oops");

        var cut = Render(parameters);
        cut.WaitForAssertion(() => Assert.Single(cut.FindComponents<MudCheckBox<bool>>()));
        await cut.InvokeAsync(() => cut.FindComponent<MudCheckBox<bool>>().Find("input").Change(true));
        Assert.False(Button(cut).HasAttribute("disabled"));
        return cut;
    }

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<ShiftListTestActionButtonRun> cut) => cut.Find("button.test-action");

    private List<Snackbar> Messages => Services.GetRequiredService<ISnackbar>().ShownSnackbars.ToList();

    [Fact]
    public async Task TheButtonIsOffWhileTheActionRuns()
    {
        var runs = 0;
        var finish = new TaskCompletionSource<bool>();
        var cut = await RenderWithASelectedRow(p => p.Add(x => x.OnClickGetItems, async _ => { runs++; return await finish.Task; }));

        var first = cut.InvokeAsync(() => cut.FindComponent<ActionButton<User>>().Instance.OnClick.InvokeAsync(new MouseEventArgs()));
        cut.WaitForAssertion(() => Assert.True(Button(cut).HasAttribute("disabled")));

        // A second click that was already on its way must not start the action again.
        _ = cut.InvokeAsync(() => cut.FindComponent<ActionButton<User>>().Instance.OnClick.InvokeAsync(new MouseEventArgs()));
        Assert.Equal(1, runs);

        finish.SetResult(false);
        await first;
        cut.WaitForAssertion(() => Assert.False(Button(cut).HasAttribute("disabled")));
    }

    public static TheoryData<string> Actions => ["items", "click", "endpoint"];

    private static void Failing(ComponentParameterCollectionBuilder<ShiftListTestActionButtonRun> p, string action)
    {
        if (action == "items") p.Add(x => x.OnClickGetItems, _ => throw new InvalidOperationException("boom"));
        if (action == "click") p.Add(x => x.OnClick, () => throw new InvalidOperationException("boom"));
        if (action == "endpoint") p.Add(x => x.Endpoint, "Broken");
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public async Task AFailureAlwaysShowsAMessage(string action)
    {
        var cut = await RenderWithASelectedRow(p => Failing(p, action));

        await cut.InvokeAsync(() => Button(cut).Click());

        cut.WaitForAssertion(() => Assert.Equal(Severity.Error, Assert.Single(Messages).Severity));
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public async Task TheAppGetsTheErrorAndCanHandleItItself(string action)
    {
        Exception? error = null;
        var cut = await RenderWithASelectedRow(p =>
        {
            Failing(p, action);
            p.Add(x => x.OnError, e => { error = e; return ValueTask.FromResult(false); });
        });

        await cut.InvokeAsync(() => Button(cut).Click());

        cut.WaitForAssertion(() => Assert.NotNull(error));
        cut.WaitForAssertion(() => Assert.False(Button(cut).HasAttribute("disabled")));
        Assert.Empty(Messages);
    }

    [Fact]
    public async Task AnActionThatReturnsFalseExplainsItself()
    {
        // The app decided this, so it has told the user why. A second message would only confuse.
        var cut = await RenderWithASelectedRow(p => p.Add(x => x.OnClickGetItems, _ => ValueTask.FromResult(false)));

        await cut.InvokeAsync(() => Button(cut).Click());

        Assert.Empty(Messages);
    }
}
