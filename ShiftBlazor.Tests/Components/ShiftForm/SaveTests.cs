using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftEntity.Core.Extensions;
using ShiftSoftware.ShiftEntity.Model;
using ShiftSoftware.TypeAuth.Core;
using ShiftSoftware.TypeAuth.Core.Actions;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

/// <summary>Save as New, and saves that the server refuses.</summary>
public class SaveTests : ShiftBlazorTestContext
{
    private static ShiftEntityResponse<SampleDTO> Answer(string id, string name) => new()
    {
        Entity = new SampleDTO { ID = id, Name = name, LastName = "Ali" },
    };

    private async Task<IRenderedComponent<ShiftEntityForm<SampleDTO>>> Edit()
    {
        MockHttp.When(HttpMethod.Get, BaseUrl.AddUrlPath("Probe/7")).RespondJson(Answer("7", "Sara"));
        var host = Render<EntityFormWithFields>(p => p.Add(x => x.Endpoint, "Probe").Add(x => x.Key, "7").Add(x => x.OnSaveAction, FormOnSaveAction.ViewFormOnSave));
        var form = host.FindComponent<ShiftEntityForm<SampleDTO>>();
        form.WaitForAssertion(() => Assert.Equal("Sara", form.Instance.Value.Name));
        await form.InvokeAsync(() => form.Instance.EditItem());
        form.FindAll("input")[0].Change("Omar");
        return form;
    }

    private static Task Save(IRenderedComponent<ShiftEntityForm<SampleDTO>> form, FormTasks task) =>
        form.InvokeAsync(() => form.Instance.SubmitHandler(form.Instance.EditContext, task));

    [Fact]
    public async Task ShouldCreateASecondRecordOnSaveAsNew()
    {
        var providers = Render<IncludeMudProviders>();
        string? sent = null;
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Probe")).Respond(async request =>
        {
            sent = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage { Content = new StringContent(JsonSerializer.Serialize(Answer("8", "Omar")), System.Text.Encoding.UTF8, "application/json") };
        });
        var form = await Edit();

        await form.Find("footer button[aria-label='More ways to save']").ClickAsync(new());
        providers.WaitForAssertion(() => Assert.Contains("Save as New", providers.Markup));
        await providers.FindAll(".mud-menu-item").Single().ClickAsync(new());

        form.WaitForAssertion(() => Assert.Equal(FormModes.View, form.Instance.Mode));
        Assert.Equal("8", form.Instance.Key);
        Assert.Equal("8", form.Instance.Value.ID);

        var record = JsonSerializer.Deserialize<SampleDTO>(sent!, JsonSerializerOptions.Web)!;
        Assert.Null(record.ID);
        Assert.Equal("Omar", record.Name);
    }

    /// <summary>The record that is open is still the old one when the copy could not be saved.</summary>
    [Fact]
    public async Task ShouldStayOnTheOldRecordWhenSaveAsNewFails()
    {
        var providers = Render<IncludeMudProviders>();
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Probe")).Respond(HttpStatusCode.InternalServerError);
        var form = await Edit();

        await Save(form, FormTasks.SaveAsNew);

        Assert.Equal(FormModes.Edit, form.Instance.Mode);
        Assert.Equal("7", form.Instance.Key);
        Assert.Equal("7", form.Instance.Value.ID);
        Assert.Equal("Omar", form.Instance.Value.Name);
        providers.WaitForAssertion(() => Assert.Contains("Could not Save", providers.Markup));
    }

    [Fact]
    public async Task ShouldShowTheErrorOfTheServerOnItsField()
    {
        var providers = Render<IncludeMudProviders>();
        MockHttp.When(HttpMethod.Put, BaseUrl.AddUrlPath("Probe/7")).Respond(HttpStatusCode.BadRequest, "application/json", JsonSerializer.Serialize(new ShiftEntityResponse<SampleDTO>
        {
            Message = new Message
            {
                Title = "Not valid",
                SubMessages = [new Message { For = "Name", SubMessages = [new Message { Title = "This name is taken" }] }],
            },
        }));
        var form = await Edit();

        await Save(form, FormTasks.Save);

        Assert.Equal(FormModes.Edit, form.Instance.Mode);
        form.WaitForAssertion(() => Assert.Contains("This name is taken", form.Find(".form-body").TextContent));
        Assert.Empty(providers.FindComponents<PopupMessage>());
    }

    public class NoAccessActions
    {
        public static readonly ReadWriteDeleteAction Item = new("Item");
    }

    [Fact]
    public void ShouldNameTheFormWhenAccessIsDenied()
    {
        Services.RemoveAll<ITypeAuthService>();
        Services.AddSingleton<ITypeAuthService>(new TypeAuthContextBuilder().AddActionTree<NoAccessActions>().Build());

        var form = Render<ShiftFormBasic<SampleDTO>>(p => p.Add(x => x.TypeAuthAction, NoAccessActions.Item));

        var text = form.Find(".form-body .mud-alert").TextContent;
        Assert.Contains("Form", text);

        form.Render(p => p.Add(x => x.Title, "Invoice"));
        Assert.Contains("Invoice", form.Find(".form-body .mud-alert").TextContent);
    }
}
