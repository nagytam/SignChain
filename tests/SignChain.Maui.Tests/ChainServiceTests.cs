using SignChain;
using SignChain.Maui.Services;

namespace SignChain.Maui.Tests;

[TestClass]
public sealed class ChainServiceTests
{
    private string _root = null!;

    [TestInitialize]
    public void Setup() =>
        _root = Path.Combine(Path.GetTempPath(), "signchain-maui-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static ChainService Service() => new(new LocalTimestampAuthority());

    private NewChainOptions Options(string name, int members = 5, int threshold = 3, int policy = 4,
        SignatureAlgorithm algorithm = SignatureAlgorithm.MlDsa65) =>
        new(Path.Combine(_root, name, "chain"), Path.Combine(_root, name, "keys"), members, threshold, policy, algorithm);

    [TestMethod]
    public async Task CreatedChainHasStampedGenesisAndKeysForEveryMember()
    {
        var options = Options("create");

        var snapshot = await Service().CreateChainAsync(options);

        Assert.HasCount(1, snapshot.Blocks);
        Assert.AreEqual("policy", snapshot.Blocks[0].Kind);
        Assert.HasCount(5, Directory.EnumerateFiles(options.KeysDirectory, "*" + ChainService.KeyFileExtension));
        Assert.IsEmpty(Service().Verify(options.ChainDirectory));
    }

    [TestMethod]
    public async Task AppendedBlockIsSignedByThresholdAndValidates()
    {
        var service = Service();
        var options = Options("append");
        await service.CreateChainAsync(options);

        var snapshot = await service.AppendTextAsync(options.ChainDirectory, options.KeysDirectory, "pay 10 to Dana");

        Assert.HasCount(2, snapshot.Blocks);
        Assert.AreEqual("data", snapshot.Blocks[1].Kind);
        Assert.AreEqual(3, snapshot.Blocks[1].Signatures);
        Assert.AreEqual("pay 10 to Dana", snapshot.Blocks[1].Preview);
        Assert.IsEmpty(service.Verify(options.ChainDirectory));
    }

    [TestMethod]
    public async Task ClassicalEcdsaChainAcceptsBlocks()
    {
        var service = Service();
        var options = Options("ecdsa", algorithm: SignatureAlgorithm.EcdsaP256);
        await service.CreateChainAsync(options);

        var snapshot = await service.AppendTextAsync(options.ChainDirectory, options.KeysDirectory, "signed with P-256");

        Assert.HasCount(2, snapshot.Blocks);
        Assert.IsEmpty(service.Verify(options.ChainDirectory));
    }

    [TestMethod]
    public async Task AppendFailsWhenTooFewKeysAreAvailable()
    {
        var service = Service();
        var options = Options("missing");
        await service.CreateChainAsync(options);
        foreach (var file in Directory.EnumerateFiles(options.KeysDirectory).Take(3).ToList())
        {
            File.Delete(file);
        }

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.AppendTextAsync(options.ChainDirectory, options.KeysDirectory, "too few keys"));
    }
}
