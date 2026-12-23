using SignChain;

namespace SignChain.Tests;

[TestClass]
public sealed class TimestampTests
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

    private static Block Signed(Block block, params SigningKey[] signers)
    {
        foreach (var signer in signers)
        {
            block.Sign(signer);
        }
        return block;
    }

    private static string TokenLine(Block block) =>
        block.ToText().Split('\n').First(line => line.StartsWith("rfc3161: ", StringComparison.Ordinal));

    [TestMethod]
    public void Default_authority_is_freetsa()
    {
        Assert.AreEqual("https://freetsa.org/tsr", Rfc3161TimestampAuthority.FreeTsa.Endpoint.ToString());
    }

    [TestMethod]
    public void Authority_url_must_be_http_or_https()
    {
        Assert.Throws<SignChainException>(() => new Rfc3161TimestampAuthority(new Uri("ftp://example.org/tsr")));
    }

    [TestMethod]
    public void Plain_http_authority_is_refused_unless_it_is_on_this_machine()
    {
        Assert.Throws<SignChainException>(() => new Rfc3161TimestampAuthority(new Uri("http://tsa.example.org/tsr")));
        Assert.Throws<SignChainException>(() => new Rfc3161TimestampAuthority(new Uri("http://10.0.0.5/tsr")));

        // Loopback stays allowed: the tests and local services use it.
        _ = new Rfc3161TimestampAuthority(new Uri("http://localhost:8080/tsr"));
        _ = new Rfc3161TimestampAuthority(new Uri("https://tsa.example.org/tsr"));
    }

    [TestMethod]
    public void Stamping_attaches_a_token_without_changing_the_hash_or_the_signatures()
    {
        var block = Block.Create(1, _genesis.Hash, "pay 10 to Dana");
        Signed(block, _keys[0], _keys[1], _keys[2]);
        var hash = block.Hash;
        Assert.IsNull(block.TimestampToken);

        TestData.Stamp(block);

        Assert.IsNotNull(block.TimestampToken);
        Assert.AreEqual(hash, block.Hash);
        Assert.IsTrue(Chain.VerifySignatures(block, _policy).IsValid);
        StringAssert.StartsWith(block.ToText(), Block.FormatHeader + "\n");
    }

    [TestMethod]
    public void Token_survives_a_text_round_trip()
    {
        var block = TestData.Stamp(Block.Create(1, _genesis.Hash, "round trip"));

        var parsed = Block.Parse(block.ToText());

        CollectionAssert.AreEqual(block.TimestampToken, parsed.TimestampToken);
        Assert.AreEqual(block.ToText(), parsed.ToText());
    }

    [TestMethod]
    public void Append_rejects_a_block_without_a_timestamp()
    {
        var chain = Chain.Create(_folder.Path, _genesis);
        var block = Signed(Block.Create(chain.NextIndex, chain.TipHash, "no timestamp"), _keys[0], _keys[1], _keys[2]);

        var ex = Assert.Throws<SignChainException>(() => chain.Append(block));

        StringAssert.Contains(ex.Message, "has no RFC 3161 timestamp");
    }

    [TestMethod]
    public void Append_rejects_a_token_copied_from_another_block()
    {
        var chain = Chain.Create(_folder.Path, _genesis);
        var other = TestData.Stamp(Block.Create(chain.NextIndex, chain.TipHash, "other"));
        var block = TestData.Stamp(Signed(Block.Create(chain.NextIndex, chain.TipHash, "pay 10 to Dana"), _keys[0], _keys[1], _keys[2]));
        var spliced = string.Join('\n', block.ToText().Split('\n')
            .Select(line => line.StartsWith("rfc3161: ", StringComparison.Ordinal) ? TokenLine(other) : line));

        var ex = Assert.Throws<SignChainException>(() => chain.Append(TestData.ParseWithPayload(spliced, block)));

        StringAssert.Contains(ex.Message, "does not cover this block's hash");
    }

    [TestMethod]
    public void Append_rejects_a_tampered_token()
    {
        var chain = Chain.Create(_folder.Path, _genesis);
        var block = Signed(TestData.Stamp(Block.Create(chain.NextIndex, chain.TipHash, "tampered")), _keys[0], _keys[1], _keys[2]);
        var token = Convert.FromBase64String(TokenLine(block)["rfc3161: ".Length..]);
        token[^1] ^= 0x01;
        var tampered = string.Join('\n', block.ToText().Split('\n')
            .Select(line => line.StartsWith("rfc3161: ", StringComparison.Ordinal)
                ? "rfc3161: " + Convert.ToBase64String(token)
                : line));

        var ex = Assert.Throws<SignChainException>(() => chain.Append(TestData.ParseWithPayload(tampered, block)));

        StringAssert.Contains(ex.Message, "invalid RFC 3161 timestamp");
    }

    [TestMethod]
    public void Stamping_fails_when_the_authority_cannot_be_reached()
    {
        var closed = new FakeTsaServer();
        var url = closed.Url;
        closed.Dispose();
        var block = Block.Create(1, _genesis.Hash, "unreachable");

        var ex = Assert.Throws<SignChainException>(() =>
            block.StampAsync(new Rfc3161TimestampAuthority(new Uri(url))).GetAwaiter().GetResult());

        StringAssert.Contains(ex.Message, "could not be reached");
    }

    [TestMethod]
    public void Each_block_is_stamped_with_its_own_request()
    {
        using var tsa = new FakeTsaServer();
        var authority = new Rfc3161TimestampAuthority(new Uri(tsa.Url));

        Block.Create(1, _genesis.Hash, "one").StampAsync(authority).GetAwaiter().GetResult();
        Block.Create(2, _genesis.Hash, "two").StampAsync(authority).GetAwaiter().GetResult();

        Assert.AreEqual(2, tsa.Requests);
    }

    [TestMethod]
    public void Backfill_stamps_blocks_of_an_older_chain_and_keeps_the_chain_valid()
    {
        var chain = Chain.Create(_folder.Path, _genesis);
        chain.Append(TestData.Stamp(Signed(Block.Create(chain.NextIndex, chain.TipHash, "old one"), _keys[0], _keys[1], _keys[2])));
        var chainFile = File.ReadAllText(Path.Combine(_folder.Path, Chain.ChainFileName));

        // Simulate a chain written before timestamps existed: remove the token lines from every block file.
        foreach (var file in Directory.EnumerateFiles(Path.Combine(_folder.Path, Chain.BlocksDirectoryName), "*.block"))
        {
            File.WriteAllLines(file, File.ReadAllLines(file).Where(line => !line.StartsWith("rfc3161: ", StringComparison.Ordinal)));
        }
        Assert.Throws<SignChainException>(() => Chain.Open(_folder.Path));

        var stamped = Chain.AddMissingTimestampsAsync(_folder.Path, TestData.Timestamps).GetAwaiter().GetResult();

        Assert.AreEqual(2, stamped);
        Assert.AreEqual(chainFile, File.ReadAllText(Path.Combine(_folder.Path, Chain.ChainFileName)));
        Assert.AreEqual(2, Chain.Open(_folder.Path).Blocks.Count);
    }

    [TestMethod]
    public async Task Node_without_a_timestamp_authority_cannot_propose()
    {
        var network = new Network();
        var proposer = _keys[1];
        var folder = Path.Combine(_folder.Path, "node");
        // Released at the end of the test: Windows keeps a locked journal from being deleted.
        using var node = Node.Start(network, folder, proposer, _genesis);

        var ex = await Assert.ThrowsAsync<SignChainException>(() => node.ProposeData("no authority"));

        StringAssert.Contains(ex.Message, "has no timestamp authority");
    }

    [TestMethod]
    public void Local_service_issues_a_token_that_passes_the_offline_checks()
    {
        var block = Signed(Block.Create(1, _genesis.Hash, "local"), _keys[0], _keys[1], _keys[2]);

        block.StampAsync(new LocalTimestampAuthority()).GetAwaiter().GetResult();

        Assert.IsNotNull(block.TimestampToken);
        Assert.IsTrue(Chain.VerifySignatures(block, _policy).IsValid);
    }

    [TestMethod]
    public void Chain_accepts_a_block_stamped_by_the_local_service()
    {
        var chain = Chain.Create(_folder.Path, _genesis);
        var block = Signed(Block.Create(chain.NextIndex, chain.TipHash, "local stamp"), _keys[0], _keys[1], _keys[2]);
        block.StampAsync(new LocalTimestampAuthority()).GetAwaiter().GetResult();

        chain.Append(TestData.ParseWithPayload(block.ToText(), block));

        Assert.AreEqual(2, chain.Blocks.Count);
    }

    [TestMethod]
    public void Local_service_rejects_a_digest_that_is_not_sha256()
    {
        var local = new LocalTimestampAuthority();

        Assert.Throws<SignChainException>(() =>
            local.TimestampAsync(new byte[10]).GetAwaiter().GetResult());
    }

    [TestMethod]
    public void Fallback_uses_the_remote_authority_when_it_answers()
    {
        using var tsa = new FakeTsaServer();
        var authority = new FallbackTimestampAuthority(new Rfc3161TimestampAuthority(new Uri(tsa.Url)), new LocalTimestampAuthority());

        Block.Create(1, _genesis.Hash, "remote first").StampAsync(authority).GetAwaiter().GetResult();

        Assert.AreEqual(1, tsa.Requests);
    }

    [TestMethod]
    public void Fallback_uses_the_local_service_when_the_remote_authority_is_unreachable()
    {
        var closed = new FakeTsaServer();
        var url = closed.Url;
        closed.Dispose();
        var authority = new FallbackTimestampAuthority(new Rfc3161TimestampAuthority(new Uri(url)), new LocalTimestampAuthority());
        var block = Block.Create(1, _genesis.Hash, "local fallback");

        block.StampAsync(authority).GetAwaiter().GetResult();

        Assert.IsNotNull(block.TimestampToken);
        Assert.IsNull(TimestampVerifier.Verify(block.TimestampToken, Convert.FromHexString(block.Hash)));
    }
}
