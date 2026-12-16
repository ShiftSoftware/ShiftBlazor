using AngleSharp;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components.Forms;
using MudBlazor;
using ShiftSoftware.ShiftBlazor.Enums;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

public class ShiftFormBasicTests : ShiftBlazorTestContext
{
    /// <summary>
    /// The footer Save/Create control. It is a <see cref="MudButtonExtended"/> of type Button
    /// that submits the form itself on click (the S shortcut goes through the same path), so
    /// <c>button[type='submit']</c> no longer matches it; the shortcut key is what identifies it.
    /// </summary>
    private static IRenderedComponent<MudButtonExtended> FindSubmitButton(IRenderedComponent<ShiftFormBasic<SampleDTO>> cut)
        => cut.FindComponents<MudButtonExtended>().First(x => x.Instance.KeyboardKey == KeyboardKeys.KeyS);

    [Fact]
    public void ShouldRenderComponentCorrectly()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        Assert.Equal(FormModes.Create, cut.Instance.Mode);
        cut.FindComponent<EditForm>();
    }

    [Fact]
    public void ShouldUseEditFormComponent()
    {
        var value = new SampleDTO();

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters.Add(p => p.Value, value));

        cut.FindComponent<EditForm>();
    }

    [Fact]
    public void ShouldCreateAndPassEditContextToEditForm()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        var editForm = cut.FindComponent<EditForm>().Instance;

        Assert.Same(editForm.EditContext, cut.Instance.EditContext);
    }

    [Fact]
    public void ShouldRenderTitleCorrectly()
    {
        var title = "this is a form";

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters.Add(p => p.Title, title));

        var toolbar = cut.FindComponent<MudToolBar>();

        Assert.Contains(title, toolbar.Markup);
        Assert.Equal(title, cut.Instance.DocumentTitle);
    }

    [Fact]
    public void ShouldRenderIconCorrectly()
    {
        var icon = Icons.Material.Filled.Abc;

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters.Add(p => p.IconSvg, icon));

        var toolbar = cut.FindComponent<MudToolBar>();

        Assert.Contains(icon, toolbar.Markup);
    }

    [Fact]
    public void ShouldAddValidatorAndDisableReflection()
    {
        var validator = new SampleValidator();
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters.Add(p => p.Validator, validator));

        var shiftValidator = cut.FindComponent<ShiftValidator>().Instance;

        Assert.NotNull(shiftValidator.Validator);
        Assert.True(shiftValidator.EnableFluentValidation);
    }

    [Fact]
    public void ShouldChangeTaskOnValidSubmit()
    {
        var value = new SampleDTO
        {
            Name = "Person",
            LastName = "Person Last Name"
        };

        var isSaving = false;
        ShiftFormBasic<SampleDTO> form = default!;

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.OnValidSubmit, () => isSaving = form?.TaskInProgress == FormTasks.Save)
        );

        form = cut.Instance;

        FindSubmitButton(cut).Find("button").Click();

        Assert.True(isSaving);
    }

    [Fact]
    public void ShouldRenderChildContentCorrectly()
    {
        var content = "Hello, world, how is the weather?";

        // ChildContent is a RenderFragment<FormChildContext<T>>, so bUnit's AddChildContent (plain
        // RenderFragment) cannot be used; build the fragment against the context ourselves.
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.ChildContent, _ => builder => builder.AddMarkupContent(0, content)));

        var body = cut.Find(".form-body");

        Assert.Contains(content, body.InnerHtml);
    }

    //[Fact]
    //public void ShouldCascadeValuesToChildContent()
    //{
    //    var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
    //        .AddChildContent<ShiftAutocomplete<SampleDTO>>(_params => _params.Add(p => p.EntitySet, "Product"))
    //    );

    //    var auto = cut.FindComponent<ShiftAutocomplete<SampleDTO>>().Instance;

    //    Assert.NotNull(auto.Mode);
    //    Assert.NotNull(auto.TaskInProgress);
    //}

    /// <summary>
    ///     Should use FluentValidator using assembly scanning when Validator parameter is not used.
    /// </summary>
    [Fact]
    public void ShouldUseFluentValidator()
    {
        var value = new SampleDTO();
        var isInvalid = false;

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.OnInvalidSubmit, () => isInvalid = true)
        );

        FindSubmitButton(cut).Find("button").Click();

        Assert.True(isInvalid);
    }

    [Fact]
    public void ShouldNotRenderHeaderToolbar()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters =>
            parameters.Add(p => p.DisableHeaderToolbar, true));

        Assert.Throws<ElementNotFoundException>(() => { cut.Find("header .mud-toolbar"); });
    }

    [Fact]
    public void ShouldNotRenderFooterToolbar()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters =>
            parameters.Add(p => p.DisableFooterToolbar, true));

        Assert.Throws<ElementNotFoundException>(() => { cut.Find("footer .mud-toolbar"); });
    }

    [Fact]
    public void ShouldRenderToolbarTemplatesCorrectly()
    {
        Func<string, string> text = e => $"This is the {e} section in the header";

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add<MudChip<string>>(p => p.ToolbarStartTemplate, z => z.AddChildContent(text("1st")))
            .Add<MudChip<string>>(p => p.ToolbarCenterTemplate, z => z.AddChildContent(text("2nd")))
            .Add<MudChip<string>>(p => p.ToolbarEndTemplate, z => z.AddChildContent(text("3rd")))
        );

        var chips = cut.FindComponent<MudToolBar>().FindComponents<MudChip<string>>();

        //Make sure they are in the correct order
        Assert.Contains(text("1st"), chips.ElementAt(0).Markup);
        Assert.Contains(text("2nd"), chips.ElementAt(1).Markup);
        Assert.Contains(text("3rd"), chips.ElementAt(2).Markup);
    }

    [Fact]
    public void ShouldRenderFooterToolbarTemplatesCorrectly()
    {
        Func<string, string> text = e => $"This is the {e} section in the footer";

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add<MudChip<string>>(p => p.FooterToolbarStartTemplate, z => z.AddChildContent(text("1st")))
            .Add<MudChip<string>>(p => p.FooterToolbarCenterTemplate, z => z.AddChildContent(text("2nd")))
            .Add<MudChip<string>>(p => p.FooterToolbarEndTemplate, z => z.AddChildContent(text("3rd")))
        );

        var chips = cut.FindComponents<MudToolBar>().Last().FindComponents<MudChip<string>>();

        //Make sure they are in the correct order
        Assert.Contains(text("1st"), chips.ElementAt(0).Markup);
        Assert.Contains(text("2nd"), chips.ElementAt(1).Markup);
        Assert.Contains(text("3rd"), chips.ElementAt(2).Markup);
    }

    [Fact]
    public void ShouldNotRenderToolbarControlsAndDividerTemplate()
    {
        var text = "This is the controls section";

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add<MudChip<string>>(p => p.ToolbarControlsTemplate, z => z.AddChildContent(text))
        );

        var toolbar = cut.FindComponent<MudToolBar>();

        Assert.Throws<ComponentNotFoundException>(() => toolbar.FindComponent<MudDivider>());
        Assert.DoesNotContain(text, toolbar.Markup);
    }

    [Fact]
    public void ShouldRenderToolbarControlsTemplateCorrectly()
    {
        var text = "This is the controls section";

        RenderTree.Add<CascadingValue<IMudDialogInstance>>(parameters =>
            parameters.Add(p => p.Value, new MudDialogContainer()));

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add<MudTooltip>(p => p.ToolbarControlsTemplate, z => z.Add(p => p.Text, text))
            .Add<MudTooltip>(p => p.ToolbarEndTemplate, z => z.Add(p => p.Text, "some text"))
        );

        var tooltips = cut.FindComponent<MudToolBar>().FindComponents<MudTooltip>();

        //Make sure they are in the correct order
        Assert.Contains(text, tooltips.ElementAt(1).Instance.Text);
        Assert.Contains("Close", tooltips.ElementAt(2).Instance.Text);
    }

    /// <summary>
    ///     Should have one spacer component in header toolbar if ToolbarCenterTemplate is null.
    /// </summary>
    [Fact]
    public void ShouldRenderOneSpacerInHeaderToolbar()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        var spacers = cut.FindComponent<MudToolBar>().FindComponents<MudSpacer>();

        Assert.Single(spacers);
    }

    /// <summary>
    ///     Should add another spacer when ToolbarCenterTemplate has value to center it.
    /// </summary>
    [Fact]
    public void ShouldRenderTwoSpacersInHeaderToolbar()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.ToolbarCenterTemplate, "some text")
        );

        var spacers = cut.FindComponent<MudToolBar>().FindComponents<MudSpacer>();

        Assert.Equal(2, spacers.Count);
    }

    /// <summary>
    ///     Should render a divider element when form is open in a modal and ToolbarEndTemplate is not null.
    /// </summary>
    [Fact]
    public void ShouldRenderDivider()
    {
        RenderTree.Add<CascadingValue<IMudDialogInstance>>(parameters =>
            parameters.Add(p => p.Value, new MudDialogContainer()));
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.ToolbarEndTemplate, "some text")
        );

        cut.FindComponent<MudToolBar>().FindComponent<MudDivider>();
    }

    /// <summary>
    ///     Should not render divider when ToolbarEndTemplate is null.
    /// </summary>
    [Fact]
    public void ShouldNotRenderDivider()
    {
        RenderTree.Add<CascadingValue<IMudDialogInstance>>(parameters =>
            parameters.Add(p => p.Value, new MudDialogContainer()));
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        Assert.Throws<ComponentNotFoundException>(() => cut.FindComponent<MudToolBar>().FindComponent<MudDivider>());
    }

    [Fact]
    public void ShouldRenderHeaderTemplateInHeader()
    {
        var text = "2nd header";

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.HeaderTemplate, text)
        );

        Assert.Contains(text, cut.Find("header").ToHtml());
    }

    [Fact]
    public void ShouldRenderFooterTemplateInFooter()
    {
        var text = "2nd footer";

        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.FooterTemplate, text)
        );

        Assert.Contains(text, cut.Find("footer").ToHtml());
    }

    /// <summary>
    ///     Should have one spacer component in footer toolbar if FooterToolbarCenterTemplate is null
    /// </summary>
    [Fact]
    public void ShouldRenderOneSpacerInFooterToolbar()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        var spacers = cut.FindComponents<MudToolBar>().Last().FindComponents<MudSpacer>();

        Assert.Single(spacers);
    }

    /// <summary>
    ///     Should add another spacer when FooterToolbarCenterTemplate has value to center it.
    /// </summary>
    [Fact]
    public void ShouldRenderTwoSpacersInFooterToolbar()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.FooterToolbarCenterTemplate, "some text")
        );

        var spacers = cut.FindComponents<MudToolBar>().Last().FindComponents<MudSpacer>();

        Assert.Equal(2, spacers.Count);
    }

    [Fact]
    public void ShouldRenderMessageWhenAlertEnabled()
    {
        var text = "should display alert message";
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        cut.Instance.ShowAlert(text, Severity.Normal, 5);
        cut.WaitForAssertion(() => Assert.Contains(text, cut.Find("header").ToHtml()));
    }

    /// <summary>
    ///     An alert without a duration stays until the user closes it, also when the form renders again.
    /// </summary>
    [Fact]
    public async Task ShouldKeepAlertWithoutDurationUntilClosed()
    {
        var text = "stays until closed";
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        await cut.InvokeAsync(() => cut.Instance.ShowAlert(text, Severity.Info, null));
        await Task.Delay(200);
        cut.Render();

        Assert.Contains(text, cut.Find("header").ToHtml());

        cut.Find("header .mud-alert-close button").Click();

        // It slides shut first, and is removed after that.
        Assert.False(cut.Instance.AlertEnabled);
        cut.WaitForAssertion(() => Assert.DoesNotContain(text, cut.Find("header").ToHtml()), TimeSpan.FromSeconds(5));
    }

    /// <summary>
    ///     An alert with a duration closes by itself, so it has no close button.
    /// </summary>
    [Fact]
    public async Task ShouldHideAlertAfterItsDuration()
    {
        var text = "closes by itself";
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        await cut.InvokeAsync(() => cut.Instance.ShowAlert(text, Severity.Info, 1));

        Assert.Contains(text, cut.Find("header").ToHtml());
        Assert.Empty(cut.FindAll("header .mud-alert-close"));

        cut.WaitForAssertion(() => Assert.DoesNotContain(text, cut.Find("header").ToHtml()), TimeSpan.FromSeconds(3));
    }

    /// <summary>
    ///     A new alert replaces the old one together with its timer. The old timer must not hide the new alert.
    /// </summary>
    [Theory]
    [InlineData(5)]
    [InlineData(null)]
    public async Task ShouldNotHideNewAlertWhenOldAlertEnds(int? newDuration)
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        await cut.InvokeAsync(() => cut.Instance.ShowAlert("first", Severity.Info, 1));
        await Task.Delay(400);
        await cut.InvokeAsync(() => cut.Instance.ShowAlert("second", Severity.Info, newDuration));
        await Task.Delay(1000); // the first alert would have ended by now
        cut.Render();

        Assert.Contains("second", cut.Find("header").ToHtml());
    }

    /// <summary>
    ///     The form is busy from the first moment of a task, also while a handler of OnTaskStart is still
    ///     waiting. A second click in that time must do nothing.
    /// </summary>
    [Fact]
    public async Task ShouldIgnoreSecondTaskWhileOnTaskStartIsWaiting()
    {
        var runs = 0;
        var handler = new TaskCompletionSource();
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.OnTaskStart, async (ShiftEvent<FormTasks> e) => await handler.Task));

        Task first = default!, second = default!;
        await cut.InvokeAsync(() =>
        {
            first = cut.Instance.RunTask(FormTasks.Save, () => { runs++; return ValueTask.CompletedTask; });
            second = cut.Instance.RunTask(FormTasks.Save, () => { runs++; return ValueTask.CompletedTask; });
        });

        Assert.True(cut.Instance.DisableSubmit);

        handler.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(1, runs);
        Assert.Equal(FormTasks.None, cut.Instance.TaskInProgress);
    }

    /// <summary>
    ///     When OnTaskStart cancels the task, the form must be free again, so that the user can try again.
    /// </summary>
    [Fact]
    public async Task ShouldBeFreeAgainWhenOnTaskStartCancelsTheTask()
    {
        var runs = 0;
        var cancel = true;
        IRenderedComponent<ShiftFormBasic<SampleDTO>> cut = default!;
        cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.OnTaskStart, (ShiftEvent<FormTasks> e) =>
            {
                // An app page renders again when its handler runs, so the form is on screen as busy here.
                cut.Render();
                Assert.True(FindSubmitButton(cut).Find("button").HasAttribute("disabled"));
                e.ShouldPreventDefault = cancel;
            }));

        Task Run() => cut.InvokeAsync(() => cut.Instance.RunTask(FormTasks.Save, () => { runs++; return ValueTask.CompletedTask; }));

        await Run();
        Assert.Equal(0, runs);
        Assert.Equal(FormTasks.None, cut.Instance.TaskInProgress);
        Assert.False(FindSubmitButton(cut).Find("button").HasAttribute("disabled"));

        cancel = false;
        await Run();
        Assert.Equal(1, runs);
    }

    /// <summary>
    ///     When a handler of OnTaskStart throws, the error still reaches the app, but the form must not stay busy.
    /// </summary>
    [Fact]
    public async Task ShouldBeFreeAgainWhenOnTaskStartThrows()
    {
        FormTasks? taskInHandler = null;
        ShiftFormBasic<SampleDTO> form = default!;
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.OnTaskStart, (ShiftEvent<FormTasks> e) =>
            {
                taskInHandler = form.TaskInProgress;
                throw new InvalidOperationException("handler failed");
            }));
        form = cut.Instance;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cut.InvokeAsync(() => form.RunTask(FormTasks.Save, () => ValueTask.CompletedTask)));

        Assert.Equal(FormTasks.Save, taskInHandler);
        Assert.Equal(FormTasks.None, form.TaskInProgress);
    }

    [Fact]
    public void ShouldMakeFormScrollableInModal()
    {
        RenderTree.Add<CascadingValue<IMudDialogInstance>>(parameters =>
            parameters.Add(p => p.Value, new MudDialogContainer()));
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        cut.Find(".shift-scrollable-content-wrapper");
    }

    [Fact]
    public void ShouldNotRenderSubmitButton()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        cut.Instance.HideSubmit = true;
        //render the component again after flag has been changed
        cut.Render();

        //Footer toolbar should not have the Save/Create button, after it has slid away
        cut.WaitForAssertion(() => Assert.DoesNotContain(cut.FindComponents<MudButtonExtended>(), x => x.Instance.KeyboardKey == KeyboardKeys.KeyS), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void ShouldChangeSubmitButtonText()
    {
        var text = "this is the button to submit.";
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.SubmitText, text)
        );

        var submitButton = FindSubmitButton(cut);

        Assert.Contains(text, submitButton.Markup);
    }

    [Fact]
    public void ShouldHaveALoadingIconWhenSaving()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>(parameters => parameters
            .Add(p => p.Value, new SampleDTO() { Name = "First", LastName = "Last" })
            .Add(p => p.OnValidSubmit, async () => await Task.Delay(1000))
        );

        var button = FindSubmitButton(cut);
        button.Find("button").Click();
        cut.WaitForAssertion(() => Assert.Contains("mud-progress-circular", button.Markup));
    }

    [Fact]
