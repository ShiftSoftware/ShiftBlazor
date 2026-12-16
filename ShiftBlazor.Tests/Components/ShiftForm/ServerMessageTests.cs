using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftEntity.Core.Extensions;
using ShiftSoftware.ShiftEntity.Model;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

/// <summary>
/// The server can send a message with its answer. A message on a success must look like one, and must stay on
/// screen when the form moves to the address of the new record.
/// </summary>
public class ServerMessageTests : ShiftBlazorTestContext
{
    private const string Text = "Saved, please also check the city";

    private NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    private static ShiftEntityResponse<SampleDTO> Answer(string id, bool message = true) => new()
    {
        Entity = new SampleDTO { ID = id, Name = "Sara", LastName = "Ali" },
        Message = message ? new Message { Title = Text } : null,
    };

    private static void AssertLooksLike(PopupMessage popup, bool success)
    {
        Assert.Equal(Text, popup.Message.Title);
        Assert.Equal(success ? Color.Success : Color.Error, popup.Color);
        Assert.Equal(success ? Icons.Material.Filled.CheckCircle : Icons.Material.Filled.Error, popup.Icon);
    }

    private async Task<IRenderedComponent<ShiftEntityForm<SampleDTO>>> Save(FormOnSaveAction action = FormOnSaveAction.ViewFormOnSave)
    {
        var host = Render<EntityFormWithFields>(p => p.Add(x => x.Endpoint, "Probe").Add(x => x.OnSaveAction, action));
        host.FindAll("input")[0].Change("Sara");
        host.FindAll("input")[1].Change("Ali");

        var form = host.FindComponent<ShiftEntityForm<SampleDTO>>();
        await host.InvokeAsync(() => form.Instance.SubmitHandler(form.Instance.EditContext));
        return form;
    }

    [Fact]
    public async Task ShouldKeepTheMessageOfACreateAfterTheAddressChanges()
    {
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Probe")).RespondJson(Answer("7"));
        var providers = Render<IncludeMudProviders>();

        var form = await Save();

        Assert.EndsWith("/7", Nav.Uri);
        Assert.Equal(FormModes.View, form.Instance.Mode);
        Assert.Equal(FormTasks.None, form.Instance.TaskInProgress);
        providers.WaitForAssertion(() => AssertLooksLike(providers.FindComponents<PopupMessage>().Single().Instance, success: true));
    }

    [Theory]
    [InlineData(FormOnSaveAction.ResetFormOnSave)]
    [InlineData(FormOnSaveAction.CloseFormOnSave)]
    public async Task ShouldShowTheMessageOnceForTheOtherSaveActions(FormOnSaveAction action)
    {
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Probe")).RespondJson(Answer("7"));
        var providers = Render<IncludeMudProviders>();

        await Save(action);

        providers.WaitForAssertion(() => AssertLooksLike(providers.FindComponents<PopupMessage>().Single().Instance, success: true));
    }

    /// <summary>An answer without the record is unusual, but its message must still reach the user.</summary>
    [Fact]
    public async Task ShouldShowTheMessageWhenTheAnswerHasNoRecord()
    {
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Probe")).RespondJson(new ShiftEntityResponse<SampleDTO> { Message = new Message { Title = Text } });
        var providers = Render<IncludeMudProviders>();

        await Save();

        providers.WaitForAssertion(() => AssertLooksLike(providers.FindComponents<PopupMessage>().Single().Instance, success: true));
    }

    [Fact]
    public async Task ShouldShowAFailedSaveAsAnError()
    {
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Probe"))
            .Respond(HttpStatusCode.BadRequest, "application/json", System.Text.Json.JsonSerializer.Serialize(new ShiftEntityResponse<SampleDTO> { Message = new Message { Title = Text } }));
        var providers = Render<IncludeMudProviders>();

        var form = await Save();

        Assert.Equal(FormModes.Create, form.Instance.Mode);
        providers.WaitForAssertion(() => AssertLooksLike(providers.FindComponents<PopupMessage>().Single().Instance, success: false));
    }

    [Fact]
    public void ShouldShowAMessageThatComesWithAnOpenedRecord()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl.AddUrlPath("Probe/7")).RespondJson(Answer("7"));
        var providers = Render<IncludeMudProviders>();

        Render<EntityFormWithFields>(p => p.Add(x => x.Endpoint, "Probe").Add(x => x.Key, "7"));

        providers.WaitForAssertion(() => AssertLooksLike(providers.FindComponents<PopupMessage>().Single().Instance, success: true));
    }
}
