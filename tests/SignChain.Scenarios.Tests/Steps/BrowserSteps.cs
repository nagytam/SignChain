using TNagy.Webwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Reqnroll;
using SignChain.Scenarios.Tests.Support;

namespace SignChain.Scenarios.Tests.Steps;

// Steps that drive the browser and check what is on the page. They are shared by all feature files.
[Binding]
public sealed class BrowserSteps(ScenarioContext scenario)
{
    private BrowserSession Browser => scenario.Get<BrowserSession>();

    private ScenarioFiles Files => scenario.Get<ScenarioFiles>();

    private Page Page => Browser.Page;

    [Given("I open the page {string}")]
    public async Task GivenIOpenThePage(string route)
    {
        await Page.GotoAsync(new Uri(Browser.BaseAddress, route).ToString());
    }

    [When("I click the button {string}")]
    public async Task WhenIClickTheButton(string name)
    {
        await Page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).ClickAsync();
    }

    // The fields are Syncfusion numeric boxes, found by the label text next to them. Tab commits the typed value.
    [When("I set {string} to {string}")]
    public async Task WhenISetTo(string label, string value)
    {
        var field = Page.Locator($"xpath=//div[label[normalize-space(.)='{label}']]//input").First;
        await field.FillAsync(value);
        await field.PressAsync("Tab");
    }

    [When("I download {string}")]
    public async Task WhenIDownload(string fileName)
    {
        scenario.Set(await ChainPages.DownloadAsync(Page, Files, fileName), "download");
    }

    // Uploads a file with the given text, as the user would pick it in the file dialog.
    [When("I open the file {string} with the text {string}")]
    public async Task WhenIOpenTheFileWithTheText(string fileName, string text)
    {
        var path = Path.Combine(Files.Directory, fileName);
        await File.WriteAllTextAsync(path, text);
        await ChooseFileAsync(path);
    }

    [When("I open the downloaded file")]
    public async Task WhenIOpenTheDownloadedFile()
    {
        await ChooseFileAsync(scenario.Get<string>("download"));
    }

    // The uploader only queues the chosen file: the user then presses its Upload button, which opens the file.
    private async Task ChooseFileAsync(string path)
    {
        await Page.Locator("input[type=file]").First.SetInputFilesAsync(path);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Upload", Exact = true }).ClickAsync();
    }

    [Then("I see the heading {string}")]
    public async Task ThenISeeTheHeading(string heading)
    {
        await Assertions.Expect(Page.GetByRole(AriaRole.Heading, new() { Name = heading, Level = 1, Exact = true }))
            .ToBeVisibleAsync(new AssertionOptions { Timeout = Timeouts.Render });
    }

    [Then("I see the section {string}")]
    public async Task ThenISeeTheSection(string heading)
    {
        await Assertions.Expect(Page.GetByRole(AriaRole.Heading, new() { Name = heading, Level = 2, Exact = true }))
            .ToBeVisibleAsync(new AssertionOptions { Timeout = Timeouts.Render });
    }

    [Then("I see the text {string}")]
    public async Task ThenISeeTheText(string text)
    {
        await Assertions.Expect(Page.GetByText(text).First)
            .ToBeVisibleAsync(new AssertionOptions { Timeout = Timeouts.Render });
    }

    [Then("the button {string} is disabled")]
    public async Task ThenTheButtonIsDisabled(string name)
    {
        await Assertions.Expect(Page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true }))
            .ToBeDisabledAsync(new AssertionOptions { Timeout = Timeouts.Render });
    }

    [Then("the download is a SignChain archive named {string}")]
    public void ThenTheDownloadIsASignChainArchiveNamed(string fileName)
    {
        var path = scenario.Get<string>("download");
        Assert.AreEqual(fileName, Path.GetFileName(path));

        var entries = ChainPages.ArchiveEntries(path);
        CollectionAssert.Contains(entries, "chain.txt", "The archive has no chain.txt.");
        Assert.IsTrue(entries.Any(entry => entry.StartsWith("blocks/", StringComparison.Ordinal)),
            "The archive has no blocks.");
        // Private keys are never written into the chain.
        Assert.IsFalse(entries.Any(entry => entry.EndsWith(".signkey", StringComparison.OrdinalIgnoreCase)),
            "The archive contains a private key.");
    }
}
