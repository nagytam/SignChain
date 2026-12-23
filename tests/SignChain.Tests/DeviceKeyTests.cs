using System.Security.Cryptography;
using SignChain;

namespace SignChain.Tests;

/// <summary>A key held by a hardware device: it signs through the device and its private key is never exported.</summary>
[TestClass]
public sealed class DeviceKeyTests
{
    /// <summary>Stands in for a YubiKey: the private key is reachable only through <see cref="SignDigest"/>.</summary>
    private sealed class FakeDevice : ISigningDevice, IDisposable
    {
        private readonly ECDsa _ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public bool Disposed { get; private set; }

        public byte[] PublicKeyInfo => _ecdsa.ExportSubjectPublicKeyInfo();

        public byte[] SignDigest(ReadOnlySpan<byte> digest) =>
            _ecdsa.SignHash(digest, DSASignatureFormat.Rfc3279DerSequence);

        public void Dispose()
        {
            Disposed = true;
            _ecdsa.Dispose();
        }
    }

    [TestMethod]
    public void Device_signature_verifies_with_the_member_and_is_ecdsa_p256()
    {
        using var key = SigningKey.FromDevice(new FakeDevice());
        var block = Block.Create(1, Block.GenesisPreviousHash, "pay 10 to Dana");

        block.Sign(key);

        Assert.IsTrue(key.IsOnDevice);
        Assert.AreEqual(SignatureAlgorithm.EcdsaP256, key.Algorithm);
        var signature = block.Signatures.Single();
        Assert.AreEqual(key.Member.Fingerprint, signature.Fingerprint);
        Assert.IsTrue(key.Member.Verify(block.SigningBytes, signature.Signature));
        Assert.IsFalse(key.Member.Verify(block.SigningBytes.Append((byte)0).ToArray(), signature.Signature));
    }

    [TestMethod]
    public void Device_key_private_half_cannot_be_exported()
    {
        using var key = SigningKey.FromDevice(new FakeDevice());

        Assert.Throws<SignChainException>(() => key.ExportPrivateKey());
        Assert.Throws<SignChainException>(() => KeyFile.Format(key));
    }

    [TestMethod]
    public void Disposing_the_key_releases_the_device()
    {
        var device = new FakeDevice();
        SigningKey.FromDevice(device).Dispose();

        Assert.IsTrue(device.Disposed);
    }

    [TestMethod]
    public void Device_key_can_sign_a_genesis_block_with_ecdsa_allowed()
    {
        var software = TestData.Keys(4);
        using var device = SigningKey.FromDevice(new FakeDevice());
        var members = software.Append(device).Select(k => k.Member).ToList();
        var allowed = SignatureAlgorithms.QuantumSafe.Append(SignatureAlgorithm.EcdsaP256);
        var policy = new SigningPolicy(3, 4, members, allowed);

        var genesis = TestData.Stamp(Chain.CreateGenesis(policy, ChainRules.Default,
            [software[0], software[1], software[2], device], TestData.Timestamp));

        Assert.IsTrue(Chain.VerifyGenesis(genesis).IsValid);
    }
}
