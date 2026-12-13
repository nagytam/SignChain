using SignChain;
using SignChain.Cli;

namespace SignChain.Cli.Tests;

[TestClass]
public sealed class CliTests
{
    private TempFolder _folder = null!;

    [TestInitialize]
    public void Setup() => _folder = new TempFolder();

    [TestCleanup]
    public void Cleanup() => _folder.Dispose();

    private string File(string name) => Path.Combine(_folder.Path, name);

    private static (int Exit, string Output) Run(params string[] args)
    {
        using var output = new StringWriter();
        var exit = Commands.Run(Arguments.Parse(args), output);
        return (exit, output.ToString());
    }

    private string NewMember(string name, string algorithm = "ml-dsa-65")
    {
        Run("key", "new", "--algorithm", algorithm, "--out", File(name + ".key"), "--public", File(name + ".pub"));
        return File(name + ".pub");
    }

    [TestMethod]
    public void Full_chain_lifecycle_with_data_and_policy_blocks()
    {
        var names = new[] { "a", "b", "c", "d", "e" };
        foreach (var name in names)
        {
            NewMember(name);
        }

        var genesis = File("genesis.block");
        var members = names.SelectMany(n => new[] { "--member", File(n + ".pub") }).ToArray();
        var signers = names.Take(4).SelectMany(n => new[] { "--sign", File(n + ".key") }).ToArray();
        var (genesisExit, _) = Run(new[] { "genesis", "create", "--threshold", "3", "--policy-threshold", "4" }
            .Concat(members).Concat(signers).Concat(new[] { "--out", genesis }).ToArray());
        Assert.AreEqual(0, genesisExit);

        var chainDir = File("chain");
        Assert.AreEqual(0, Run("chain", "init", "--dir", chainDir, "--genesis", genesis).Exit);

        // A data block signed by N = 3 members is accepted.
        var dataBlock = File("data.block");
        Assert.AreEqual(0, Run("block", "new", "--dir", chainDir, "--payload", "pay 10", "--out", dataBlock).Exit);
        foreach (var name in new[] { "a", "c", "e" })
        {
            Run("block", "sign", "--file", dataBlock, "--key", File(name + ".key"));
        }
        Assert.AreEqual(0, Run("block", "check", "--dir", chainDir, "--file", dataBlock).Exit);
        Assert.AreEqual(0, Run("block", "append", "--dir", chainDir, "--file", dataBlock).Exit);

        var verify = Run("chain", "verify", "--dir", chainDir);
        StringAssert.Contains(verify.Output, "chain is valid: 2 blocks");

        // A policy change needs P = 4 signatures and raises the policy threshold to 5.
        var policyBlock = File("policy.block");
        var newMembers = names.SelectMany(n => new[] { "--member", File(n + ".pub") }).ToArray();
        Run(new[] { "policy", "change", "--dir", chainDir, "--threshold", "3", "--policy-threshold", "5" }
            .Concat(newMembers).Concat(new[] { "--out", policyBlock }).ToArray());
        foreach (var name in new[] { "a", "b", "c", "d" })
        {
            Run("block", "sign", "--file", policyBlock, "--key", File(name + ".key"));
        }
        Assert.AreEqual(0, Run("block", "append", "--dir", chainDir, "--file", policyBlock).Exit);

        var info = Run("chain", "info", "--dir", chainDir);
        StringAssert.Contains(info.Output, "policy threshold: 5");
        StringAssert.Contains(info.Output, "blocks:        3");
    }

    [TestMethod]
    public void Data_block_with_too_few_signatures_is_rejected_by_check_and_append()
    {
        foreach (var name in new[] { "a", "b", "c", "d", "e" })
        {
            NewMember(name);
        }
        var genesis = File("genesis.block");
        var members = new[] { "a", "b", "c", "d", "e" }.SelectMany(n => new[] { "--member", File(n + ".pub") }).ToArray();
        var signers = new[] { "a", "b", "c", "d" }.SelectMany(n => new[] { "--sign", File(n + ".key") }).ToArray();
        Run(new[] { "genesis", "create", "--threshold", "3", "--policy-threshold", "4" }
            .Concat(members).Concat(signers).Concat(new[] { "--out", genesis }).ToArray());
        var chainDir = File("chain");
        Run("chain", "init", "--dir", chainDir, "--genesis", genesis);

        var block = File("block.block");
        Run("block", "new", "--dir", chainDir, "--payload", "too few", "--out", block);
        Run("block", "sign", "--file", block, "--key", File("a.key"));
        Run("block", "sign", "--file", block, "--key", File("b.key"));

        Assert.ThrowsExactly<SignChainException>(() => Run("block", "check", "--dir", chainDir, "--file", block));
        Assert.ThrowsExactly<SignChainException>(() => Run("block", "append", "--dir", chainDir, "--file", block));
        Assert.AreEqual(1, Chain.Open(chainDir).Blocks.Count);
    }

