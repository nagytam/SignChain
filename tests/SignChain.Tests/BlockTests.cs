using SignChain;

namespace SignChain.Tests;

[TestClass]
public sealed class BlockTests
{
    [TestMethod]
    public void Hash_is_deterministic_for_the_same_content()
    {
        var a = Block.Create(0, Block.GenesisPreviousHash, TestData.Timestamp, "data"u8.ToArray());
        var b = Block.Create(0, Block.GenesisPreviousHash, TestData.Timestamp, "data"u8.ToArray());

        Assert.AreEqual(a.Hash, b.Hash);
        Assert.AreEqual(64, a.Hash.Length);
    }

    [TestMethod]
    public void Hash_changes_when_any_content_field_changes()
    {
        var baseline = Block.Create(0, Block.GenesisPreviousHash, TestData.Timestamp, "data"u8.ToArray()).Hash;

        Assert.AreNotEqual(baseline, Block.Create(1, Block.GenesisPreviousHash, TestData.Timestamp, "data"u8.ToArray()).Hash);
        Assert.AreNotEqual(baseline, Block.Create(0, new string('1', 64), TestData.Timestamp, "data"u8.ToArray()).Hash);
        Assert.AreNotEqual(baseline,
            Block.Create(0, Block.GenesisPreviousHash, TestData.Timestamp.AddSeconds(1), "data"u8.ToArray()).Hash);
        Assert.AreNotEqual(baseline, Block.Create(0, Block.GenesisPreviousHash, TestData.Timestamp, "datb"u8.ToArray()).Hash);
        Assert.AreNotEqual(baseline,
            Block.Create(0, Block.GenesisPreviousHash, TestData.Timestamp, "data"u8.ToArray(), BlockKind.Policy).Hash);
    }

    [TestMethod]
    public void Signatures_do_not_change_the_hash()
    {
        using var key = SigningKey.Generate();
        var block = Block.Create(0, Block.GenesisPreviousHash, TestData.Timestamp, "data"u8.ToArray());
        var unsignedHash = block.Hash;

        block.Sign(key);

        Assert.AreEqual(unsignedHash, block.Hash);
    }

    [TestMethod]
    public void Signing_twice_with_the_same_key_is_rejected()
    {
        using var key = SigningKey.Generate();
        var block = Block.Create(0, Block.GenesisPreviousHash, "data");
        block.Sign(key);

        Assert.Throws<SignChainException>(() => block.Sign(key));
    }

    [TestMethod]
    public void Block_text_round_trips_for_data_and_policy_blocks()
    {
        using var a = SigningKey.Generate();
        using var b = SigningKey.Generate();
        var data = TestData.SignedBlock(3, new string('a', 64), "payload with: colons and ünïcode", a, b);

        var parsed = Block.Parse(data.ToText());
        Assert.IsFalse(parsed.HasPayload, "the payload lives in its own file, not in the block text");
        parsed.AttachPayload(data.Payload);

        Assert.AreEqual(data.Index, parsed.Index);
        Assert.AreEqual(data.PreviousHash, parsed.PreviousHash);
        Assert.AreEqual(BlockKind.Data, parsed.Kind);
        Assert.AreEqual(data.Timestamp, parsed.Timestamp);
        CollectionAssert.AreEqual(data.Payload, parsed.Payload);
        Assert.AreEqual(data.Hash, parsed.Hash);
        CollectionAssert.AreEqual(data.Signatures.ToList(), parsed.Signatures.ToList());

        var policy = TestData.Policy(2, 3, a, b, SigningKey.Generate());
        var change = Block.CreatePolicyChange(1, data.Hash, policy, TestData.Timestamp);
        Assert.AreEqual(BlockKind.Policy, Block.Parse(change.ToText()).Kind);
        Assert.AreEqual(change.Hash, Block.Parse(change.ToText()).Hash);
    }

    [TestMethod]
    public void Block_text_is_human_readable()
    {
        var block = Block.Create(0, Block.GenesisPreviousHash, TestData.Timestamp, "hi"u8.ToArray());
        var text = block.ToText();

        StringAssert.StartsWith(text, Block.FormatHeader + "\n");
        StringAssert.Contains(text, "index: 0\n");
        StringAssert.Contains(text, "kind: data\n");
        var digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("hi"u8)).ToLowerInvariant();
        StringAssert.Contains(text, "payload-size: 2\n");
        StringAssert.Contains(text, "payload-sha256: " + digest + "\n");
        StringAssert.DoesNotMatch(text, new System.Text.RegularExpressions.Regex("(?m)^payload: "));
        StringAssert.Contains(text, "hash: " + block.Hash);
    }

    [TestMethod]
    public void Parse_rejects_malformed_block_text()
    {
        Assert.Throws<SignChainException>(() => Block.Parse("not a block"));
        Assert.Throws<SignChainException>(() => Block.Parse(Block.FormatHeader + "\nindex: 0\n"));
        Assert.Throws<SignChainException>(() => Block.Parse(
            Block.FormatHeader + "\nindex: 0\nprevious: x\nkind: data\ntimestamp: 2026-12-13T10:00:00Z\npayload: aGk=\nbogus: 1\n"));
        Assert.Throws<SignChainException>(() => Block.Parse(
            Block.FormatHeader + "\nindex: 0\nprevious: x\nkind: other\ntimestamp: 2026-12-13T10:00:00Z\npayload: aGk=\n"));
    }
}
