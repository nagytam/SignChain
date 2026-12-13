using SignChain;

namespace SignChain.Tests;

[TestClass]
public sealed class KeyAndPolicyTests
{
    [TestMethod]
    public void Generated_key_has_fingerprint_derived_from_public_key()
    {
        using var key = SigningKey.Generate();
        var expected = Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(Convert.FromBase64String(key.Member.PublicKey)))
            .ToLowerInvariant();

        Assert.AreEqual(expected, key.Member.Fingerprint);
        Assert.AreEqual(64, key.Member.Fingerprint.Length);
    }

    [TestMethod]
    public void Private_key_export_and_import_produces_the_same_member()
    {
        using var original = SigningKey.Generate();
        using var restored = SigningKey.Import(original.Algorithm, original.ExportPrivateKey());

        Assert.AreEqual(original.Member.Fingerprint, restored.Member.Fingerprint);
    }

    [TestMethod]
    public void Importing_invalid_key_material_throws()
    {
        Assert.Throws<SignChainException>(() => SigningKey.Import(SignatureAlgorithm.MlDsa65, "not base64!"));
        Assert.Throws<SignChainException>(() =>
            SigningKey.Import(SignatureAlgorithm.MlDsa65, Convert.ToBase64String(new byte[] { 1, 2, 3 })));
    }

    [TestMethod]
    public void Member_rejects_invalid_public_key()
    {
        Assert.Throws<SignChainException>(() => Member.FromPublicKey(SignatureAlgorithm.MlDsa65, "%%%"));
        Assert.Throws<SignChainException>(() =>
            Member.FromPublicKey(SignatureAlgorithm.MlDsa65, Convert.ToBase64String(new byte[] { 9, 9, 9 })));
    }

    [TestMethod]
    public void Member_verifies_only_its_own_signature()
    {
        using var signer = SigningKey.Generate();
        using var other = SigningKey.Generate();
        var data = "hello"u8.ToArray();
        var signature = signer.SignBase64(data);

        Assert.IsTrue(signer.Member.Verify(data, signature));
        Assert.IsFalse(other.Member.Verify(data, signature));
        Assert.IsFalse(signer.Member.Verify("tampered"u8, signature));
        Assert.IsFalse(signer.Member.Verify(data, "***"));
    }

    [TestMethod]
    public void Policy_change_threshold_must_be_higher_than_data_threshold()
    {
        var keys = TestData.Keys(5);
        var policy = TestData.Policy(3, 4, keys);

        Assert.AreEqual(3, policy.Threshold);
        Assert.AreEqual(4, policy.PolicyThreshold);
        Assert.AreNotEqual(policy.Threshold, policy.PolicyThreshold);

        Assert.Throws<SignChainException>(() => TestData.Policy(3, 3, keys));
        Assert.Throws<SignChainException>(() => TestData.Policy(3, 2, keys));
        Assert.Throws<SignChainException>(() => TestData.Policy(3, 6, keys));
    }

    [TestMethod]
    public void Threshold_must_be_a_strict_majority()
    {
        var keys = TestData.Keys(4);

        Assert.Throws<SignChainException>(() => TestData.Policy(2, 3, keys));
        Assert.AreEqual(3, TestData.Policy(3, 4, keys).Threshold);
    }

    [TestMethod]
    public void Policy_rejects_empty_and_duplicate_members()
    {
        Assert.Throws<SignChainException>(() => new SigningPolicy(1, 2, Array.Empty<Member>()));

        using var key = SigningKey.Generate();
        Assert.Throws<SignChainException>(() => new SigningPolicy(1, 2, new[] { key.Member, key.Member }));
    }

    [TestMethod]
    public void Chain_rules_reject_invalid_bounds()
    {
        Assert.Throws<SignChainException>(() => new ChainRules(0, 5, 2, 1));
        Assert.Throws<SignChainException>(() => new ChainRules(5, 3, 2, 1));
        Assert.Throws<SignChainException>(() => new ChainRules(3, 5, 0, 1));
        Assert.Throws<SignChainException>(() => new ChainRules(3, 5, 2, 0));
    }
}
