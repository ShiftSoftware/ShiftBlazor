using System.Text.Json;
using ShiftSoftware.ShiftEntity.Core.Extensions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using ShiftSoftware.ShiftBlazor.Enums;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

public class ShiftEntityFormTests : ShiftBlazorTestContext
{
    public readonly string path = "Product";

    [Fact]
    public void ShouldInheritShiftFormBasic()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
        );

        Assert.IsAssignableFrom<ShiftFormBasic<SampleDTO>>(comp.Instance);
    }

    [Fact]
    public void ShouldThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => Render<ShiftEntityForm<SampleDTO>>());
    }

    [Fact]
    public void ShouldOpenInCreateMode()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
        );

        Assert.Equal(FormModes.Create, comp.Instance.Mode);
    }

    [Fact]
    public void ShouldOpenInViewMode()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.Key, "1")
        );

        Assert.Equal(FormModes.View, comp.Instance.Mode);
    }

    //[Fact]
    //public void ShouldAllowSettingMode()
    //{
    //    var comp = Render<ShiftEntityForm<Sample>>(parameters => parameters
    //        .Add(p => p.Endpoint, path)
    //        .Add(p => p.Mode, Form.Modes.Archive)
    //    );

    //    Assert.Equal(Form.Modes.Archive, comp.Instance.Mode);
    //}

    //[Fact]
    public void ShouldRenderHeaderToolbarButtonsCorrectly()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.Key, "1")
        );

        var buttons = comp.FindComponent<MudToolBar>().FindComponents<MudButton>();

        Assert.All(buttons, x => x.Instance.Disabled.Equals(false));
    }

    [Fact]
    public void ShouldDisableHeaderToolbarButtons()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
        );

        var buttons = comp.FindComponent<MudToolBar>().FindComponents<MudButton>();

        Assert.All(buttons, x => x.Instance.Disabled.Equals(true));
    }

    //[Fact]
    public void ShouldDisableDeleteButton()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.Key, "1")
            .Add(p => p.DisableDelete, true)
        );

        var button = comp.FindComponent<MudToolBar>()
            .FindComponents<MudTooltip>()
            .First(x => x.Instance.Text == "Delete")
            .FindComponent<MudButton>()
            .Instance;

        Assert.True(button.Disabled);
    }

    [Fact]
    public void ShouldNotRenderDeleteButton()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.HideDelete, true)
        );

        var button = comp.FindComponent<MudToolBar>()
            .FindComponents<MudTooltip>()
            .FirstOrDefault(x => x.Instance.Text == "Delete");

        Assert.Null(button);
    }

    //[Fact]
    public void ShouldDisableEditButton()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.Key, "1")
            .Add(p => p.DisableEdit, true)
        );

        var button = comp.FindComponent<MudToolBar>()
            .FindComponents<MudTooltip>()
            .First(x => x.Instance.Text == "Edit")
            .FindComponent<MudButton>()
            .Instance;

        Assert.True(button.Disabled);
    }

    [Fact]
    public void ShouldNotRenderEditButton()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.HideEdit, true)
        );

        var button = comp.FindComponent<MudToolBar>()
            .FindComponents<MudTooltip>()
            .FirstOrDefault(x => x.Instance.Text == "Edit");

        Assert.Null(button);
    }

    //[Fact]
    public void ShouldDisableRevisionsButton()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.Key, "1")
            .Add(p => p.DisableRevisions, true)
        );

        var button = comp.FindComponent<MudToolBar>()
            .FindComponents<MudTooltip>()
            .First(x => x.Instance.Text == "View Revisions")
            .FindComponent<MudButton>()
            .Instance;

        Assert.True(button.Disabled);
    }

    [Fact]
    public void ShouldNotRenderRevisionsButton()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.HideRevisions, true)
        );

        var button = comp.FindComponent<MudToolBar>()
            .FindComponents<MudTooltip>()
            .FirstOrDefault(x => x.Instance.Text == "View Revisions");

        Assert.Null(button);
    }

    //[Fact]
    public void ShouldInvokePrintFunction()
    {
        var invoked = false;
        var taskStarted = false;
        var taskFinished = false;

        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.Key, "1")
            .Add(p => p.OnTaskStart, (task) => taskStarted = task.Data == FormTasks.Print)
            .Add(p => p.OnTaskFinished, (task) => taskFinished = task == FormTasks.Print)
        );

        var button = comp.FindComponent<MudToolBar>()
            .FindComponents<MudTooltip>()
            .FirstOrDefault(x => x.Instance.Text == "Print")?
            .FindComponent<MudButton>();

        Assert.NotNull(button);
        Assert.False(button.Instance.Disabled);

        button.Find("button").Click();

        comp.WaitForAssertion(() =>
        {
            Assert.True(taskStarted, "Print task failed to start");
            Assert.True(invoked);
            Assert.True(taskFinished, "Print task failed to finish");
        });
    }

    [Fact]
    public void ShouldAddFullPathToItemUrl()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
        );

        var url = BaseUrl.AddUrlPath(ApiBaseUrl, path);

        Assert.Equal(url, comp.Instance.ItemUrl);
    }

    [Fact]
    public void ShouldAddFullPathToItemUrlWithItemKey()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Key, "1")
            .Add(p => p.Endpoint, path)
        );

        var url = BaseUrl.AddUrlPath(ApiBaseUrl, path, "1");

        Assert.Equal(url, comp.Instance.ItemUrl);
    }

    //[Fact]
    //public void ShouldHideSubmitButton()
    //{
    //    var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
    //        .Add(p => p.Key, "1")
    //        .Add(p => p.Endpoint, path)
    //    );

    //    Assert.True(comp.Instance.HideSubmit);
    //}

    [Fact]
    public void ShouldHaveCreateAsSubmitButtonText()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
        );

        Assert.Equal("Create", comp.Instance._SubmitText);
    }

    //[Fact]
    public void ShouldHaveSaveAsSubmitButtonText()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Key, "1")
            .Add(p => p.Endpoint, path)
        );

        var button = comp.FindComponent<MudToolBar>()
            .FindComponents<MudTooltip>()
            .First(x => x.Instance.Text == "Edit")
            .Find("button");

        button.Click();

        Assert.Equal("Save", comp.Instance._SubmitText);
    }

    [Fact]
    public void ShouldFetchItem()
    {
        var taskInprogress = FormTasks.None;

        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Key, "1")
            .Add(p => p.Endpoint, path)
            .Add(p => p.OnTaskStart, (task) => taskInprogress = task.Data)
        );

        comp.WaitForAssertion(() =>
        {
            Assert.Equal(FormTasks.Fetch, taskInprogress);
            Assert.Equivalent(Values.First(), comp.Instance.Value);
        });
    }

    [Fact]
    public async Task ShouldKeepACopyOfOriginalValue()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Key, "1")
            .Add(p => p.Endpoint, path)
        );

        comp.WaitForAssertion(() => Assert.NotNull(comp.Instance.OriginalValue));

        var item = JsonSerializer.Deserialize<SampleDTO>(comp.Instance.OriginalValue);
        Assert.Equivalent(comp.Instance.Value, item);

        comp.Instance.Value.Name = "Sample Name Changed";
        await comp.InvokeAsync(() => comp.Instance.RestoreOriginalValue());

        Assert.Equivalent(comp.Instance.Value, item);


    }

    /// <summary>The copy is made before anybody can change the value, so Cancel never restores a changed one.</summary>
    [Fact]
    public async Task ShouldCopyTheOriginalValueBeforeItCanChange()
    {
        var comp = Render<ShiftEntityForm<SampleDTO>>(p => p.Add(x => x.Endpoint, path).Add(x => x.Key, "1"));
        var value = new SampleDTO { ID = "1", Name = "before" };

        await comp.InvokeAsync(async () =>
        {
            await comp.Instance.SetValue(value);
            value.Name = "after";
        });

        Assert.Contains("before", comp.Instance.OriginalValue);
        Assert.DoesNotContain("after", comp.Instance.OriginalValue);
    }

    /// <summary>Opens record 1 and clicks Delete. The list gets every task that starts or finishes after that.</summary>
    private (IRenderedComponent<IncludeMudProviders> Page, IRenderedComponent<ShiftEntityForm<SampleDTO>> Form, List<string> Tasks) ClickDelete()
    {
        var tasks = new List<string>();

        var page = Render<IncludeMudProviders>(_params => _params.AddChildContent<ShiftEntityForm<SampleDTO>>(
            parameters => parameters
                .Add(p => p.Key, "1")
                .Add(p => p.Endpoint, path)
                .Add(p => p.OnTaskStart, (ShiftEvent<FormTasks> task) => tasks.Add("start " + task.Data))
                .Add(p => p.OnTaskFinished, (FormTasks task) => tasks.Add("finish " + task))
        ));

        var form = page.FindComponent<ShiftEntityForm<SampleDTO>>();
        page.WaitForAssertion(() => Assert.Contains("finish Fetch", tasks));
        tasks.Clear();

        page.WaitForElement("button[aria-label=Delete]:not([disabled])").Click();
        page.WaitForAssertion(() => Assert.Single(page.FindComponents<PopupMessage>()));

        return (page, form, tasks);
    }

    private static Task AnswerDelete(IRenderedComponent<IncludeMudProviders> page, string button) =>
        page.InvokeAsync(() => page.FindComponent<PopupMessage>().FindAll("button").First(x => x.TextContent.Contains(button)).Click());

    [Fact]
    public async Task ShouldDeleteItemAfterConfirming()
    {
        var (page, form, tasks) = ClickDelete();

        // While the question is open nothing runs yet, so the form must not look busy.
        Assert.Equal(FormTasks.None, form.Instance.TaskInProgress);
        Assert.Empty(tasks);
        Assert.False(form.Instance.Value.IsDeleted);

        await AnswerDelete(page, "Delete");

        page.WaitForAssertion(() => Assert.Equal(["start Delete", "finish Delete"], tasks));
        Assert.True(form.Instance.Value.IsDeleted);
        Assert.Equal(FormTasks.None, form.Instance.TaskInProgress);
    }

    [Fact]
    public async Task ShouldNotDeleteItemAfterDeclining()
    {
        var (page, form, tasks) = ClickDelete();

        await AnswerDelete(page, "Cancel");

        page.WaitForAssertion(() => Assert.Empty(page.FindComponents<PopupMessage>()));
        Assert.Empty(tasks);
        Assert.False(form.Instance.Value.IsDeleted);
    }

    [Fact]
    public async Task ShouldAskOnceBeforeDeleting()
    {
        var (page, form, tasks) = ClickDelete();

        await form.InvokeAsync(() => form.Instance.DeleteItem());

        Assert.Single(page.FindComponents<PopupMessage>());

        // After an answer the question can be asked again.
        await AnswerDelete(page, "Cancel");
        _ = form.InvokeAsync(() => form.Instance.DeleteItem());

        page.WaitForAssertion(() => Assert.Single(page.FindComponents<PopupMessage>()));
        Assert.Empty(tasks);
    }

    //[Fact]
    //public void ShouldChangeToEditMode()
    //{
    //    var comp = Render<ShiftEntityForm<Sample>>(parameters => parameters
    //        .Add(p => p.Key, "1")
    //        .Add(p => p.Endpoint, path)
    //    );

    //    Assert.NotEqual(Form.Modes.Edit, comp.Instance.Mode);

    //    comp.FindComponent<MudToolBar>()
    //        .FindComponents<MudTooltip>()
    //        .First(x => x.Instance.Text == "Edit")
    //        .Find("button")
    //        .Click();

    //    Assert.Equal(Form.Modes.Edit, comp.Instance.Mode);
    //}

    //[Fact]
    public async Task ShouldRevertChanges()
    {
        var value = Values.First();

        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Key, "1")
            .Add(p => p.Endpoint, path)
        );

        comp.FindComponent<MudToolBar>()
            .FindComponents<MudTooltip>()
            .First(x => x.Instance.Text == "Edit")
            .Find("button")
            .Click();
        
        comp.Instance.Value.Name = "Sample 00";

        await comp.Instance.CancelChanges();

        // This is not supposed to work because EditContext.IsModified should return true
        // and the function should hang until user clicks on confirm button
        // but instead it returns false and processed to execute the rest of the function
        Assert.Equal(value.Name, comp.Instance.Value.Name);
    }

    [Fact]
    public async Task ShouldSetTitle()
    {
        var value = new SampleDTO
        {
            Name = "Sample 1",
            LastName = "Last"
        };

        var title = "this is a title";

        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.Value, value)
            .Add(p => p.Title, title)
        );

        Assert.EndsWith(title, comp.Instance.DocumentTitle);
        Assert.StartsWith("Creating new", comp.Instance.DocumentTitle);

        await comp.InvokeAsync(() => comp.Instance.ValidSubmitHandler(comp.Instance.EditContext));

        Assert.StartsWith("Viewing", comp.Instance.DocumentTitle);
        Assert.EndsWith($"{title} ({comp.Instance.Value.ID})", comp.Instance.DocumentTitle);

        await comp.InvokeAsync(() => comp.Instance.EditItem());

        Assert.StartsWith("Editing", comp.Instance.DocumentTitle);
        Assert.EndsWith($"{title} ({comp.Instance.Value.ID})", comp.Instance.DocumentTitle);
    }

    //[Fact]
    //public void ShouldReziseForm()
    //{
    //    var comp = Render<MudDialogInstance>(DialogParameters => DialogParameters
    //        .Add(p => p.Id, Guid.NewGuid())
    //        .Add(p => p.Title, "Dialog Title")
    //        .Add(p => p.Options, new DialogOptions { FullScreen = false })
    //        .Add<ShiftEntityForm<SampleDTO>>(p => p.Content, z => z
    //            .Add(p => p.Endpoint, path)
    //            .Add(p => p.Key, "1")
    //        )
    //    );

    //    var entityForm = comp.FindComponent<ShiftEntityForm<SampleDTO>>().Instance;

    //    Assert.False(entityForm.MudDialog!.Options.FullScreen);

    //    var maxButton = comp
    //        .FindComponent<MudToolBar>()
    //        .FindComponents<MudTooltip>()
    //        .First(x => x.Instance.Text == "Maximize");

    //    comp.InvokeAsync(() => maxButton.Find("button").Click());

    //    comp.WaitForAssertion(() => Assert.True(entityForm.MudDialog!.Options.FullScreen));
    //}


    [Fact]
    public async Task ShouldValidSubmitHandler()
    {
        var value = new SampleDTO
        {
            Name = "Test",
            LastName = "Test",
        };
        var taskStarted = false;
        var taskFinished = false;
        var submitHandled = false;

        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
            .Add(p => p.OnTaskStart, (task) => taskStarted = task.Data == FormTasks.Save)
            .Add(p => p.OnTaskFinished, (task) => taskFinished = task == FormTasks.Save)
            .Add(p => p.OnValidSubmit, () => submitHandled = true)
            .Add(p => p.Value, value)
        );

        await comp.Instance.SubmitHandler(comp.Instance.EditContext);

        Assert.True(taskStarted, "Task didn't start");
        Assert.True(taskFinished, "Task didn't finish");
        Assert.True(submitHandled, "Task didn't submit");
    }

    //[Fact]
    //public async Task ShouldParseEntityResponse()
    //{

    //}

    [Fact]
    public async Task ShouldCopyValueOnSetValue()
    {
        var value = new SampleDTO
        {
            Name = "Test",
            LastName = "Test",
        };

        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
        );

        Assert.Equal(JsonSerializer.Serialize(comp.Instance.Value), comp.Instance.OriginalValue);

        await comp.InvokeAsync(() => comp.Instance.SetValue(value, false));

        Assert.NotEqual(JsonSerializer.Serialize(comp.Instance.Value), comp.Instance.OriginalValue);

        await comp.InvokeAsync(() => comp.Instance.SetValue(value));

        // The copy is taken on a background task, so give it a moment to land.
        comp.WaitForAssertion(() => Assert.Equal(JsonSerializer.Serialize(comp.Instance.Value), comp.Instance.OriginalValue));
    }

    //[Fact]
    //public async Task Should()
    //{
    //    var value = new Sample
    //    {
    //        Name = "Test"
    //    };

    //    var comp = Render<ShiftEntityForm<Sample>>(parameters => parameters
    //        .Add(p => p.Endpoint, path)
    //    );

    //    comp.Instance.Value.Name = "Test2";

    //    //await comp.Instance.SetValue(value);

    //    Assert.False(comp.Instance.editContext.IsModified());
    //}

    /// <summary>
    /// A page-hosted form only rewrites the address while a save is running: that is the moment a
    /// created record gets its key and the URL must follow it. Outside a save (a plain Key change,
    /// a fetch) the address is left alone.
    /// </summary>
    [Fact]
    public async Task ShouldUpdateUrlOnlyWhileSaving()
    {
        var navManager = Services.GetRequiredService<NavigationManager>();
        var url = navManager.Uri;

        var comp = Render<ShiftEntityForm<SampleDTO>>(parameters => parameters
            .Add(p => p.Endpoint, path)
        );

        await comp.InvokeAsync(() => comp.Instance.UpdateUrl("1"));

        Assert.Equal("1", comp.Instance.Key);
        Assert.Equal(url, navManager.Uri);

        comp.Instance.TaskInProgress = FormTasks.Save;
        await comp.InvokeAsync(() => comp.Instance.UpdateUrl("2"));

        Assert.Equal("2", comp.Instance.Key);
        Assert.Equal(url.TrimEnd('/') + "/2", navManager.Uri);
    }

    //[Fact]
    //public async Task ShouldUpdateUrl2()
    //{
    //    var navManager = Services.GetRequiredService<NavigationManager>();
    //    var url = navManager.Uri;
    //    //navManager.NavigateTo($"/?modal={{\"{path}\"}}");

    //    RenderTree.Add<CascadingValue<MudDialogInstance>>(parameters =>
    //        parameters.Add(p => p.Value, new MudDialogInstance())
    //    );

    //    var comp = Render<ShiftEntityForm<Sample>>(parameters => parameters
    //        .Add(p => p.Key, "1")
    //        .Add(p => p.Endpoint, path)
    //    );

    //    await comp.Instance.UpdateUrl("1");

    //    Assert.NotEqual(url, navManager.Uri);
    //}
}