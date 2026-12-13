using Microsoft.Playwright;
using Reqnroll;
using SignChain.Scenarios.Tests.Support;

namespace SignChain.Scenarios.Tests.Steps;

// Steps for the chain workflow that set up a scenario in one call.
[Binding]
public sealed class ChainSteps(ScenarioContext scenario)
{
    private BrowserSession Browser => scenario.Get<BrowserSession>();

    private ScenarioFiles Files => scenario.Get<ScenarioFiles>();

    private IPage Page => Browser.Page;

    [Given("I have created and downloaded a chain")]
    public async Task GivenIHaveCreatedAndDownloadedAChain()
    {
        await ChainPages.CreateDefaultChainAsync(Page, Browser.BaseAddress);
        scenario.Set(await ChainPages.DownloadAsync(Page, Files, "chain.signchain"), "download");
    }
}
