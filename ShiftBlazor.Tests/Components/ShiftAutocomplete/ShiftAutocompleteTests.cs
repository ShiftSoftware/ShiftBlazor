using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftEntity.Model;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.ShiftAutocomplete;

[ShiftEntityKeyAndName(nameof(ID), nameof(Name))]
public class AcBrand : ShiftEntityListDTO
{
    public override string? ID { get; set; }
    public string Name { get; set; } = "";
}

public class AcForm
{
    [Required]
    public ShiftEntitySelectDTO? Brand { get; set; }
}


/// <summary>
/// ShiftAutocomplete: loading and errors, leaving the field without a pick, form notices,
/// the first lookup of a saved value, the required mark, screen readers, and clean-up.
/// The first 18 tests were the proof tests of the review of 15 November 2026: they failed before the fix.
/// </summary>
public class ShiftAutocompleteTests : ShiftBlazorTestContext
{
    private static readonly List<AcBrand> Brands =
    [
        new() { ID = "1", Name = "Toyota" },
        new() { ID = "2", Name = "Lexus" },
    ];

    private static ODataDTO<AcBrand> Page(List<AcBrand> items) => new() { Count = items.Count, Value = items };

    private IRenderedComponent<IncludeMudProviders>? Host;

    private IRenderedComponent<ShiftAutocomplete<AcBrand>> RenderAc(
        Action<ComponentParameterCollectionBuilder<ShiftAutocomplete<AcBrand>>>? build = null,
        EditContext? editContext = null)
    {
        var host = Host = Render<IncludeMudProviders>(p =>
        {
            if (editContext != null) p.AddCascadingValue(editContext);
            p.AddChildContent<ShiftAutocomplete<AcBrand>>(c =>
            {
                c.Add(x => x.EntitySet, "Brand");
                build?.Invoke(c);
            });
        });
        return host.FindComponent<ShiftAutocomplete<AcBrand>>();
    }

