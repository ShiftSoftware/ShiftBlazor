using System.Net;
using System.Net.Http.Json;
using Microsoft.JSInterop;
using RichardSzalay.MockHttp;
using ShiftBlazor.Tests.Shared.DTOs;
using ShiftSoftware.ShiftBlazor.Enums;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftList;

public class ShiftListDialogTests : ShiftBlazorTestContext
{
    [Fact]
    public async Task ADialogThatFailsToOpenDoesNotCountAsOpen()
    {
        MockHttp.Clear();
        MockHttp.When(HttpMethod.Get, BaseUrl + "/Users").Respond(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new ODataDTO<User> { Count = 0, Value = [] }),
        });
        var cut = Render<ShiftList<User>>(p => p.Add(x => x.EntitySet, "Users"));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Instance.DataGrid));
        JSInterop.SetupVoid("open", _ => true).SetException(new JSException("blocked"));

        // While the flag is on, the list ignores every closed form, so it would never reload again.
        await Assert.ThrowsAsync<JSException>(() =>
            cut.InvokeAsync(() => cut.Instance.OpenDialog(typeof(DummyComponent), "1", ModalOpenMode.NewTab)));

        Assert.False(cut.Instance.IsModalOpen);
    }
}