    [TestMethod]
    public void Existing_key_files_are_never_overwritten()
    {
        NewMember("a");

        Assert.ThrowsExactly<SignChainException>(() => Run("key", "new", "--out", File("a.key")));
    }

    [TestMethod]
    public void Classical_members_need_the_algorithm_to_be_allowed()
    {
        foreach (var name in new[] { "a", "b", "c", "d", "e" })
        {
            NewMember(name, "ecdsa-p256");
        }
        var members = new[] { "a", "b", "c", "d", "e" }.SelectMany(n => new[] { "--member", File(n + ".pub") }).ToArray();
        var signers = new[] { "a", "b", "c", "d" }.SelectMany(n => new[] { "--sign", File(n + ".key") }).ToArray();

        Assert.ThrowsExactly<SignChainException>(() =>
            Run(new[] { "genesis", "create", "--threshold", "3", "--policy-threshold", "4" }
                .Concat(members).Concat(signers).Concat(new[] { "--out", File("genesis.block") }).ToArray()));

        var allowed = new[] { "--allow", "ecdsa-p256" };
        Assert.AreEqual(0, Run(new[] { "genesis", "create", "--threshold", "3", "--policy-threshold", "4" }
            .Concat(allowed).Concat(members).Concat(signers).Concat(new[] { "--out", File("genesis.block") }).ToArray()).Exit);
    }

    [TestMethod]
    public void Archive_pack_and_unpack_round_trip_a_chain()
    {
        var names = new[] { "a", "b", "c", "d", "e" };
        foreach (var name in names)
        {
            NewMember(name);
        }
        var members = names.SelectMany(n => new[] { "--member", File(n + ".pub") }).ToArray();
        var signers = names.Take(4).SelectMany(n => new[] { "--sign", File(n + ".key") }).ToArray();
        var genesis = File("genesis.block");
        Run(new[] { "genesis", "create", "--threshold", "3", "--policy-threshold", "4" }
            .Concat(members).Concat(signers).Concat(new[] { "--out", genesis }).ToArray());
        var chainDir = File("chain");
        Run("chain", "init", "--dir", chainDir, "--genesis", genesis);

        var archive = File("chain.signchain");
        Assert.AreEqual(0, Run("archive", "pack", "--dir", chainDir, "--out", archive).Exit);

        var restored = File("restored");
        Assert.AreEqual(0, Run("archive", "unpack", "--file", archive, "--dir", restored).Exit);
        StringAssert.Contains(Run("chain", "verify", "--dir", restored).Output, "chain is valid: 1 blocks");
    }

    [TestMethod]
    public void Archive_pack_requires_the_signchain_extension()
    {
        Directory.CreateDirectory(File("data"));

        Assert.ThrowsExactly<SignChainException>(() =>
            Run("archive", "pack", "--dir", File("data"), "--out", File("data.zip")));
    }

    [TestMethod]
    public void Archive_unpack_of_a_missing_file_is_an_error()
    {
        Assert.ThrowsExactly<SignChainException>(() =>
            Run("archive", "unpack", "--file", File("missing.signchain"), "--dir", File("out")));
    }

    [TestMethod]
    public void Usage_errors_exit_with_usage_exception()
    {
        Assert.ThrowsExactly<UsageException>(() => Run("no", "such", "command"));
        Assert.ThrowsExactly<UsageException>(() => Run("key", "new", "--algorithm"));
        Assert.AreEqual(0, Run("help").Exit);
        StringAssert.Contains(Run("algorithms").Output, "* ml-dsa-65");
    }
}

/// <summary>A temporary folder that is deleted when disposed.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "signchain-cli-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