    [Fact]
    public async Task Control_normal_answer_opens_the_list_and_stops_the_spinner()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(Brands));
        var ac = RenderAc();

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());

        Assert.False(ac.Instance.IsLoading, "spinner still on");
        Assert.True(ac.Instance.IsDropdownOpen, "list did not open");
        Assert.Equal(2, ac.Instance.DropdownItems.Count);
    }

    [Fact]
    public async Task AC1a_spinner_stops_after_a_server_error()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(HttpStatusCode.InternalServerError, "application/json", "{}");
        var ac = RenderAc();

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());

        Assert.False(ac.Instance.IsLoading, "spinner still on after the server error");
    }

    [Fact]
    public async Task AC1b_the_user_sees_a_message_after_a_server_error()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(HttpStatusCode.InternalServerError, "application/json", "{}");
        var ac = RenderAc();

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());

        var snackbar = Services.GetRequiredService<ISnackbar>();
        Assert.True(ac.Instance.IsDropdownOpen || snackbar.ShownSnackbars.Any() || ac.Instance.Error,
            "no list, no message, no error state");
    }

    [Fact]
    public async Task AC1c_arrow_down_tries_again_after_a_server_error()
    {
        var calls = 0;
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json") };
        });
        var ac = RenderAc();
        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        Assert.Equal(1, calls);

        ac.Find("input").KeyDown("ArrowDown");

        Assert.True(calls > 1, "the arrow key does not ask the server again");
    }

    [Fact]
    public async Task AC1d_spinner_stops_when_a_hook_cancels_the_request()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(Brands));
        var ac = RenderAc(c => c.Add(x => x.OnBeforeRequest, _ => ValueTask.FromResult(false)));

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());

        Assert.False(ac.Instance.IsLoading, "spinner still on after the app cancelled the request");
    }

    [Fact]
    public async Task AC2_text_that_was_not_picked_does_not_stay_next_to_the_old_value()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(Brands));
        var ac = RenderAc(c => c.Add(x => x.Value, new ShiftEntitySelectDTO { Value = "1", Text = "Toyota" }));

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        await ac.InvokeAsync(() => ac.Instance.TextChangedHandler("Lex"));
        await Task.Delay(400);
        await ac.InvokeAsync(() => ac.Instance.CloseDropdown());
        await ac.InvokeAsync(() => ac.Instance.InputBlurHandler());

        var onScreen = ac.Find("input").GetAttribute("value");
        Assert.True(onScreen == ac.Instance.Value?.Text,
            $"the screen shows '{onScreen}' and the value that will be saved is '{ac.Instance.Value?.Text}'");
    }

    [Fact]
    public async Task AC3_clear_tells_the_form_that_the_field_changed()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(Brands));
        var model = new AcForm { Brand = new ShiftEntitySelectDTO { Value = "1", Text = "Toyota" } };
        var context = new EditContext(model);
        var changes = 0;
        context.OnFieldChanged += (_, _) => changes++;
        var ac = RenderAc(c => c
            .Add(x => x.Value, model.Brand)
            .Add(x => x.ValueChanged, v => model.Brand = v)
            .Add(x => x.For, () => model.Brand!)
            .Add(x => x.Clearable, true), context);

        await ac.InvokeAsync(() => ac.Instance.SelectItem(new ShiftEntitySelectDTO { Value = "2", Text = "Lexus" }));
        Assert.Equal(1, changes); // control: picking an item does tell the form

        ac.FindComponents<MudIconButton>().First(x => x.Instance.Icon == Icons.Material.Filled.Clear).Find("button").Click();

        Assert.Null(model.Brand);
        Assert.True(changes == 2, "the value is empty now, but the form was not told");
    }

    [Fact]
    public async Task AC4_the_list_stays_closed_when_the_user_left_before_the_answer_came()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(_ => answer.Task);
        var ac = RenderAc();

        var focus = ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        ac.Find("input").KeyDown("Tab");
        await ac.InvokeAsync(() => ac.Instance.InputBlurHandler());
        answer.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(Page(Brands)), System.Text.Encoding.UTF8, "application/json")
        });
        await focus;

        Assert.False(ac.Instance.IsFocused);
        Assert.False(ac.Instance.IsDropdownOpen, "the list opens over the page after the user has left the field");
    }

    [Fact]
    public async Task AC5_the_first_lookup_is_sent_once()
    {
        var calls = 0;
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(_ => { calls++; return answer.Task; });
        var value = new ShiftEntitySelectDTO { Value = "1", Text = null };

        var ac = RenderAc(c => c.Add(x => x.Value, value));
        for (var i = 0; i < 3; i++)
            ac.Render(p => p.Add(x => x.Value, value).Add(x => x.EntitySet, "Brand"));
        await Task.Delay(50);

        Assert.True(calls == 1, $"{calls} requests for the same value");
    }

    [Fact]
    public async Task AC5b_a_failed_first_lookup_shows_one_message()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(HttpStatusCode.InternalServerError, "application/json", "{}");
        var snackbar = Services.GetRequiredService<ISnackbar>();
        var shown = 0;
        snackbar.OnSnackbarsUpdated += () => shown = Math.Max(shown, snackbar.ShownSnackbars.Count());
        var value = new ShiftEntitySelectDTO { Value = "1", Text = null };

        var ac = RenderAc(c => c.Add(x => x.Value, value));
        await Task.Delay(50);
        for (var i = 0; i < 3; i++)
        {
            ac.Render(p => p.Add(x => x.Value, value).Add(x => x.EntitySet, "Brand"));
            await Task.Delay(50);
        }

        Assert.True(shown <= 1, $"{shown} error messages on the screen for one problem");
    }

    [Fact]
    public async Task AC5c_a_failed_first_lookup_does_not_ask_again_by_itself()
    {
        var calls = 0;
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json") };
        });
        var value = new ShiftEntitySelectDTO { Value = "1", Text = null };
        var ac = RenderAc(c => c.Add(x => x.Value, value));
        await Task.Delay(50);
        for (var i = 0; i < 3; i++)
        {
            ac.Render(p => p.Add(x => x.Value, value).Add(x => x.EntitySet, "Brand"));
            await Task.Delay(50);
        }

        Assert.True(calls == 1, $"{calls} requests; the page asks again each time the form redraws");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    // Decision 3A: OnError works like in FileExplorer, ShiftEntityForm and ActionButton:
    // false stops the normal error handling, true lets it run.
    public async Task AC1e_OnError_false_stops_the_normal_handling(bool runNormalHandling)
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(HttpStatusCode.InternalServerError, "application/json", "{}");
        var old = Console.Out;
        var log = new StringWriter();
        Console.SetOut(log);
        try
        {
            var ac = RenderAc(c => c.Add(x => x.OnError, _ => ValueTask.FromResult(runNormalHandling)));
            await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        }
        finally { Console.SetOut(old); }

        var defaultHandlingRan = log.ToString().Contains("fetch error");
        Assert.True(defaultHandlingRan == runNormalHandling, $"OnError returned {runNormalHandling} and the normal handling ran: {defaultHandlingRan}");
    }

    [Fact]
    public void AC6_a_required_property_shows_the_required_mark()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(Brands));
        var model = new AcForm();
        var ac = RenderAc(c => c.Add(x => x.For, () => model.Brand!).Add(x => x.Label, "Brand"), new EditContext(model));

        Assert.True(ac.Markup.Contains("mud-input-required"), "[Required] is on the property and the field has no mark");
    }

    [Fact]
    public void AC8_the_input_tells_screen_readers_that_it_opens_a_list()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(Brands));
        var ac = RenderAc(c => c.Add(x => x.Label, "Brand"));

        var input = ac.Find("input");
        Assert.True(input.GetAttribute("role") == "combobox" && input.HasAttribute("aria-expanded"),
            $"role='{input.GetAttribute("role")}', aria-expanded='{input.GetAttribute("aria-expanded")}'");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Aria_controls_names_the_list_only_when_the_list_is_on_the_page(bool serverHasItems)
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(serverHasItems ? Brands : []));
        var ac = RenderAc();

        Assert.False(ac.Find("input").HasAttribute("aria-controls"), "aria-controls is set while the list is closed");

        // The real focus event, so that Blazor renders again after the handler, as in the browser.
        await ac.Find("input").FocusAsync(new());

        Assert.True(ac.Instance.IsDropdownOpen, "list did not open");
        Assert.Equal(serverHasItems, ac.Find("input").HasAttribute("aria-controls"));
        if (serverHasItems) Assert.Equal(ac.Instance.ListId, ac.Find("input").GetAttribute("aria-controls"));
    }

    [Fact]
    public void Viewer_test_page_for_the_autocomplete_renders()
    {
        Render<global::ShiftBlazor.Tests.Viewer.Components.ShiftAutocomplete.ShiftAutocompleteTest1>();
    }

    [Fact]
    public void Viewer_multi_select_page_renders()
        => Render<IncludeMudProviders>(p => p.AddChildContent<global::ShiftBlazor.Tests.Viewer.Components.ShiftAutocomplete.ShiftAutocompleteTestMultiSelect>());

    [Fact]
    public void Viewer_quick_add_page_has_an_input()
        => Assert.NotEmpty(Render<IncludeMudProviders>(p => p.AddChildContent<global::ShiftBlazor.Tests.Viewer.Components.ShiftAutocomplete.ShiftAutocompleteTestQuickAdd>()).FindAll("input"));

    private static HttpResponseMessage Ok(List<AcBrand> items) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(Page(items)), System.Text.Encoding.UTF8, "application/json")
    };

    private static HttpResponseMessage ServerError() => new(HttpStatusCode.InternalServerError)
    {
        Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
    };

    [Fact]
    public async Task The_error_line_has_a_Retry_button_that_asks_again()
    {
        var calls = 0;
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(_ => { calls++; return calls == 1 ? ServerError() : Ok(Brands); });
        var ac = RenderAc();

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        Assert.NotNull(ac.Instance.FetchError);
        Assert.True(ac.Instance.IsDropdownOpen, "the list opens to show the error line");

        // MudBlazor shows popover content only after its browser script connects the popover,
        // and bUnit has no browser. So render the list's content on its own: its Retry button
        // still calls the same autocomplete.
        var list = Render(ac.FindComponent<MudPopover>().Instance.ChildContent!);
        Assert.Contains("Could not load the list.", list.Markup);
        var retry = list.FindAll("button").First(x => x.TextContent.Trim() == "Retry");
        await retry.ClickAsync(new());

        Assert.Equal(2, calls);
        Assert.Null(ac.Instance.FetchError);
        Assert.Equal(2, ac.Instance.DropdownItems.Count);
    }

    [Fact]
    public async Task Removing_a_chip_tells_the_form()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(Brands));
        var model = new AcForm();
        var context = new EditContext(model);
        var changes = 0;
        context.OnFieldChanged += (_, _) => changes++;
        var selected = new List<ShiftEntitySelectDTO> { new() { Value = "1", Text = "Toyota" }, new() { Value = "2", Text = "Lexus" } };
        var ac = RenderAc(c => c
            .Add(x => x.MultiSelect, true)
            .Add(x => x.SelectedValues, selected)
            .Add(x => x.For, () => model.Brand!), context);

        await ac.InvokeAsync(() => ac.Instance.RemoveSelected(selected[0]));

        Assert.Single(selected);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Deleting_the_text_and_leaving_empties_the_value_and_tells_the_form()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(Brands));
        var model = new AcForm { Brand = new ShiftEntitySelectDTO { Value = "1", Text = "Toyota" } };
        var context = new EditContext(model);
        var changes = 0;
        context.OnFieldChanged += (_, _) => changes++;
        var ac = RenderAc(c => c
            .Add(x => x.Value, model.Brand)
            .Add(x => x.ValueChanged, v => model.Brand = v)
            .Add(x => x.For, () => model.Brand!)
            .Add(x => x.OpenOnFocus, false), context);

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        await ac.InvokeAsync(() => ac.Instance.TextChangedHandler(""));
        await ac.InvokeAsync(() => ac.Instance.CloseDropdown());
        await ac.InvokeAsync(() => ac.Instance.InputBlurHandler());

        Assert.Null(model.Brand);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task Leaving_keeps_a_value_whose_name_could_not_be_loaded()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(_ => ServerError());
        var changed = false;
        var value = new ShiftEntitySelectDTO { Value = "9", Text = null };
        var ac = RenderAc(c => c
            .Add(x => x.Value, value)
            .Add(x => x.ValueChanged, _ => changed = true)
            .Add(x => x.OpenOnFocus, false));
        await Task.Delay(50);

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        await ac.InvokeAsync(() => ac.Instance.InputBlurHandler());

        Assert.False(changed, "the saved value was removed although the user typed nothing");
        Assert.Same(value, ac.Instance.Value);
    }

    [Fact]
    public async Task A_search_that_waits_does_not_open_the_list_again_after_Escape()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand*").RespondJson(Page(Brands));
        var ac = RenderAc(c => c.Add(x => x.OpenOnFocus, false));

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        await ac.InvokeAsync(() => ac.Instance.TextChangedHandler("Le"));
        Assert.True(ac.Instance.IsDropdownOpen);
        await ac.InvokeAsync(async () => await ac.Instance.HandleShortcut(ShiftSoftware.ShiftBlazor.Enums.KeyboardKeys.Escape));
        await Task.Delay(400);

        Assert.False(ac.Instance.IsDropdownOpen, "the list opened again after Escape");
    }

    [Fact]
    public async Task Typing_while_the_first_search_runs_opens_the_list_when_the_answer_comes()
    {
        var calls = 0;
        var slow = new TaskCompletionSource<HttpResponseMessage>();
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand*").Respond(_ => { calls++; return calls == 1 ? slow.Task : Task.FromResult(Ok(Brands)); });
        var ac = RenderAc();

        var focus = ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        await ac.InvokeAsync(() => ac.Instance.TextChangedHandler("Le"));
        await Task.Delay(400);

        Assert.Equal(2, calls);
        Assert.True(ac.Instance.IsDropdownOpen, "the list stayed closed after the search answered");
        slow.SetResult(Ok(Brands));
        await focus;
    }

    [Fact]
    public async Task An_old_answer_does_not_stop_the_spinner_of_a_newer_search()
    {
        var calls = 0;
        var first = new TaskCompletionSource<HttpResponseMessage>();
        var second = new TaskCompletionSource<HttpResponseMessage>();
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand*").Respond(_ => { calls++; return calls == 1 ? first.Task : second.Task; });
        var ac = RenderAc();

        var focus = ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        await ac.InvokeAsync(() => ac.Instance.TextChangedHandler("Le"));
        await Task.Delay(400);
        Assert.Equal(2, calls);

        first.SetResult(Ok(Brands));
        await focus;
        Assert.True(ac.Instance.IsLoading, "the first answer stopped the spinner of the second search");

        second.SetResult(Ok(Brands));
        await Task.Delay(50);
        Assert.False(ac.Instance.IsLoading);
    }

    [Fact]
    public async Task A_search_that_waits_does_not_run_after_the_form_closed()
    {
        var calls = 0;
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand*").Respond(_ => { calls++; return Task.FromResult(Ok(Brands)); });
        var ac = RenderAc(c => c.Add(x => x.OpenOnFocus, false));

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        await ac.InvokeAsync(() => ac.Instance.TextChangedHandler("Le"));
        await DisposeComponentsAsync();
        await Task.Delay(400);

        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task A_new_value_is_looked_up_after_a_failed_lookup_and_the_old_error_goes_away()
    {
        var calls = 0;
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand*").Respond(_ => { calls++; return calls == 1 ? ServerError() : Ok(Brands); });
        var ac = RenderAc(c => c.Add(x => x.Value, new ShiftEntitySelectDTO { Value = "9", Text = null }));
        await Task.Delay(50);
        Assert.NotNull(ac.Instance.UpdateInitialValueError);

        ac.Render(p => p.Add(x => x.Value, new ShiftEntitySelectDTO { Value = "2", Text = null }).Add(x => x.EntitySet, "Brand"));
        await Task.Delay(50);

        Assert.Equal(2, calls);
        Assert.Null(ac.Instance.UpdateInitialValueError);
        Assert.Equal("Lexus", ac.Instance.Value?.Text);
    }

    [Fact]
    public void The_clear_button_has_a_label()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").RespondJson(Page(Brands));
        var ac = RenderAc(c => c.Add(x => x.Clearable, true).Add(x => x.Value, new ShiftEntitySelectDTO { Value = "1", Text = "Toyota" }));

        var clear = ac.FindComponents<MudIconButton>().First(x => x.Instance.Icon == Icons.Material.Filled.Clear).Find("button");

        Assert.Equal("Clear", clear.GetAttribute("aria-label"));
    }

    // Found by the second review: after a lookup that worked, the form can pass a new object with
    // the same ID and no name (after Save, Reset or Cancel). It must be looked up again.
    [Fact]
    public async Task A_value_with_the_same_ID_and_no_name_is_looked_up_again_after_a_lookup_that_worked()
    {
        var calls = 0;
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand*").Respond(_ => { calls++; return Ok(Brands); });
        var ac = RenderAc(c => c.Add(x => x.Value, new ShiftEntitySelectDTO { Value = "1", Text = null }));
        await Task.Delay(50);
        Assert.Equal("Toyota", ac.Instance.Text);

        ac.Render(p => p.Add(x => x.Value, new ShiftEntitySelectDTO { Value = "1", Text = null }).Add(x => x.EntitySet, "Brand"));
        await Task.Delay(50);

        Assert.Equal(2, calls);
        Assert.Equal("Toyota", ac.Instance.Text);
        Assert.Null(ac.Instance.UpdateInitialValueError);
    }

    [Fact]
    public async Task An_ID_that_is_not_found_shows_the_error_and_is_not_asked_for_again()
    {
        var calls = 0;
        var mock = Services.AddMockHttpClient();
        // The server answers, but the list does not hold ID 9.
        mock.When(HttpMethod.Get, BaseUrl + "/Brand*").Respond(_ => { calls++; return Ok(Brands); });
        var value = new ShiftEntitySelectDTO { Value = "9", Text = null };
        var ac = RenderAc(c => c.Add(x => x.Value, value));
        await Task.Delay(50);

        for (var i = 0; i < 3; i++)
        {
            ac.Render(p => p.Add(x => x.Value, value).Add(x => x.EntitySet, "Brand"));
            await Task.Delay(50);
        }

        Assert.Equal(1, calls);
        Assert.NotNull(ac.Instance.UpdateInitialValueError);
    }

    // An HTTP client timeout throws TaskCanceledException, but our own token is not cancelled.
    // It is an error, not a cancel.
    [Fact]
    public async Task A_timeout_of_the_list_request_shows_the_error_line()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Throw(new TaskCanceledException("timeout"));
        var ac = RenderAc();

        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());

        Assert.False(ac.Instance.IsLoading, "spinner still on");
        Assert.NotNull(ac.Instance.FetchError);
        Assert.True(ac.Instance.IsDropdownOpen, "the list opens to show the error line");
    }

    [Fact]
    public async Task A_timeout_of_the_first_lookup_shows_the_error_icon()
    {
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand*").Throw(new TaskCanceledException("timeout"));
        var ac = RenderAc(c => c.Add(x => x.Value, new ShiftEntitySelectDTO { Value = "1", Text = null }));
        await Task.Delay(50);

        Assert.NotNull(ac.Instance.UpdateInitialValueError);
        Assert.False(ac.Instance.IsIntitialValueLoading);
    }

    [Fact]
    public async Task A_search_typed_just_before_leaving_is_not_sent()
    {
        var calls = 0;
        var mock = Services.AddMockHttpClient();
        mock.When(HttpMethod.Get, BaseUrl + "/Brand").Respond(_ => { calls++; return Ok(Brands); });
        var ac = RenderAc();
        await ac.InvokeAsync(() => ac.Instance.InputFocusHandler());
        Assert.Equal(1, calls);

        // The search waits 200 ms (debounce). The user leaves before that, without closing the list first.
        await ac.InvokeAsync(() => ac.Instance.TextChangedHandler("Lex"));
        await ac.InvokeAsync(() => ac.Instance.InputBlurHandler());
        await Task.Delay(400);

        Assert.Equal(1, calls);
        Assert.False(ac.Instance.IsLoading, "spinner on a field that has no focus");
    }
}
