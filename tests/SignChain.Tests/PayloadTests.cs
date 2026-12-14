using SignChain;

namespace SignChain.Tests;

/// <summary>Payloads of version 3 blocks: stored under their digest, bound by it, and the file name kept in the block.</summary>
[TestClass]
public sealed class PayloadTests
{
    private TempFolder _folder = null!;
    private SigningKey[] _keys = null!;
    private Block _genesis = null!;

    [TestInitialize]
    public void Setup()
    {
        _folder = new TempFolder();
        _keys = TestData.Keys(3);
        _genesis = TestData.Genesis(TestData.Policy(2, 3, _keys), _keys);
    }

    [TestCleanup]
    public void Cleanup() => _folder.Dispose();

    [TestMethod]
    public void The_payload_limit_is_one_gibibyte()
    {
        Assert.AreEqual(1024 * 1024 * 1024, Block.MaxPayloadBytes);
    }

    [TestMethod]
    public void File_name_is_kept_in_the_block_and_is_signed()
    {
        var block = Block.Create(1, _genesis.Hash, TestData.Timestamp, "data"u8.ToArray(), BlockKind.Data, "invoice.pdf");

        Assert.AreEqual("invoice.pdf", Block.Parse(block.ToText()).FileName);

        var renamed = Block.Parse(block.ToText().Replace("file-name: invoice.pdf", "file-name: other.pdf"));
        Assert.AreNotEqual(block.Hash, renamed.Hash, "changing the recorded file name must change the signed content");
    }

    [TestMethod]
    public void Payload_is_stored_under_its_digest_and_the_original_name_is_not_stored_as_a_file_name()
    {
        var chain = Chain.Create(_folder.Path, _genesis);
        var payload = "contract text"u8.ToArray();
        var block = Block.Create(chain.NextIndex, chain.TipHash, TestData.Timestamp, payload, BlockKind.Data, "secret-plan.docx");
        TestData.Stamp(block);
        foreach (var key in _keys)
        {
            block.Sign(key);
        }
        chain.Append(block);

        var stored = Chain.PayloadFilePath(_folder.Path, block.PayloadDigest);
        Assert.AreEqual(Path.Combine("payloads", block.PayloadDigest + ".bin"), Path.GetRelativePath(_folder.Path, stored));
        CollectionAssert.AreEqual(payload, File.ReadAllBytes(stored));
        Assert.IsFalse(Directory.EnumerateFileSystemEntries(_folder.Path, "*", SearchOption.AllDirectories)
            .Any(entry => entry.Contains("secret-plan", StringComparison.Ordinal)),
            "the original file name must not appear in any file name of the chain folder");
        StringAssert.Contains(File.ReadAllText(Chain.BlockFilePath(_folder.Path, 1)), "file-name: secret-plan.docx");
    }

    [TestMethod]
    public void Reopened_chain_loads_and_checks_its_payloads()
    {
        var chain = Chain.Create(_folder.Path, _genesis);
        var block = Block.Create(chain.NextIndex, chain.TipHash, TestData.Timestamp, "reopen me"u8.ToArray());
        TestData.Stamp(block);
        foreach (var key in _keys)
        {
            block.Sign(key);
        }
        chain.Append(block);

        var reopened = Chain.Open(_folder.Path);

        CollectionAssert.AreEqual("reopen me"u8.ToArray(), reopened.Blocks[1].Payload);
        Assert.IsTrue(reopened.Validate().IsValid);
    }

    [TestMethod]
    public void Missing_payload_file_is_detected_on_open()
    {
        var chain = Chain.Create(_folder.Path, _genesis);
        var block = Block.Create(chain.NextIndex, chain.TipHash, TestData.Timestamp, "gone"u8.ToArray());
        TestData.Stamp(block);
        foreach (var key in _keys)
        {
            block.Sign(key);
        }
        chain.Append(block);
        File.Delete(Chain.PayloadFilePath(_folder.Path, block.PayloadDigest));

        var ex = Assert.Throws<SignChainException>(() => Chain.Open(_folder.Path));

        StringAssert.Contains(ex.Message, "is missing");
    }

    [TestMethod]
    public void A_payload_that_does_not_match_the_recorded_digest_is_refused()
    {
        var block = Block.Create(1, _genesis.Hash, TestData.Timestamp, "abcdef"u8.ToArray());
        var parsed = Block.Parse(block.ToText());

        var ex = Assert.Throws<SignChainException>(() => parsed.AttachPayload("abcxyz"u8.ToArray()));

        StringAssert.Contains(ex.Message, "does not match the digest");
        Assert.IsFalse(parsed.HasPayload);
    }

    [TestMethod]
    public void A_block_without_its_payload_cannot_be_appended()
    {
        var chain = Chain.Create(_folder.Path, _genesis);
        var block = Block.Create(chain.NextIndex, chain.TipHash, TestData.Timestamp, "no payload"u8.ToArray());
        TestData.Stamp(block);
        foreach (var key in _keys)
        {
            block.Sign(key);
        }
        var withoutPayload = Block.Parse(block.ToText());

        var ex = Assert.Throws<SignChainException>(() => chain.Append(withoutPayload));

        StringAssert.Contains(ex.Message, "payload is not loaded");
    }

    [TestMethod]
    public void Unsafe_file_names_are_refused()
    {
        foreach (var name in new[] { "../x", "a/b", "a\\b", "..", ".", " lead", "trail ", "bad\nname", new string('n', 256) })
        {
            Assert.Throws<SignChainException>(() =>
                Block.Create(1, _genesis.Hash, TestData.Timestamp, new byte[] { 1 }, BlockKind.Data, name), name);
        }
    }
}
