using System.Security.Cryptography;

namespace SignChain;

/// <summary>
/// The public identity of a signer: a public key and its algorithm. A member is identified by the
/// SHA-256 fingerprint of its SubjectPublicKeyInfo.
/// </summary>
public sealed class Member
{
    private readonly byte[] _subjectPublicKeyInfo;

    private Member(SignatureAlgorithm algorithm, byte[] subjectPublicKeyInfo)
    {
        Algorithm = algorithm;
        _subjectPublicKeyInfo = subjectPublicKeyInfo;
        Fingerprint = Convert.ToHexString(SHA256.HashData(subjectPublicKeyInfo)).ToLowerInvariant();
    }

    /// <summary>Lower-case hex SHA-256 of the public key; the member's identifier.</summary>
    public string Fingerprint { get; }

    public SignatureAlgorithm Algorithm { get; }

    /// <summary>The public key as Base64-encoded SubjectPublicKeyInfo.</summary>
    public string PublicKey => Convert.ToBase64String(_subjectPublicKeyInfo);

    /// <summary>Creates a member from a Base64-encoded SubjectPublicKeyInfo public key of the given algorithm.</summary>
    public static Member FromPublicKey(SignatureAlgorithm algorithm, string base64PublicKey)
    {
        ArgumentNullException.ThrowIfNull(base64PublicKey);

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(base64PublicKey);
        }
        catch (FormatException ex)
        {
            throw new SignChainException("Member public key is not valid Base64.", ex);
        }

        return FromSubjectPublicKeyInfo(algorithm, bytes);
    }

    internal static Member FromSubjectPublicKeyInfo(SignatureAlgorithm algorithm, byte[] subjectPublicKeyInfo)
    {
        using var key = KeyOperations.ImportPublic(algorithm, subjectPublicKeyInfo);
        return new Member(algorithm, (byte[])subjectPublicKeyInfo.Clone());
    }

    /// <summary>Verifies a Base64-encoded signature over <paramref name="data"/> with this member's key.</summary>
    public bool Verify(ReadOnlySpan<byte> data, string base64Signature)
    {
        byte[] signature;
        try
        {
            signature = Convert.FromBase64String(base64Signature);
        }
        catch (FormatException)
        {
            return false;
        }

        using var key = KeyOperations.ImportPublic(Algorithm, _subjectPublicKeyInfo);
        return KeyOperations.Verify(key, data.ToArray(), signature);
    }
}
