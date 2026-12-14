using System.Text;
using Moq;
using SignChain;

namespace SignChain.Tests;

/// <summary>Checks for the hardening of parsing, storage, sync, timestamps and size limits.</summary>
[TestClass]
public sealed class HardeningTests
{
    private TempFolder _folder = null!;
    private SigningKey[] _keys = null!;
    private SigningPolicy _policy = null!;
    private Block _genesis = null!;

    [TestInitialize]
    public void Setup()
    {
        _folder = new TempFolder();
        _keys = TestData.Keys(5);
        _policy = TestData.Policy(3, 4, _keys);
        _genesis = TestData.Genesis(_policy, _keys);
    }

    [TestCleanup]
    public void Cleanup() => _folder.Dispose();

    private static readonly string BlockWithEmptyPrevious =
        "SIGNCHAIN-BLOCK 1\nindex: 1\nprevious: \nkind: data\ntimestamp: 2026-12-13T10:00:00+00:00\n" +
        "payload-size: 3\npayload-sha256: " + new string('0', 64) + "\n";

    /// <summary>A policy commit whose payload carries the given rules text, unsigned, as a peer would send it.</summary>
    private static CommitMessage PolicyCommitWithRules(string rules, SigningKey[] keys, Block genesis)
    {
        var payload = "threshold: 3\npolicy-threshold: 4\nalgorithms: ml-dsa-65\n" +
                      string.Join('\n', keys.Select(k => $"member: {k.Member.Fingerprint} ml-dsa-65 {k.Member.PublicKey}")) +
                      $"\nrules: {rules}\n";
        var block = Block.Create(1, genesis.Hash, DateTimeOffset.Parse("2026-12-13T10:00:00+00:00"),
            Encoding.UTF8.GetBytes(payload), BlockKind.Policy);
        return new CommitMessage(block.ToText(), block.Payload);
    }

    // ---- 1. Malformed input is rejected, never thrown out of the node ----

    [TestMethod]
    public void Block_with_empty_previous_hash_is_rejected_as_a_signchain_error()
    {
        Assert.Throws<SignChainException>(() => Block.Parse(BlockWithEmptyPrevious));
    }

    [TestMethod]
    public void Block_with_a_previous_hash_that_is_not_hex_is_rejected()
    {
        var text = BlockWithEmptyPrevious.Replace("previous: ", "previous: not-a-hash");
        Assert.Throws<SignChainException>(() => Block.Parse(text));
    }

    [TestMethod]
    public void Chain_rules_with_a_repeated_key_are_rejected()
    {
        Assert.Throws<SignChainException>(() =>
            ChainRules.Parse("min-members=3 min-members=3 max-members=64 min-threshold=2 max-changes=1"));
    }

    [TestMethod]
    public void Chain_rules_with_an_unknown_key_are_rejected()
    {
        Assert.Throws<SignChainException>(() =>
            ChainRules.Parse("min-members=3 max-members=64 min-threshold=2 max-changes=1 extra=9"));
    }

    [TestMethod]
    public void Node_drops_a_peer_commit_with_an_empty_previous_hash()
    {
        var network = new Network();
        using var node = Node.Start(network, Path.Combine(_folder.Path, "n0"), _keys[0], _genesis);

        node.Receive("peer", new CommitMessage(BlockWithEmptyPrevious));

        Assert.AreEqual(1, node.Replica.NextIndex);
    }

    [TestMethod]
    public void Node_drops_a_peer_policy_commit_with_a_repeated_rule()
    {
        var network = new Network();
        using var node = Node.Start(network, Path.Combine(_folder.Path, "n0"), _keys[0], _genesis);

        node.Receive("peer", PolicyCommitWithRules(
            "min-members=3 min-members=3 max-members=64 min-threshold=2 max-changes=1", _keys, _genesis));

        Assert.AreEqual(1, node.Replica.NextIndex);
    }

    // ---- 5. The journal is locked and written durably ----

    [TestMethod]
    public void Second_node_on_the_same_folder_is_refused_while_the_first_runs()
    {
        var network = new Network();
        var first = Node.Start(network, Path.Combine(_folder.Path, "n0"), _keys[0], _genesis);

        var ex = Assert.Throws<SignChainException>(() =>
            Node.Start(new Network(), Path.Combine(_folder.Path, "n0"), _keys[0], _genesis));
        StringAssert.Contains(ex.Message, "in use by another process");

        first.Dispose();
        var second = Node.Start(new Network(), Path.Combine(_folder.Path, "n0"), _keys[0], _genesis);
        second.Dispose();
    }

    // ---- 6. A block file left by a crash before chain.txt was updated does not block the chain ----

    [TestMethod]
    public void Unlisted_block_file_left_by_a_crash_is_replaced_by_the_next_append()
    {
        var chainDir = Path.Combine(_folder.Path, "chain");
        var chain = Chain.Create(chainDir, _genesis);
        File.WriteAllText(Chain.BlockFilePath(chainDir, 1), "leftover from a crash");

        var block = TestData.SignedBlock(1, chain.TipHash, "after the crash", _keys[0], _keys[1], _keys[2]);
        chain.Append(block);

        var reopened = Chain.Open(chainDir, _genesis.Hash);
        Assert.AreEqual(2, reopened.Blocks.Count);
        Assert.AreEqual(block.Hash, reopened.TipHash);
    }