#pragma warning disable CS1998 // Async method lacks 'await' operators and will run synchronously
    public void ShouldInvokeADelegateAndChangeTask()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        var Task = FormTasks.None;

        _ = cut.Instance.RunTask(FormTasks.Custom, async () => Task = cut.Instance.TaskInProgress);

        Assert.NotEqual(FormTasks.None, Task);
        Assert.Equal(FormTasks.None, cut.Instance.TaskInProgress);
    }
#pragma warning restore CS1998 // Async method lacks 'await' operators and will run synchronously

    [Fact]
    public void ShouldCatchException()
    {
        var cut = Render<ShiftFormBasic<SampleDTO>>();

        _ = cut.Instance.RunTask(FormTasks.Custom, () => throw new Exception());

        Assert.Equal(FormTasks.None, cut.Instance.TaskInProgress);
    }

    //[Fact]
    //public async Task ShouldMarkAsUnmodified()
    //{
    //    var value = new Sample();
    //    var cut = Render<ShiftFormBasic<Sample>>(parameters => parameters
    //        .Add(p => p.Value, value)
    //    );

    //    var form = cut.Instance;

    //    Assert.False(form.editContext.IsModified());

    //    form.Value.Name = "name";
    //    value.Name = "name2";

    //    Assert.True(form.editContext.IsModified());

    //    await form.SetValue(new Sample());

    //    Assert.False(form.editContext.IsModified());
    //}
}