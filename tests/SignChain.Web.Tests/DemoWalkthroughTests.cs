using SignChain.Web.Services;

namespace SignChain.Web.Tests;

[TestClass]
public class DemoWalkthroughTests
{
    [TestMethod]
    public async Task EveryStepRunsInOrderAndProducesAnArtifact()
    {
        using var demo = new DemoWalkthrough(new LocalTimestampAuthority());

        while (demo.Completed < DemoWalkthrough.Steps.Count)
        {
            await demo.RunNextAsync();
        }

        Assert.AreEqual(DemoWalkthrough.Steps.Count, demo.Completed);
        for (var i = 0; i < DemoWalkthrough.Steps.Count; i++)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(demo.Artifacts[i]), $"Step {i + 1} produced no artifact.");
        }
    }

    [TestMethod]
    public async Task TheArchiveOpensAndTheChangedCopyIsRefused()
    {
        using var demo = new DemoWalkthrough(new LocalTimestampAuthority());
        while (demo.Completed < DemoWalkthrough.Steps.Count)
        {
            await demo.RunNextAsync();
        }

        Assert.IsNotNull(demo.ArchiveBytes);
        StringAssert.Contains(demo.Artifacts[^2]!, "Whole chain: valid");
        StringAssert.Contains(demo.Artifacts[^1]!, "refused:");
    }

    [TestMethod]
    public async Task RunNextAddsOneStepAtATime()
    {
        using var demo = new DemoWalkthrough(new LocalTimestampAuthority());
        await demo.RunNextAsync();

        Assert.AreEqual(1, demo.Completed);
        Assert.IsNull(demo.Artifacts[1]);
    }
}