    // ---- 8. Archive limits ----

    [TestMethod]
    public void Archive_with_too_many_entries_is_refused_before_anything_is_written()
    {
        var source = Path.Combine(_folder.Path, "src");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "a.txt"), "a");
        File.WriteAllText(Path.Combine(source, "b.txt"), "b");
        var archive = Path.Combine(_folder.Path, "x" + SignChainArchive.FileExtension);
        SignChainArchive.Pack(source, archive);

        var target = Path.Combine(_folder.Path, "out");
        Assert.Throws<SignChainException>(() =>
            SignChainArchive.Unpack(archive, target, new SignChainArchive.UnpackLimits(MaxEntries: 1, MaxUncompressedBytes: long.MaxValue)));
        Assert.IsFalse(Directory.Exists(target));
    }

    [TestMethod]
    public void Archive_that_expands_beyond_the_byte_limit_is_refused()
    {
        var source = Path.Combine(_folder.Path, "src");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "big.txt"), new string('x', 10_000));
        var archive = Path.Combine(_folder.Path, "y" + SignChainArchive.FileExtension);
        SignChainArchive.Pack(source, archive);

        Assert.Throws<SignChainException>(() =>
            SignChainArchive.Unpack(archive, Path.Combine(_folder.Path, "out"),
                new SignChainArchive.UnpackLimits(MaxEntries: 10, MaxUncompressedBytes: 1000)));
    }

    // ---- 10. Timestamps never move backwards ----

    [TestMethod]
    public void Block_earlier_than_its_predecessor_is_rejected()
    {
        var chain = Chain.Create(Path.Combine(_folder.Path, "chain"), _genesis);
        var backdated = Block.Create(1, chain.TipHash, TestData.Timestamp.AddMinutes(-1), Encoding.UTF8.GetBytes("back"));
        backdated.Sign(_keys[0]);
        backdated.Sign(_keys[1]);
        backdated.Sign(_keys[2]);

        var ex = Assert.Throws<SignChainException>(() => chain.Append(backdated));
        StringAssert.Contains(ex.Message, "earlier than the preceding block");
    }

    [TestMethod]
    public void Block_with_the_same_timestamp_as_its_predecessor_is_accepted()
    {
        var chain = Chain.Create(Path.Combine(_folder.Path, "chain"), _genesis);
        chain.Append(TestData.SignedBlock(1, chain.TipHash, "same time", _keys[0], _keys[1], _keys[2]));

        Assert.AreEqual(2, chain.Blocks.Count);
    }

    // ---- 11. Signatures do not carry over to another chain ----

    [TestMethod]
    public void Signatures_of_one_chain_do_not_verify_in_another_chain_with_the_same_members()
    {
        var chainA = Chain.Create(Path.Combine(_folder.Path, "a"), _genesis);
        var otherGenesis = TestData.Stamp(
            Chain.CreateGenesis(_policy, ChainRules.Default, _keys.Take(4), TestData.Timestamp.AddSeconds(1)));
        var chainB = Chain.Create(Path.Combine(_folder.Path, "b"), otherGenesis);

        var signedInA = TestData.SignedBlock(1, chainA.TipHash, "pay 10", _keys[0], _keys[1], _keys[2]);
        var copyForB = Block.Create(1, chainB.TipHash, TestData.Timestamp, Encoding.UTF8.GetBytes("pay 10"));
        foreach (var signature in signedInA.Signatures)
        {
            copyForB.AddSignature(signature);
        }

        Assert.IsTrue(chainA.VerifyPendingSignatures(signedInA).IsValid);
        Assert.IsFalse(chainB.VerifyPendingSignatures(copyForB).IsValid);
    }

    // ---- 13. Size limits and batched sync ----

    [TestMethod]
    public void Payload_above_the_block_limit_is_refused()
    {
        // The check itself, not a 1 GiB array: the limit is the format's, so the test never allocates it.
        Assert.Throws<SignChainException>(() => Block.RequirePayloadSize(Block.MaxPayloadBytes + 1L));
        Assert.Throws<SignChainException>(() => Block.RequirePayloadSize(-1));
        Block.RequirePayloadSize(Block.MaxPayloadBytes);
    }

    [TestMethod]
    public void Block_text_above_the_parser_limit_is_refused()
    {
        Assert.Throws<SignChainException>(() => Block.Parse(new string('a', Block.MaxTextLength + 1)));
    }

    [TestMethod]
    public void Sync_response_carries_at_most_one_batch()
    {
        var nodeDir = Path.Combine(_folder.Path, "n0");
        var chain = Chain.Create(Path.Combine(nodeDir, "chain"), _genesis);
        for (var i = 0; i < 150; i++)
        {
            chain.Append(TestData.SignedBlock(chain.NextIndex, chain.TipHash, "p" + i, _keys[0], _keys[1], _keys[2]));
        }

        var network = new Mock<INetwork>(MockBehavior.Loose);
        object? sent = null;
        network.Setup(n => n.Send(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<object>()))
            .Callback<string, string, object>((_, _, message) => sent = message);
        using var node = Node.Start(network.Object, nodeDir, _keys[0], _genesis);

        node.Receive("peer", new SyncRequestMessage(1));

        var response = sent as SyncResponseMessage;
        Assert.IsNotNull(response);
        Assert.AreEqual(100, response.BlockTexts.Count);
    }
}
