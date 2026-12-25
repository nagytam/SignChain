using System.Runtime.CompilerServices;
using TNagy.Webwright;
using SignChain.Tests;

namespace SignChain.Scenarios.Tests.Support;

// One page per scenario, in its own browser context, so each scenario starts from a clean state. The browser itself
// is shared by the whole test run, see Hooks.
public sealed class BrowserSession : IAsyncDisposable
{
    // The public time-stamping service (FreeTSA) is answered the way it answers browsers in production: HTTP 403 with
    // no Access-Control-Allow-Origin header. The browser therefore blocks the request, and the app falls back to its
    // local time-stamping service, as it does for real users. Scenarios never depend on the internet, and a scenario
    // that expects a third-party stamp in the browser would fail here, as it would in production.
    private const string TimeStampHost = "freetsa.org";

    private readonly IBrowserContext _context;
    private readonly List<string> _browserErrors = [];
    private readonly StrongBox<bool> _timeStampRefused;

    private BrowserSession(IBrowserContext context, Page page, Uri baseAddress, StrongBox<bool> timeStampRefused)
    {
        _context = context;
        Page = page;
        BaseAddress = baseAddress;
        _timeStampRefused = timeStampRefused;

        // Errors the page logs or throws while the scenario runs. The hooks fail the scenario on them.
        page.Console += (_, message) =>
        {
            // The time-stamping service's refusal is expected (see TimeStampHost): the browser logs it, then the app falls back.
            if (message.Type == "error" && !IsTimeStampRefusal(message))
            {
                _browserErrors.Add($"console error: {message.Text}");
            }
        };
        page.PageError += (_, error) => _browserErrors.Add($"uncaught exception: {error}");
        page.SetDefaultTimeout(Timeouts.Render);
    }

    public Page Page { get; }

    // The address of the in-process server that hosts the published client.
    public Uri BaseAddress { get; }

    // The console errors and uncaught exceptions logged so far, in the order they happened.
    public IReadOnlyList<string> BrowserErrors => _browserErrors;

    // Webwright's console messages carry no source URL, so the refusal is recognized by its text, and only in a
    // scenario whose route answered a request to the time-stamping service with the refusal above.
    private bool IsTimeStampRefusal(ConsoleMessage message) =>
        _timeStampRefused.Value && message.Text.Contains("Failed to load resource", StringComparison.Ordinal);

    public static async Task<BrowserSession> StartAsync(IBrowser browser, Uri baseAddress)
    {
        var context = await browser.NewContextAsync(new BrowserNewContextOptions { AcceptDownloads = true });
        var timeStampRefused = new StrongBox<bool>(false);

        // The client makes no requests to other hosts, but a scenario must never depend on the internet. Requests to
        // other hosts get an empty success response.
        await context.RouteAsync("**/*", async route =>
        {
            var host = new Uri(route.Request.Url).Host;
            if (host == baseAddress.Host)
            {
                await route.ContinueAsync();
            }
            else if (host == TimeStampHost)
            {
                timeStampRefused.Value = true;
                await route.FulfillAsync(new RouteFulfillOptions { Status = 403, Body = string.Empty });
            }
            else
            {
                await route.FulfillAsync(new RouteFulfillOptions { Status = 200, Body = string.Empty });
            }
        });

        var page = (Page)await context.NewPageAsync();
        return new BrowserSession(context, page, baseAddress, timeStampRefused);
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync();
    }
}
