using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ShiftBlazor.Tests.Viewer;
using ShiftBlazor.Tests.Viewer.Pages.Density;
using ShiftSoftware.ShiftBlazor.Extensions;
using ShiftSoftware.ShiftEntity.Core.Extensions;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The density demo's file explorer gets its files from DensityFileExplorerHandler; other requests go out as before.
builder.Services.AddScoped(sp => new HttpClient(new DensityFileExplorerHandler { InnerHandler = new HttpClientHandler() })
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
});

var baseUrl = builder.Configuration!.GetValue<string>("BaseURL")!;

builder.Services.AddShiftBlazor(config =>
{
    config.ShiftConfiguration = options =>
    {
        options.BaseAddress = baseUrl!;
        options.UserListEndpoint = baseUrl.AddUrlPath("odata/IdentityPublicUser"); //ToDo: this parameter should be optional.
        options.AddLanguage("en-US", "English")
               .AddLanguage("en-US", "English RTL", true);
    };
});

var app = builder.Build();
await app.RunAsync();
