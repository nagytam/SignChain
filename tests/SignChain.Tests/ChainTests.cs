using SignChain;

namespace SignChain.Tests;

[TestClass]
public sealed class ChainTests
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

    private Chain NewChain() => Chain.Create(_folder.Path, _genesis);

    private static Block DataBlock(Chain chain, string text, params SigningKey[] signers)
    {
        var block = Block.Create(chain.NextIndex, chain.TipHash, text);
        foreach (var signer in signers)
        {
            block.Sign(signer);
        }
        return TestData.Stamp(block);
    }

    private static Block PolicyBlock(Chain chain, SigningPolicy policy, params SigningKey[] signers)
    {
        var block = Block.CreatePolicyChange(chain.NextIndex, chain.TipHash, policy);
        foreach (var signer in signers)
        {
            block.Sign(signer);
        }
        return TestData.Stamp(block);
    }

    [TestMethod]
    public void Genesis_defines_policy_and_rules()
    {
        var chain = NewChain();

        Assert.AreEqual(3, chain.Policy.Threshold);
        Assert.AreEqual(4, chain.Policy.PolicyThreshold);
        Assert.AreEqual(5, chain.Policy.TotalMembers);
        Assert.AreEqual(ChainRules.Default.MaxChangesPerPolicyBlock, chain.Rules.MaxChangesPerPolicyBlock);
        Assert.AreEqual(1, chain.Blocks.Count);
        Assert.AreEqual(chain.GenesisHash, chain.TipHash);
        Assert.IsTrue(File.Exists(Path.Combine(_folder.Path, "chain.txt")));
        Assert.IsTrue(File.Exists(Chain.BlockFilePath(_folder.Path, 0)));
    }

    [TestMethod]
    public void Genesis_needs_the_policy_threshold_of_signatures()
    {
        var weak = Chain.CreateGenesis(_policy, ChainRules.Default, _keys.Take(3), TestData.Timestamp);

        Assert.Throws<SignChainException>(() => Chain.Create(_folder.Path, weak));
    }

    [TestMethod]
    public void Create_refuses_to_overwrite_an_existing_chain()
    {
        NewChain();

        Assert.Throws<SignChainException>(() => Chain.Create(_folder.Path, _genesis));
    }

    [TestMethod]
    public void Data_block_with_N_signatures_is_appended_and_stored_separately()
    {
        var chain = NewChain();
        var block = DataBlock(chain, "pay 10", _keys[0], _keys[2], _keys[4]);

        chain.Append(block);

        Assert.AreEqual(2, chain.Blocks.Count);
        Assert.IsTrue(File.Exists(Chain.BlockFilePath(_folder.Path, 1)));
        Assert.AreEqual(block.Hash, chain.TipHash);
        Assert.IsTrue(File.ReadAllText(Path.Combine(_folder.Path, "chain.txt")).Contains("block: 1 " + block.Hash));
        Assert.IsTrue(chain.Validate().IsValid);
    }

    [TestMethod]
    public void Data_block_with_fewer_than_N_signatures_is_rejected_and_nothing_is_written()
    {
        var chain = NewChain();
        var block = DataBlock(chain, "two signatures", _keys[0], _keys[1]);

        var ex = Assert.Throws<SignChainException>(() => chain.Append(block));

        StringAssert.Contains(ex.Message, "2 valid signature(s), 3 of 5 required");
        Assert.AreEqual(1, chain.Blocks.Count);
        Assert.IsFalse(File.Exists(Chain.BlockFilePath(_folder.Path, 1)));
    }

    [TestMethod]
    public void Signature_from_unauthorized_key_does_not_count()
    {
        using var outsider = SigningKey.Generate();
        var chain = NewChain();
        var block = DataBlock(chain, "outsider", _keys[0], _keys[1], outsider);

        var ex = Assert.Throws<SignChainException>(() => chain.Append(block));

        StringAssert.Contains(ex.Message, "is not authorized");
    }

    [TestMethod]
    public void Duplicate_signer_in_block_file_is_rejected()
    {
        var chain = NewChain();
        var block = DataBlock(chain, "duplicate", _keys[0], _keys[1], _keys[2]);
        var signatureLine = block.ToText().Split('\n').First(l => l.StartsWith("signature: ", StringComparison.Ordinal));

        var forged = Block.Parse(block.ToText() + signatureLine + "\n");

        var ex = Assert.Throws<SignChainException>(() => chain.Append(forged));

        StringAssert.Contains(ex.Message, "signed more than once");
    }

    [TestMethod]
    public void Block_must_link_to_the_tip_and_have_the_next_index()
    {
        var chain = NewChain();

        var wrongPrevious = TestData.Stamp(Block.Create(1, new string('f', 64), "bad link"));
        foreach (var k in _keys.Take(3)) wrongPrevious.Sign(k);
        Assert.Throws<SignChainException>(() => chain.Append(wrongPrevious));

        var wrongIndex = TestData.Stamp(Block.Create(5, chain.TipHash, "bad index"));
        foreach (var k in _keys.Take(3)) wrongIndex.Sign(k);
        Assert.Throws<SignChainException>(() => chain.Append(wrongIndex));

        Assert.AreEqual(1, chain.Blocks.Count);
    }

    [TestMethod]
    public void Policy_change_needs_the_higher_policy_threshold()
    {
        var chain = NewChain();
        var stronger = TestData.Policy(3, 5, _keys);

        var withN = PolicyBlock(chain, stronger, _keys[0], _keys[1], _keys[2]);
        Assert.Throws<SignChainException>(() => chain.Append(withN));

        var withP = PolicyBlock(chain, stronger, _keys[0], _keys[1], _keys[2], _keys[3]);
        chain.Append(withP);

        Assert.AreEqual(5, chain.Policy.PolicyThreshold);
        Assert.AreEqual(3, chain.Policy.Threshold);
    }

    [TestMethod]
    public void After_a_policy_change_data_blocks_use_the_new_policy()
    {
        var chain = NewChain();
        chain.Append(PolicyBlock(chain, TestData.Policy(3, 5, _keys), _keys[0], _keys[1], _keys[2], _keys[3]));

        // Data still needs N=3; the policy threshold of 5 now applies only to policy blocks.
        chain.Append(DataBlock(chain, "after change", _keys[1], _keys[2], _keys[3]));

        Assert.AreEqual(3, chain.Blocks.Count);
        Assert.IsTrue(chain.Validate().IsValid);
    }

    [TestMethod]
    public void Policy_change_adding_and_removing_members_at_once_exceeds_the_rule()
    {
        var chain = NewChain();
        using var newcomer = SigningKey.Generate();
        var replaced = TestData.Policy(3, 4, _keys[0], _keys[1], _keys[2], _keys[3], newcomer);

        var block = PolicyBlock(chain, replaced, _keys[0], _keys[1], _keys[2], _keys[3]);
        var ex = Assert.Throws<SignChainException>(() => chain.Append(block));

        StringAssert.Contains(ex.Message, "2 changes");
    }

    [TestMethod]
    public void Policy_change_moving_threshold_and_policy_threshold_together_exceeds_the_rule()
    {
        var chain = NewChain();
        var block = PolicyBlock(chain, TestData.Policy(4, 5, _keys), _keys[0], _keys[1], _keys[2], _keys[3]);

        var ex = Assert.Throws<SignChainException>(() => chain.Append(block));

        StringAssert.Contains(ex.Message, "2 changes");
    }

    [TestMethod]
    public void Policy_change_cannot_add_members_beyond_the_rules()
    {
        var rules = new ChainRules(3, 5, 2, 1);
        var genesis = TestData.Genesis(_policy, _keys, rules);
        var chain = Chain.Create(_folder.Path, genesis);
        using var newcomer = SigningKey.Generate();
        var grown = TestData.Policy(4, 5, _keys[0], _keys[1], _keys[2], _keys[3], _keys[4], newcomer);

        var ex = Assert.Throws<SignChainException>(() =>
            chain.Append(PolicyBlock(chain, grown, _keys[0], _keys[1], _keys[2], _keys[3])));

        StringAssert.Contains(ex.Message, "Policy has 6 members; rules allow 3 to 5");
    }

    [TestMethod]
    public void Policy_change_cannot_replace_the_chain_rules()
    {
        var chain = NewChain();
        var block = TestData.Stamp(Block.Create(chain.NextIndex, chain.TipHash, TestData.Timestamp,
            System.Text.Encoding.UTF8.GetBytes(PolicyPayload.Encode(_policy, new ChainRules(3, 64, 2, 9))),
            BlockKind.Policy));
        foreach (var k in _keys.Take(4)) block.Sign(k);

        var ex = Assert.Throws<SignChainException>(() => chain.Append(block));

        StringAssert.Contains(ex.Message, "cannot replace the chain rules");
    }

    [TestMethod]
    public void Open_replays_the_chain_including_policy_changes()
    {
        var chain = NewChain();
        chain.Append(PolicyBlock(chain, TestData.Policy(3, 5, _keys), _keys[0], _keys[1], _keys[2], _keys[3]));
        chain.Append(DataBlock(chain, "data", _keys[0], _keys[1], _keys[2]));

        var reopened = Chain.Open(_folder.Path, _genesis.Hash);

        Assert.AreEqual(3, reopened.Blocks.Count);
        Assert.AreEqual(5, reopened.Policy.PolicyThreshold);
        Assert.AreEqual(chain.TipHash, reopened.TipHash);
        Assert.IsTrue(reopened.Validate().IsValid);
    }

    [TestMethod]
    public void Open_rejects_a_different_genesis_than_the_pinned_one()
    {
        NewChain();

        Assert.Throws<SignChainException>(() => Chain.Open(_folder.Path, new string('0', 64)));
    }

    [TestMethod]
    public void Tampering_with_a_block_payload_is_detected_on_open()
    {
        var chain = NewChain();
        chain.Append(DataBlock(chain, "pay 10", _keys[0], _keys[1], _keys[2]));

        var path = Chain.BlockFilePath(_folder.Path, 1);
        File.WriteAllText(path, File.ReadAllText(path).Replace(
            Convert.ToBase64String("pay 10"u8.ToArray()),
            Convert.ToBase64String("pay 1000"u8.ToArray())));

        var ex = Assert.Throws<SignChainException>(() => Chain.Open(_folder.Path));

        StringAssert.Contains(ex.Message, "recorded hash does not match");
    }

    [TestMethod]
    public void Tampering_with_a_policy_block_is_detected_on_open()
    {
        var chain = NewChain();
        chain.Append(PolicyBlock(chain, TestData.Policy(3, 5, _keys), _keys[0], _keys[1], _keys[2], _keys[3]));

        // Replace the stored policy payload with a weaker one; the recorded hash and signatures no longer match.
        var weaker = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
            PolicyPayload.Encode(TestData.Policy(3, 4, _keys), null)));
        var path = Chain.BlockFilePath(_folder.Path, 1);
        var lines = File.ReadAllLines(path).Select(l => l.StartsWith("payload: ", StringComparison.Ordinal) ? "payload: " + weaker : l);
        File.WriteAllLines(path, lines);

        var ex = Assert.Throws<SignChainException>(() => Chain.Open(_folder.Path));

        StringAssert.Contains(ex.Message, "recorded hash does not match");
    }

    [TestMethod]
    public void Changing_a_hash_in_the_chain_file_is_detected()
    {
        var chain = NewChain();
        var chainFile = Path.Combine(_folder.Path, "chain.txt");
        File.WriteAllText(chainFile, File.ReadAllText(chainFile).Replace(chain.GenesisHash, new string('0', 64)));

        var ex = Assert.Throws<SignChainException>(() => Chain.Open(_folder.Path));

        StringAssert.Contains(ex.Message, "does not match");
    }

    [TestMethod]
    public void Open_fails_when_a_listed_block_file_is_missing()
    {
        var chain = NewChain();
        chain.Append(DataBlock(chain, "gone", _keys[0], _keys[1], _keys[2]));
        File.Delete(Chain.BlockFilePath(_folder.Path, 1));

        Assert.Throws<SignChainException>(() => Chain.Open(_folder.Path));
    }

    [TestMethod]
    public void VerifySignatures_reports_a_partially_signed_block()
    {
        var block = Block.Create(0, Block.GenesisPreviousHash, "proposal");
        block.Sign(_keys[0]);
        Assert.IsFalse(Chain.VerifySignatures(block, _policy).IsValid);

        block.Sign(_keys[2]);
        block.Sign(_keys[4]);
        Assert.IsTrue(Chain.VerifySignatures(block, _policy).IsValid);
    }

    [TestMethod]
    public void Policy_change_can_allow_a_classical_algorithm_and_is_stored_in_the_chain()
    {
        var chain = NewChain();
        var allowed = new[] { SignatureAlgorithm.MlDsa65, SignatureAlgorithm.EcdsaP256 };

        chain.Append(PolicyBlock(chain, TestData.PolicyWith(allowed, 3, 4, _keys), _keys[0], _keys[1], _keys[2], _keys[3]));

        Assert.IsTrue(chain.Policy.AllowedAlgorithms.Contains(SignatureAlgorithm.EcdsaP256));
        var reopened = Chain.Open(_folder.Path, _genesis.Hash);
        Assert.IsTrue(reopened.Policy.AllowedAlgorithms.Contains(SignatureAlgorithm.EcdsaP256));
    }

    [TestMethod]
    public void Policy_change_to_the_allowed_algorithms_counts_as_a_change()
    {
        var chain = NewChain();
        var allowed = new[] { SignatureAlgorithm.MlDsa65, SignatureAlgorithm.EcdsaP256 };
        var block = PolicyBlock(chain, TestData.PolicyWith(allowed, 3, 4, _keys), _keys[0], _keys[1], _keys[2], _keys[3]);

        // Allowing a classical algorithm and also changing the policy threshold is two changes.
        var twoChanges = PolicyBlock(chain, TestData.PolicyWith(allowed, 3, 5, _keys), _keys[0], _keys[1], _keys[2], _keys[3]);
        var ex = Assert.Throws<SignChainException>(() => chain.Append(twoChanges));
        StringAssert.Contains(ex.Message, "2 changes");

        chain.Append(block);
    }

    [TestMethod]
    public void Policy_cannot_drop_an_algorithm_still_used_by_a_member()
    {
        // The policy itself is invalid, so it cannot even be built: the members' ML-DSA-65 keys are not allowed.
        var ex = Assert.Throws<SignChainException>(() =>
            TestData.PolicyWith(new[] { SignatureAlgorithm.MlDsa44 }, 3, 4, _keys));

        StringAssert.Contains(ex.Message, "does not allow");
    }

    [TestMethod]
    public void Genesis_with_classical_members_is_rejected_by_default()
    {
        var classical = TestData.Keys(5, SignatureAlgorithm.EcdsaP256);

        Assert.Throws<SignChainException>(() => TestData.Policy(3, 4, classical));
    }
}
