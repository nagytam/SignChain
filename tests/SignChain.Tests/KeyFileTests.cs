using SignChain;

namespace SignChain.Tests;

/// <summary>The shared key formats: the same text is read and written by the command-line, browser and desktop apps.</summary>
[TestClass]
public sealed class KeyFileTests
{
    [TestMethod]
    public void SigningKeyFileRoundTripsWithItsFingerprint()
    {
        using var key = SigningKey.Generate(SignatureAlgorithm.MlDsa65);

        using var read = KeyFile.Parse(KeyFile.Format(key));

        Assert.AreEqual(key.Member.Fingerprint, read.Member.Fingerprint);
        Assert.AreEqual(SignatureAlgorithm.MlDsa65, read.Algorithm);
        Assert.AreEqual(key.Member.Fingerprint + KeyFile.FileExtension, KeyFile.FileName(key));
    }

    [TestMethod]
    public void KeyFileWithoutFingerprintLineIsStillAccepted()
    {
        // Key files written by earlier versions of the command-line tool have no fingerprint line.
        using var key = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);
        var text = $"{KeyFile.Header}\nalgorithm: ecdsa-p256\nprivate: {key.ExportPrivateKey()}\n";

        using var read = KeyFile.Parse(text);

        Assert.AreEqual(key.Member.Fingerprint, read.Member.Fingerprint);
    }

    [TestMethod]
    public void KeyFileWithAWrongFingerprintIsRejected()
    {
        using var key = SigningKey.Generate(SignatureAlgorithm.MlDsa65);
        var text = KeyFile.Format(key).Replace(key.Member.Fingerprint, new string('0', 64), StringComparison.Ordinal);

        Assert.ThrowsExactly<SignChainException>(() => KeyFile.Parse(text));
    }

    [TestMethod]
    public void TextThatIsNotAKeyFileIsRejected()
    {
        Assert.ThrowsExactly<SignChainException>(() => KeyFile.Parse("algorithm: ml-dsa-65\nprivate: AAAA\n"));
    }

    [TestMethod]
    public void MemberLineRoundTripsAndKeepsTheFingerprint()
    {
        using var key = SigningKey.Generate(SignatureAlgorithm.MlDsa44);

        var member = KeyFile.ParseMemberLine(KeyFile.MemberLine(key.Member));

        Assert.AreEqual(key.Member.Fingerprint, member.Fingerprint);
        Assert.AreEqual(SignatureAlgorithm.MlDsa44, member.Algorithm);
    }

    [TestMethod]
    public void MemberLineWithAForeignFingerprintIsRejected()
    {
        using var key = SigningKey.Generate(SignatureAlgorithm.MlDsa44);
        var line = KeyFile.MemberLine(key.Member).Replace(key.Member.Fingerprint, new string('f', 64), StringComparison.Ordinal);

        Assert.ThrowsExactly<SignChainException>(() => KeyFile.ParseMemberLine(line));
    }
}
