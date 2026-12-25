using System.IO.Compression;
using TNagy.Webwright;

namespace SignChain.Scenarios.Tests.Support;

// Page actions shared by the step definitions and by the Given steps that set up a scenario.
public static class ChainPages
{
    // Creates a chain with the default settings: 3 members, N = 2, P = 3, ML-DSA-65 (the web default).
    public static async Task CreateDefaultChainAsync(Page page, Uri baseAddress)
    {
        await page.GotoAsync(new Uri(baseAddress, "new").ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Create chain", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Chain created", Level = 2, Exact = true }))
            .ToBeVisibleAsync(new AssertionOptions { Timeout = Timeouts.Render });
    }

    // Clicks the download button named "Download <fileName>" and saves the file in the scenario folder.
    public static async Task<string> DownloadAsync(Page page, ScenarioFiles files, string fileName)
    {
        var download = await page.RunAndWaitForDownloadAsync(() =>
            page.GetByRole(AriaRole.Button, new() { Name = $"Download {fileName}", Exact = true }).ClickAsync());

        var path = Path.Combine(files.Directory, download.SuggestedFilename);
        await download.SaveAsAsync(path);
        return path;
    }

    public static List<string> ArchiveEntries(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        return archive.Entries.Select(entry => entry.FullName).ToList();
    }
}
