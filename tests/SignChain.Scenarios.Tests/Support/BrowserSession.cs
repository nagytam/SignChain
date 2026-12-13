using Microsoft.Playwright;

namespace SignChain.Scenarios.Tests.Support;

// One page per scenario, in its own browser context, so each scenario starts from a clean state. The browser itself
// is shared by the whole test run, see Hooks.
public sealed class BrowserSession : IAsyncDisposable
{
    private readonly IBrowserContext _context;
    private readonly List<string> _browserErrors = [];

    private BrowserSession(IBrowserContext context, IPage page, Uri baseAddress)
    {
        _context = context;
        Page = page;
        BaseAddress = baseAddress;

        // Errors the page logs or throws while the scenario runs. The hooks fail the scenario on them.
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                _browserErrors.Add($"console error: {message.Text}");
            }
        };
        page.PageError += (_, error) => _browserErrors.Add($"uncaught exception: {error}");
        page.SetDefaultTimeout(Timeouts.Render);
    }

    public IPage Page { get; }

    // The address of the in-process server that hosts the published client.
    public Uri BaseAddress { get; }

    // The console errors and uncaught exceptions logged so far, in the order they happened.
    public IReadOnlyList<string> BrowserErrors => _browserErrors;

    public static async Task<BrowserSession> StartAsync(IBrowser browser, Uri baseAddress)
    {
        var context = await browser.NewContextAsync(new BrowserNewContextOptions { AcceptDownloads = true });

        // The client makes no requests to other hosts, but a scenario must never depend on the internet. Requests to
        // other hosts get an empty success response.
        await context.RouteAsync("**/*", async route =>
        {
            if (new Uri(route.Request.Url).Host == baseAddress.Host)
            {
                await route.ContinueAsync();
            }
            else
            {
                await route.FulfillAsync(new RouteFulfillOptions { Status = 200, Body = string.Empty });
            }
        });

        var page = await context.NewPageAsync();
        return new BrowserSession(context, page, baseAddress);
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync();
    }
}
