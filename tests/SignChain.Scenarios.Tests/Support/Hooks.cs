using TNagy.Webwright;
using Reqnroll;

// Scenarios run side by side. Each one has its own browser context (see BrowserSession), so they do not share state.
[assembly: Microsoft.VisualStudio.TestTools.UnitTesting.Parallelize(Workers = 4, Scope = Microsoft.VisualStudio.TestTools.UnitTesting.ExecutionScope.MethodLevel)]

namespace SignChain.Scenarios.Tests.Support;

[Binding]
public sealed class Hooks
{
    private static ServerFixture? _server;
    private static Playwright? _playwright;
    private static IBrowser? _browser;

    // Starts the server and one browser for the whole test run. Starting Chromium is the slow part, so it is not
    // repeated for every scenario.
    [BeforeTestRun]
    public static async Task StartServerAndBrowser()
    {
        _server = new ServerFixture();
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    [AfterTestRun]
    public static async Task StopServerAndBrowser()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        if (_playwright is not null)
        {
            await _playwright.DisposeAsync();
        }

        _server?.Dispose();
    }

    [BeforeScenario]
    public static async Task StartScenario(ScenarioContext scenario)
    {
        scenario.Set(new ScenarioFiles());
        var session = await BrowserSession.StartAsync(_browser!, _server!.ServerAddress);
        scenario.Set(session);
    }

    [AfterScenario]
    public static async Task StopScenario(ScenarioContext scenario)
    {
        var errors = new List<string>();
        if (scenario.TryGetValue(out BrowserSession? session) && session is not null)
        {
            errors.AddRange(session.BrowserErrors);
            await session.DisposeAsync();
        }

        if (scenario.TryGetValue(out ScenarioFiles? files) && files is not null)
        {
            files.Dispose();
        }

        // A scenario that passes while the page logs an error is still a broken page.
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "The page logged browser errors:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }
    }
}
