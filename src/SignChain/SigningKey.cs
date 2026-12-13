using Org.BouncyCastle.Crypto;

namespace SignChain;

/// <summary>A private key that signs blocks on behalf of its <see cref="Member"/>.</summary>
public sealed class SigningKey : IDisposable
{
    private readonly AsymmetricCipherKeyPair _keys;

    private SigningKey(SignatureAlgorithm algorithm, AsymmetricCipherKeyPair keys)
    {
        Algorithm = algorithm;
        _keys = keys;
        Member = Member.FromSubjectPublicKeyInfo(algorithm, KeyOperations.ExportSubjectPublicKeyInfo(keys.Public));
    }

    public SignatureAlgorithm Algorithm { get; }

    public Member Member { get; }

    /// <summary>Generates a new key. The default is ML-DSA-65, which is quantum safe.</summary>
    public static SigningKey Generate(SignatureAlgorithm algorithm = SignatureAlgorithm.MlDsa65) =>
        new(algorithm, KeyOperations.Generate(algorithm));

    /// <summary>Imports a key from Base64-encoded PKCS#8 DER, as produced by <see cref="ExportPrivateKey"/>.</summary>
    public static SigningKey Import(SignatureAlgorithm algorithm, string base64Pkcs8PrivateKey)
    {
        ArgumentNullException.ThrowIfNull(base64Pkcs8PrivateKey);

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(base64Pkcs8PrivateKey);
        }
        catch (FormatException ex)
        {
            throw new SignChainException("Signing key is not valid Base64.", ex);
        }

        return new SigningKey(algorithm, KeyOperations.ImportPrivate(algorithm, bytes));
    }

    /// <summary>Exports the private key as Base64-encoded PKCS#8 DER. Keep this secret.</summary>
    public string ExportPrivateKey() =>
        Convert.ToBase64String(KeyOperations.ExportPkcs8PrivateKey(_keys.Private));

    internal string SignBase64(ReadOnlySpan<byte> data) =>
        Convert.ToBase64String(KeyOperations.Sign(_keys.Private, Algorithm, data.ToArray()));

    /// <summary>Kept for API compatibility. Key material is managed memory and needs no explicit release.</summary>
    public void Dispose()
    {
    }
}
