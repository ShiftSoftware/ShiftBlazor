using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MudBlazor;
using RichardSzalay.MockHttp;
using ShiftSoftware.ShiftBlazor.Enums;
using ShiftSoftware.ShiftEntity.Core.Attention;
using ShiftSoftware.ShiftEntity.Core.Extensions;

namespace ShiftSoftware.ShiftBlazor.Tests.Components.Attention;

/// <summary>
/// A clear that the user asked for must say when it fails. A clear that the form does by itself must not
/// disturb the user, but must leave a line in the log.
/// </summary>
public class ClearAttentionFailureTests : ShiftBlazorTestContext
{
    private readonly LogLines Log = new();

    public ClearAttentionFailureTests()
    {
        Services.AddLogging(x => x.AddProvider(Log));
        MockHttp.When(HttpMethod.Get, BaseUrl.AddUrlPath("Product/1/attention")).RespondJson(Array.Empty<object>());
    }

    private static readonly StoredAttentionSignal Signal = new() { Source = "Test", Category = "Check", Severity = AttentionSeverity.Warning };

    private void ServerAnswers(HttpStatusCode status) =>
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Product/1/attention/clear")).Respond(status);

    private (IRenderedComponent<IncludeMudProviders> Providers, IRenderedComponent<ShiftEntityForm<SampleDTO>> Form) Open(bool clearOnOpen = false)
    {
        var providers = Render<IncludeMudProviders>();
        var form = Render<ShiftEntityForm<SampleDTO>>(p => p
            .Add(x => x.Endpoint, "Product")
            .Add(x => x.Key, "1")
            .Add(x => x.ClearAttentionOnOpen, clearOnOpen)
            .Add(x => x.AttentionSignals, [Signal]));
        form.WaitForAssertion(() => Assert.True(form.Instance.Value.ID != null && form.Instance.TaskInProgress == FormTasks.None));
        return (providers, form);
    }

    private static int Errors(IRenderedComponent<IncludeMudProviders> providers) =>
        providers.FindComponents<MudSnackbarElement>().Count(x => x.Instance.Snackbar?.Severity == Severity.Error);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldTellTheUserThatTheAcknowledgeFailed(bool oneSignal)
    {
        ServerAnswers(HttpStatusCode.InternalServerError);
        var (providers, form) = Open();

        await form.InvokeAsync(() => oneSignal ? form.Instance.ClearAttentionSignal(Signal) : form.Instance.HandleAttentionAcknowledge());

        providers.WaitForAssertion(() => Assert.Equal(1, Errors(providers)));
        Assert.Contains(Log.Lines, x => x.Contains("500"));
        Assert.False(form.Instance.MadeChanges);
    }

    [Fact]
    public async Task ShouldTellTheUserThatTheServerCannotBeReached()
    {
        MockHttp.When(HttpMethod.Post, BaseUrl.AddUrlPath("Product/1/attention/clear")).Throw(new HttpRequestException("offline"));
        var (providers, form) = Open();

        await form.InvokeAsync(() => form.Instance.HandleAttentionAcknowledge());

        providers.WaitForAssertion(() => Assert.Equal(1, Errors(providers)));
        Assert.Contains(Log.Lines, x => x.Contains("offline"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldOnlyLogAFailureTheUserDidNotAskFor(bool clearOnOpen)
    {
        ServerAnswers(HttpStatusCode.InternalServerError);
        var (providers, form) = Open(clearOnOpen);

        if (!clearOnOpen)
            await form.InvokeAsync(() => form.Instance.ClearAttention());

        form.WaitForAssertion(() => Assert.Contains(Log.Lines, x => x.Contains("500")));
        Assert.Equal(0, Errors(providers));
    }

    [Fact]
    public async Task ShouldStayQuietWhenTheAcknowledgeWorks()
    {
        ServerAnswers(HttpStatusCode.OK);
        var (providers, form) = Open();

        await form.InvokeAsync(() => form.Instance.HandleAttentionAcknowledge());

        Assert.True(form.Instance.MadeChanges);
        Assert.Equal(0, Errors(providers));
        Assert.DoesNotContain(Log.Lines, x => x.Contains("attention", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class LogLines : ILoggerProvider, ILogger
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Lines { get; } = new();

        public ILogger CreateLogger(string categoryName) => categoryName.Contains("ShiftEntityForm") ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue(formatter(state, exception) + " " + exception?.Message);
        public void Dispose() { }
    }
}
