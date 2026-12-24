using Microsoft.Extensions.DependencyInjection;
using ShiftSoftware.ShiftBlazor.Enums;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

/// <summary>After a save, the address of the page must point to the saved record, and nothing else in it may change.</summary>
public class FormAddressTests : ShiftBlazorTestContext
{
    [Theory]
    // A new record: its key goes after the path, before the query.
    [InlineData(FormTasks.Save, null, "/Product", "/Product/99")]
    [InlineData(FormTasks.Save, null, "/Product/", "/Product/99")]
    [InlineData(FormTasks.Save, null, "/Product?tab=2", "/Product/99?tab=2")]
    [InlineData(FormTasks.Save, null, "/Product?tab=2#notes", "/Product/99?tab=2#notes")]
    // Save as New: only the part of the path that is the old key changes.
    [InlineData(FormTasks.SaveAsNew, "12", "/Product/12", "/Product/99")]
    [InlineData(FormTasks.SaveAsNew, "12", "/Product/12?copyFrom=12", "/Product/99?copyFrom=12")]
    [InlineData(FormTasks.SaveAsNew, "12", "/Product12/12", "/Product12/99")]
    [InlineData(FormTasks.SaveAsNew, "12", "/Company/12/Product/12", "/Company/12/Product/99")]
    [InlineData(FormTasks.SaveAsNew, "a b", "/Product/a%20b", "/Product/99")]
    // The key is not in the path, for example when the form is one part of a page.
    [InlineData(FormTasks.SaveAsNew, "12", "/Dashboard?id=12", "/Dashboard?id=12")]
    [InlineData(FormTasks.SaveAsNew, "local", "/Product", "/Product")]
    public async Task ShouldPutTheNewKeyInThePath(FormTasks task, string? oldKey, string before, string after)
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        var form = Render<ShiftEntityForm<SampleDTO>>(p => p.Add(x => x.Endpoint, "Product"));
        nav.NavigateTo(before);

        await form.InvokeAsync(async () =>
        {
            form.Instance.Key = oldKey;
            form.Instance.TaskInProgress = task;
            await form.Instance.UpdateUrl("99");
        });

        Assert.Equal(nav.BaseUri.TrimEnd('/') + after, nav.Uri);
        Assert.Equal("99", form.Instance.Key);
    }
}
