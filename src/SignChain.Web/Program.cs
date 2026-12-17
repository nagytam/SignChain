using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;
using Syncfusion.Blazor;
using SignChain;
using SignChain.Web;
using SignChain.Web.Services;

// Serilog writes to the browser console. Framework logs stay at Warning, our own logs at Information.
var logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
    .CreateLogger();
Log.Logger = logger;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.Logging.ClearProviders();
builder.Logging.AddSerilog(logger, dispose: true);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSyncfusionBlazor();
// Syncfusion's own texts (the upload area, for example) follow the app's language; see SyncfusionTexts.
builder.Services.AddSingleton<ISyncfusionStringLocalizer, SyncfusionTexts>();
// The RFC 3161 time-stamping service for new blocks. Configure it with "Timestamp:Url" in wwwroot/appsettings.json.
// When that service is unavailable, a local time-stamping service signs the token instead.
builder.Services.AddSingleton<LocalTimestampAuthority>();
builder.Services.AddScoped<ITimestampAuthority>(sp => new FallbackTimestampAuthority(
    new Rfc3161TimestampAuthority(
        new Uri(builder.Configuration["Timestamp:Url"] ?? Rfc3161TimestampAuthority.FreeTsaUrl),
        sp.GetRequiredService<HttpClient>()),
    sp.GetRequiredService<LocalTimestampAuthority>()));
// Payload and chain size limits from wwwroot/appsettings.json, checked at start-up.
builder.Services.AddSingleton(SizeLimits.From(builder.Configuration));
builder.Services.AddScoped<ChainWorkspace>();
builder.Services.AddScoped<FileDownloader>();
builder.Services.AddScoped<BrowserKeyStore>();
// One language for the whole app, read from the browser before the first page renders. The help panel follows it.
builder.Services.AddSingleton<Localizer>();
builder.Services.AddScoped<HelpService>();

var host = builder.Build();
await host.Services.GetRequiredService<Localizer>().LoadAsync();
await host.RunAsync();
