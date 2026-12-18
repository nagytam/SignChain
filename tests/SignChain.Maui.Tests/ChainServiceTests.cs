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
        Assert.AreEqual("genesis", snapshot.Blocks[0].Preview);
        Assert.AreEqual(snapshot.GenesisHash, snapshot.Blocks[0].Hash);
        Assert.HasCount(5, Directory.EnumerateFiles(options.KeysDirectory, "*" + ChainService.KeyFileExtension));
        Assert.IsEmpty(Service().Verify(options.ChainDirectory));
    }

    [TestMethod]
    public async Task KeysAreWrittenInTheSharedKeyFileFormat()
    {
        var options = Options("format");
        await Service().CreateChainAsync(options);

        foreach (var file in Directory.EnumerateFiles(options.KeysDirectory, "*" + KeyFile.FileExtension))
        {
            using var key = KeyFile.Parse(File.ReadAllText(file));
            Assert.AreEqual(KeyFile.FileName(key), Path.GetFileName(file));
        }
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
    public async Task FilePayloadKeepsItsNameAndValidates()
    {
        var service = Service();
        var options = Options("file");
        await service.CreateChainAsync(options);
        var file = Path.Combine(_root, "report.txt");
        File.WriteAllText(file, "quarterly figures");

        var snapshot = await service.AppendFileAsync(options.ChainDirectory, options.KeysDirectory, file);

        Assert.AreEqual("file: report.txt (17 bytes)", snapshot.Blocks[1].Preview);
        Assert.IsEmpty(service.Verify(options.ChainDirectory));
    }

    [TestMethod]
    public async Task BlockTextShowsTheBlockFile()
    {
        var service = Service();
        var options = Options("show");
        await service.CreateChainAsync(options);
        await service.AppendTextAsync(options.ChainDirectory, options.KeysDirectory, "shown");

        var text = service.BlockText(options.ChainDirectory, 1);

        Assert.IsTrue(text.Contains("index: 1", StringComparison.Ordinal));
        Assert.IsTrue(text.Contains("kind: data", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ClassicalEcdsaChainAcceptsBlocks()
    {
        var service = Service();
        var options = Options("ecdsa", algorithm: SignatureAlgorithm.EcdsaP256);
        await service.CreateChainAsync(options);

        var snapshot = await service.AppendTextAsync(options.ChainDirectory, options.KeysDirectory, "signed with P-256");

        Assert.HasCount(2, snapshot.Blocks);
        Assert.IsTrue(snapshot.AllowedAlgorithms.Contains("ecdsa-p256"));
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

    [TestMethod]
    public async Task PolicyChangeReplacesAMemberAndValidates()
    {
        var service = Service();
        var options = Options("policy") with { Rules = new ChainRules(3, 64, 2, 4) };
        await service.CreateChainAsync(options);
        var removed = service.OpenChain(options.ChainDirectory).Roster[0].Fingerprint;

        var snapshot = await service.PolicyChangeAsync(options.ChainDirectory, options.KeysDirectory,
            new PolicyChangeOptions([removed], [], 1, SignatureAlgorithm.MlDsa65, 3, 4));

        Assert.HasCount(2, snapshot.Blocks);
        Assert.AreEqual("policy", snapshot.Blocks[1].Kind);
        Assert.AreEqual(5, snapshot.Members);
        Assert.IsFalse(snapshot.Roster.Any(m => m.Fingerprint == removed));
        Assert.IsEmpty(service.Verify(options.ChainDirectory));
    }

    [TestMethod]
    public async Task PolicyChangeAddsAMemberFromAMemberLine()
    {
        var service = Service();
        var options = Options("add") with { Rules = new ChainRules(3, 64, 2, 4) };
        await service.CreateChainAsync(options);
        using var newcomer = SigningKey.Generate(SignatureAlgorithm.MlDsa65);
        var line = KeyFile.MemberLine(newcomer.Member);

        var snapshot = await service.PolicyChangeAsync(options.ChainDirectory, options.KeysDirectory,
            new PolicyChangeOptions([], [line], 0, SignatureAlgorithm.MlDsa65, 4, 5));

        Assert.AreEqual(6, snapshot.Members);
        Assert.IsTrue(snapshot.Roster.Any(m => m.Fingerprint == newcomer.Member.Fingerprint));
        Assert.IsEmpty(service.Verify(options.ChainDirectory));
    }

    [TestMethod]
    public async Task ExportedArchiveImportsWithTheSameGenesis()
    {
        var service = Service();
        var options = Options("archive");
        var created = await service.CreateChainAsync(options);
        await service.AppendTextAsync(options.ChainDirectory, options.KeysDirectory, "archived");
        var archive = Path.Combine(_root, "exports", "chain.signchain");
        Directory.CreateDirectory(Path.GetDirectoryName(archive)!);

        service.ExportArchive(options.ChainDirectory, archive);
        var restored = Path.Combine(_root, "restored");
        var imported = service.ImportArchive(archive, restored);

        Assert.AreEqual(created.GenesisHash, imported.GenesisHash);
        Assert.HasCount(2, imported.Blocks);
        Assert.IsEmpty(service.Verify(restored));
    }

    [TestMethod]
    public async Task GenesisPinRejectsAnotherChain()
    {
        var service = Service();
        var first = Options("pin-first");
        var second = Options("pin-second");
        await service.CreateChainAsync(first);
        var other = await service.CreateChainAsync(second);

        Assert.ThrowsExactly<SignChainException>(() => service.OpenChain(first.ChainDirectory, other.GenesisHash));
    }
}
