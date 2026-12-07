using Microsoft.Playwright;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Xunit;

namespace ShiftSoftware.ShiftBlazor.Tests.Density;

/// <summary>
/// Starts the Viewer and one browser for all density tests.
/// <para>
/// DENSITY_VIEWER_URL: the address of a Viewer that already runs (for example http://localhost:5169 from
/// "dotnet watch"). When it is empty, the fixture starts the Viewer on a free port and stops it at the end.
/// </para>
/// <para>
/// DENSITY_BROWSER_CHANNEL: the browser Playwright starts. The default "chrome" uses the Google Chrome that is
/// installed on the machine, so nothing is downloaded. Set it to "chromium" after "playwright install chromium".
/// </para>
/// <para>DENSITY_HEADED=1: show the browser while the tests run.</para>
/// </summary>
public sealed class ViewerFixture : IAsyncLifetime
{
    private Process? Viewer;
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> ViewerOutput = new();
    private IPlaywright? Playwright;

    public string BaseUrl { get; private set; } = "";
    public IBrowser Browser { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        var url = Environment.GetEnvironmentVariable("DENSITY_VIEWER_URL");
        BaseUrl = string.IsNullOrWhiteSpace(url) ? await StartViewerAsync() : url.TrimEnd('/');

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        var channel = Environment.GetEnvironmentVariable("DENSITY_BROWSER_CHANNEL");
        // DENSITY_HEADED=1 shows the browser window and slows each step, so a person can watch the tests work.
        var headed = Environment.GetEnvironmentVariable("DENSITY_HEADED") == "1";
        Browser = await Playwright.Chromium.LaunchAsync(new()
        {
            Channel = string.IsNullOrWhiteSpace(channel) ? "chrome" : channel,
            Headless = !headed,
            SlowMo = headed ? 300 : 0,
        });
    }

    public async Task DisposeAsync()
    {
        if (Browser != null)
            await Browser.DisposeAsync();

        Playwright?.Dispose();

        if (Viewer is { HasExited: false })
        {
            Viewer.Kill(entireProcessTree: true);
            await Viewer.WaitForExitAsync();
        }

        AppDomain.CurrentDomain.ProcessExit -= StopViewer;
        Viewer?.Dispose();
    }

    // When the test run stops without DisposeAsync (for example, it is cancelled), the Viewer must stop too.
    // A run that is killed outright can still leave it running; then stop the "dotnet" process by hand.
    private void StopViewer(object? sender, EventArgs e)
    {
        try
        {
            if (Viewer is { HasExited: false })
                Viewer.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The Viewer has already stopped.
        }
    }

    private async Task<string> StartViewerAsync()
    {
        var project = FindViewerProject();
        var url = $"http://127.0.0.1:{FreePort()}";

        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        // The same configuration as this test build (bin/<configuration>/<framework>), so the Viewer that the
        // project reference has just built is the one that runs.
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name ?? "Debug";
        foreach (var argument in new[] { "run", "--project", project, "-c", configuration, "--no-build", "--no-launch-profile", "--urls", url })
            start.ArgumentList.Add(argument);
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";

        Viewer = Process.Start(start) ?? throw new InvalidOperationException("dotnet run did not start the Viewer.");
        AppDomain.CurrentDomain.ProcessExit += StopViewer;
        Viewer.OutputDataReceived += (_, line) => KeepOutput(line.Data);
        Viewer.ErrorDataReceived += (_, line) => KeepOutput(line.Data);
        Viewer.BeginOutputReadLine();
        Viewer.BeginErrorReadLine();

        // Wait until the Viewer answers, for at most two minutes.
        using var http = new HttpClient();
        var deadline = DateTime.UtcNow.AddMinutes(2);
        while (DateTime.UtcNow < deadline)
        {
            if (Viewer.HasExited)
                throw new InvalidOperationException($"The Viewer stopped with exit code {Viewer.ExitCode}. Its last output:{Environment.NewLine}{string.Join(Environment.NewLine, ViewerOutput)}");

            try
            {
                using var response = await http.GetAsync(url);
                if (response.IsSuccessStatusCode)
                    return url;
            }
            catch (HttpRequestException)
            {
                // Not listening yet.
            }

            await Task.Delay(500);
        }

        throw new TimeoutException($"The Viewer did not answer at {url} within two minutes. Its last output:{Environment.NewLine}{string.Join(Environment.NewLine, ViewerOutput)}");
    }

    // The last 40 lines the Viewer wrote, for the error message when it does not start.
    private void KeepOutput(string? line)
    {
        if (line == null)
            return;

        ViewerOutput.Enqueue(line);
        while (ViewerOutput.Count > 40)
            ViewerOutput.TryDequeue(out _);
    }

    // The Viewer project, found from the test output folder (ShiftBlazor.Tests.Density/bin/<configuration>/<framework>).
    private static string FindViewerProject()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            var project = Path.Combine(folder.FullName, "ShiftBlazor.Tests.Viewer", "ShiftBlazor.Tests.Viewer.csproj");
            if (File.Exists(project))
                return project;
        }

        throw new FileNotFoundException("ShiftBlazor.Tests.Viewer.csproj was not found above the test output folder.");
    }

    // A port that is free now. Another program could take it before the Viewer starts; then the Viewer stops and
    // the error above shows its output.
    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

[CollectionDefinition(Name)]
public sealed class ViewerCollection : ICollectionFixture<ViewerFixture>
{
    public const string Name = "Viewer";
}
