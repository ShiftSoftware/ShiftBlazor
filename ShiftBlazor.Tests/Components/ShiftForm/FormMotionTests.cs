using AngleSharp.Dom;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftEntity.Core.Attention;
using ShiftSoftware.ShiftEntity.Core.Extensions;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftForm;

/// <summary>
/// The banners and the footer buttons slide in and out. For that, the place where they appear must always be in
/// the page, and what leaves must keep its content until it is shut. Only a browser can show the movement itself.
/// </summary>
public class FormMotionTests : ShiftBlazorTestContext
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(5);

    private IRenderedComponent<ShiftEntityForm<SampleDTO>> Open(Action<ComponentParameterCollectionBuilder<ShiftEntityForm<SampleDTO>>>? more = null)
    {
        Render<IncludeMudProviders>();
        var form = Render<ShiftEntityForm<SampleDTO>>(p =>
        {
            p.Add(x => x.Endpoint, "Product").Add(x => x.Key, "1");
            more?.Invoke(p);
        });
        form.WaitForAssertion(() => Assert.True(form.Instance.Value.ID != null && form.Instance.TaskInProgress == FormTasks.None));
        return form;
    }

    private static IElement Footer(IRenderedComponent<IComponent> form) => form.Find("footer > .slide-down");
    private static bool IsOpen(IElement element) => element.ClassList.Contains("show");

    [Theory]
    [InlineData("cancel")]
    [InlineData("save")]
    public async Task ShouldKeepTheFooterButtonsUntilTheyHaveSlidAway(string leaveBy)
    {
        var form = Open();

        Assert.False(IsOpen(Footer(form)));
        Assert.Empty(Footer(form).QuerySelectorAll("button"));

        await form.InvokeAsync(() => form.Instance.EditItem());

        Assert.True(IsOpen(Footer(form)));
        Assert.False(form.Find("footer .slide-aside").HasAttribute("inert"));
        Assert.Contains("Save", Footer(form).TextContent);
        Assert.Contains("Cancel", Footer(form).TextContent);

        form.Instance.Value.LastName = "Ali";
        await form.InvokeAsync(() => leaveBy == "cancel" ? form.Instance.CancelChanges() : form.Instance.SubmitHandler(form.Instance.EditContext));

        // Closing: same buttons, but nobody can click them any more.
        Assert.Equal(FormModes.View, form.Instance.Mode);
        Assert.False(IsOpen(Footer(form)));
        Assert.True(form.Find("footer .slide-aside").HasAttribute("inert"));
        Assert.Contains("Save", Footer(form).TextContent);
        Assert.DoesNotContain("Create", Footer(form).TextContent);

        // Closed: the buttons are gone, their place is not.
        form.WaitForAssertion(() => Assert.Empty(Footer(form).QuerySelectorAll("button")), Long);
    }

    /// <summary>The button with the focus leaves, so the keyboard needs a new place: the Edit button.</summary>
    [Theory]
    [InlineData("cancel", true)]
    [InlineData("save", true)]
    [InlineData("cancel", false)]
    public async Task ShouldMoveTheFocusToTheHeaderWhenTheFooterButtonsLeave(string leaveBy, bool autoFocus)
    {
        var form = Open(p => p.Add(x => x.AutoFocus, autoFocus));
        await form.InvokeAsync(() => form.Instance.EditItem());
        Assert.Empty(JSInterop.Invocations["focusFormHeader"]);

        form.Instance.Value.LastName = "Ali";
        await form.InvokeAsync(() => leaveBy == "cancel" ? form.Instance.CancelChanges() : form.Instance.SubmitHandler(form.Instance.EditContext));

        Assert.False(form.Find("button.shift-form-edit").HasAttribute("disabled"));
        Assert.Equal(autoFocus ? 1 : 0, JSInterop.Invocations["focusFormHeader"].Count);

        if (autoFocus)
            Assert.Equal($"Form-{form.Instance.Id}", JSInterop.Invocations["focusFormHeader"][0].Arguments[0]);
    }

    [Fact]
    public async Task ShouldOpenTheFooterAgainWhileItCloses()
    {
        var form = Open();
        await form.InvokeAsync(() => form.Instance.EditItem());
        await form.InvokeAsync(() => form.Instance.CancelChanges());
        await form.InvokeAsync(() => form.Instance.EditItem());

        await Task.Delay(ShiftFormMotion.SettleMilliseconds * 2);

        Assert.True(IsOpen(Footer(form)));
        Assert.Contains("Save", Footer(form).TextContent);
        Assert.False(form.Find("footer .slide-aside").HasAttribute("inert"));
    }

    [Fact]
    public void ShouldKeepABannerUntilItHasSlidAway()
    {
        IReadOnlyList<StoredAttentionSignal> signals = [new() { Source = "Test", Category = "Check the city", Severity = AttentionSeverity.Warning }];
        var form = Open(p => p.Add(x => x.AttentionSignals, signals));

        Assert.Single(form.FindAll("header .slide-down.show"));
        Assert.Contains("Check the city", form.Find("header .slide-down.show").TextContent);

        form.Render(p => p.Add(x => x.AttentionSignals, []));

        // The signal is gone, but the banner still shows it while it slides shut.
        Assert.Empty(form.FindAll("header .slide-down.show"));
        Assert.Contains("Check the city", form.Find("header").TextContent);
        form.WaitForAssertion(() => Assert.DoesNotContain("Check the city", form.Find("header").TextContent), Long);
    }

    [Fact]
    public async Task ShouldUpdateABannerThatStaysOpen()
    {
        var form = Open();

        await form.InvokeAsync(() => form.Instance.ShowAlert("first"));
        Assert.Contains("first", form.Find("header .slide-down.show").TextContent);

        await form.InvokeAsync(() => form.Instance.ShowAlert("second"));
        Assert.Contains("second", form.Find("header .slide-down.show").TextContent);
        Assert.DoesNotContain("first", form.Find("header").TextContent);
    }
}
