using System.Security.Cryptography;
using SignChain;

namespace SignChain.Tests;

[TestClass]
public sealed class AlgorithmTests
{
    [TestMethod]
    public void Default_policy_allows_quantum_safe_algorithms_only()
    {
        var keys = TestData.Keys(5);
        var policy = TestData.Policy(3, 4, keys);

        CollectionAssert.AreEquivalent(SignatureAlgorithms.QuantumSafe.ToList(), policy.AllowedAlgorithms.ToList());
        Assert.IsFalse(policy.AllowedAlgorithms.Contains(SignatureAlgorithm.EcdsaP256));
        Assert.IsTrue(SignatureAlgorithms.QuantumSafe.All(SignatureAlgorithms.IsQuantumSafe));
        Assert.IsFalse(SignatureAlgorithms.IsQuantumSafe(SignatureAlgorithm.EcdsaP256));
    }

    [TestMethod]
    public void Default_policy_rejects_a_classical_member()
    {
        var keys = TestData.Keys(5);
        keys[4] = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);

        var ex = Assert.Throws<SignChainException>(() => TestData.Policy(3, 4, keys));

        StringAssert.Contains(ex.Message, "ecdsa-p256");
        StringAssert.Contains(ex.Message, "does not allow");
    }

    [TestMethod]
    public void Policy_with_classical_algorithm_allowed_accepts_classical_members()
    {
        var keys = TestData.Keys(5, SignatureAlgorithm.EcdsaP256);

        var policy = TestData.PolicyWith(new[] { SignatureAlgorithm.EcdsaP256 }, 3, 4, keys);

        Assert.IsTrue(policy.AllowedAlgorithms.Contains(SignatureAlgorithm.EcdsaP256));
        Assert.AreEqual(SignatureAlgorithm.EcdsaP256, policy.Members[0].Algorithm);
    }

    [TestMethod]
    public void Policy_must_allow_at_least_one_algorithm()
    {
        var keys = TestData.Keys(5);

        Assert.Throws<SignChainException>(() => TestData.PolicyWith(Array.Empty<SignatureAlgorithm>(), 3, 4, keys));
    }

    [DataTestMethod]
    [DataRow(SignatureAlgorithm.EcdsaP256)]
    [DataRow(SignatureAlgorithm.MlDsa44)]
    [DataRow(SignatureAlgorithm.MlDsa65)]
    [DataRow(SignatureAlgorithm.MlDsa87)]
    [DataRow(SignatureAlgorithm.SlhDsaSha2_128s)]
    public void Each_algorithm_signs_verifies_and_survives_key_export_import(SignatureAlgorithm algorithm)
    {
        if (algorithm == SignatureAlgorithm.SlhDsaSha2_128s && !SlhDsa.IsSupported)
        {
            Assert.Inconclusive("SLH-DSA is not supported on this platform.");
        }

        using var key = SigningKey.Generate(algorithm);
        var data = "payload"u8.ToArray();
        var signature = key.SignBase64(data);

        Assert.AreEqual(algorithm, key.Member.Algorithm);
        Assert.IsTrue(key.Member.Verify(data, signature));
        Assert.IsFalse(key.Member.Verify("other"u8, signature));

        using var restored = SigningKey.Import(algorithm, key.ExportPrivateKey());
        Assert.AreEqual(key.Member.Fingerprint, restored.Member.Fingerprint);
        Assert.IsTrue(restored.Member.Verify(data, restored.SignBase64(data)));

        var member = Member.FromPublicKey(algorithm, key.Member.PublicKey);
        Assert.AreEqual(key.Member.Fingerprint, member.Fingerprint);
        Assert.IsTrue(member.Verify(data, signature));
    }

    [TestMethod]
    public void Signature_by_one_algorithm_does_not_verify_under_another_member()
    {
        using var ml = SigningKey.Generate(SignatureAlgorithm.MlDsa65);
        using var classical = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);
        var data = "payload"u8.ToArray();

        Assert.IsFalse(classical.Member.Verify(data, ml.SignBase64(data)));
        Assert.IsFalse(ml.Member.Verify(data, classical.SignBase64(data)));
    }

    [TestMethod]
    public void Member_public_key_of_the_wrong_algorithm_is_rejected()
    {
        using var ml = SigningKey.Generate(SignatureAlgorithm.MlDsa65);

        Assert.Throws<SignChainException>(() => Member.FromPublicKey(SignatureAlgorithm.MlDsa44, ml.Member.PublicKey));
        Assert.Throws<SignChainException>(() => Member.FromPublicKey(SignatureAlgorithm.EcdsaP256, ml.Member.PublicKey));
    }

    [TestMethod]
    public void Algorithm_names_round_trip_and_unknown_names_are_rejected()
    {
        foreach (var algorithm in SignatureAlgorithms.All)
        {
            Assert.AreEqual(algorithm, SignatureAlgorithms.Parse(SignatureAlgorithms.ToName(algorithm)));
        }

        Assert.Throws<SignChainException>(() => SignatureAlgorithms.Parse("rsa-1024"));
    }
}
