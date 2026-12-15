using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftEntity.Core.Extensions;
using ShiftSoftware.ShiftEntity.Model;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

/// <summary>The content of a form can read the form and save it through its context.</summary>
public class FormChildContextTests : ShiftBlazorTestContext
{
    private readonly MockedRequest _posts;
    private readonly MockedRequest _puts;

    public FormChildContextTests()
    {
        var answer = new ShiftEntityResponse<SampleDTO> { Entity = new() { ID = "7", Name = "Sara", LastName = "Ali" } };
        MockHttp.When(HttpMethod.Get, BaseUrl.AddUrlPath("Probe/7")).RespondJson(answer);
        _posts = MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Probe"));
        _posts.RespondJson(answer);
        _puts = MockHttp.When(HttpMethod.Put, BaseUrl.AddUrlPath("Probe/7"));
        _puts.RespondJson(answer);
    }

    private IRenderedComponent<FormWithOwnSaveButton> Open(object? key, FormModes mode)
    {
        Render<IncludeMudProviders>();
        var host = Render<FormWithOwnSaveButton>(p => p.Add(x => x.Key, key).Add(x => x.Mode, mode));
        host.WaitForAssertion(() => Assert.Equal(FormTasks.None, host.Instance.Context.CurrentTask));
        return host;
    }

    [Fact]
    public async Task ShouldSaveANewRecordFromTheContent()
    {
        var host = Open(null, FormModes.Create);

        Assert.Null(host.Instance.Context.Key);
        Assert.False(host.Instance.Context.IsDirty);

        host.FindAll("input")[0].Change("Sara");
        host.FindAll("input")[1].Change("Ali");
        Assert.True(host.Instance.Context.IsDirty);

        await host.Find("#own-save").ClickAsync(new());

        host.WaitForAssertion(() => Assert.Equal(FormModes.View, host.Instance.Context.Mode));
        Assert.Equal(1, MockHttp.GetMatchCount(_posts));
        Assert.Equal("7", host.Instance.Context.Key);
        Assert.False(host.Instance.Context.IsDirty);
    }

    [Fact]
    public async Task ShouldNotSaveAnInvalidRecord()
    {
        var host = Open(null, FormModes.Create);

        await host.Find("#own-save").ClickAsync(new());

        Assert.Equal(0, MockHttp.GetMatchCount(_posts));
        Assert.Equal(FormModes.Create, host.Instance.Context.Mode);
    }

    /// <summary>Like the save button of the form, which is not there while the user only reads the record.</summary>
    [Fact]
    public async Task ShouldSaveOnlyWhileEditing()
    {
        var host = Open("7", FormModes.View);

        await host.Find("#own-save").ClickAsync(new());
        Assert.Equal(0, MockHttp.GetMatchCount(_puts));

        await host.InvokeAsync(() => host.Instance.Context.SetMode(FormModes.Edit));
        await host.Find("#own-save").ClickAsync(new());

        Assert.Equal(1, MockHttp.GetMatchCount(_puts));
    }
}
