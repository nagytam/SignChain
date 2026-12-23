using System.Security.Cryptography;
using Org.BouncyCastle.Crypto;

namespace SignChain;

/// <summary>
/// A signer whose private key stays on a hardware device, such as a YubiKey PIV slot. The device signs
/// SHA-256 digests with ECDSA over P-256, so the signatures are the same as those of <see cref="SignatureAlgorithm.EcdsaP256"/>.
/// </summary>
public interface ISigningDevice
{
    /// <summary>The public key as SubjectPublicKeyInfo DER. It must be an ECDSA P-256 key.</summary>
    byte[] PublicKeyInfo { get; }

    /// <summary>Signs a 32-byte SHA-256 digest and returns the DER-encoded ECDSA signature.</summary>
    byte[] SignDigest(ReadOnlySpan<byte> digest);
}

/// <summary>A private key that signs blocks on behalf of its <see cref="Member"/>.</summary>
public sealed class SigningKey : IDisposable
{
    private readonly AsymmetricCipherKeyPair? _keys;
    private readonly ISigningDevice? _device;

    private SigningKey(SignatureAlgorithm algorithm, AsymmetricCipherKeyPair keys)
    {
        Algorithm = algorithm;
        _keys = keys;
        Member = Member.FromSubjectPublicKeyInfo(algorithm, KeyOperations.ExportSubjectPublicKeyInfo(keys.Public));
    }

    private SigningKey(ISigningDevice device)
    {
        Algorithm = SignatureAlgorithm.EcdsaP256;
        _device = device;
        Member = Member.FromSubjectPublicKeyInfo(Algorithm, device.PublicKeyInfo);
    }

    public SignatureAlgorithm Algorithm { get; }

    public Member Member { get; }

    /// <summary>True when the private key lives on a hardware device and cannot be exported.</summary>
    public bool IsOnDevice => _device is not null;

    /// <summary>Generates a new key. The default is ML-DSA-65, which is quantum safe.</summary>
    public static SigningKey Generate(SignatureAlgorithm algorithm = SignatureAlgorithm.MlDsa65) =>
        new(algorithm, KeyOperations.Generate(algorithm));

    /// <summary>
    /// Wraps a key held by a hardware device. The key is ECDSA P-256. The device is disposed with this key
    /// if it implements <see cref="IDisposable"/>.
    /// </summary>
    public static SigningKey FromDevice(ISigningDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return new SigningKey(device);
    }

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

    /// <summary>
    /// Exports the private key as Base64-encoded PKCS#8 DER. Keep this secret. A key on a hardware device
    /// has no exportable private key.
    /// </summary>
    public string ExportPrivateKey()
    {
        if (_keys is null)
        {
            throw new SignChainException("The private key is on a hardware device and cannot be exported.");
        }
        return Convert.ToBase64String(KeyOperations.ExportPkcs8PrivateKey(_keys.Private));
    }

    internal string SignBase64(ReadOnlySpan<byte> data)
    {
        if (_device is not null)
        {
            return Convert.ToBase64String(_device.SignDigest(SHA256.HashData(data)));
        }
        return Convert.ToBase64String(KeyOperations.Sign(_keys!.Private, Algorithm, data.ToArray()));
    }

    /// <summary>
    /// Releases the hardware device, if this key is on one. Software keys hold only managed memory and need no release.
    /// </summary>
    public void Dispose()
    {
        if (_device is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}
