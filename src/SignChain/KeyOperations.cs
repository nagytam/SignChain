using System.Security.Cryptography;

namespace SignChain;

/// <summary>Generation, import, signing and verification for each <see cref="SignatureAlgorithm"/>.</summary>
internal static class KeyOperations
{
    private const string NistP256Oid = "1.2.840.10045.3.1.7";

    public static IDisposable Generate(SignatureAlgorithm algorithm) => algorithm switch
    {
        SignatureAlgorithm.EcdsaP256 => ECDsa.Create(ECCurve.NamedCurves.nistP256),
        SignatureAlgorithm.MlDsa44 => MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa44),
        SignatureAlgorithm.MlDsa65 => MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65),
        SignatureAlgorithm.MlDsa87 => MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa87),
        SignatureAlgorithm.SlhDsaSha2_128s => SlhDsa.GenerateKey(SlhDsaAlgorithm.SlhDsaSha2_128s),
        _ => throw new SignChainException($"Unsupported algorithm {algorithm}."),
    };

    /// <summary>Imports a public key from SubjectPublicKeyInfo DER and checks that it has the declared algorithm.</summary>
    public static IDisposable ImportPublic(SignatureAlgorithm algorithm, byte[] subjectPublicKeyInfo)
    {
        try
        {
            switch (algorithm)
            {
                case SignatureAlgorithm.EcdsaP256:
                    var ecdsa = ECDsa.Create();
                    ecdsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out _);
                    if (ecdsa.ExportParameters(false).Curve.Oid?.Value != NistP256Oid)
                    {
                        ecdsa.Dispose();
                        throw new SignChainException("ECDSA key is not on NIST P-256.");
                    }
                    return ecdsa;
                case SignatureAlgorithm.SlhDsaSha2_128s:
                    var slh = SlhDsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo);
                    CheckAlgorithm(slh.Algorithm.Name == SlhDsaAlgorithm.SlhDsaSha2_128s.Name, slh, algorithm);
                    return slh;
                default:
                    var ml = MLDsa.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo);
                    CheckAlgorithm(ml.Algorithm.Name == MlDsaName(algorithm), ml, algorithm);
                    return ml;
            }
        }
        catch (CryptographicException ex)
        {
            throw new SignChainException($"Public key is not a valid {SignatureAlgorithms.ToName(algorithm)} key.", ex);
        }
    }

    public static IDisposable ImportPrivate(SignatureAlgorithm algorithm, byte[] pkcs8)
    {
        try
        {
            switch (algorithm)
            {
                case SignatureAlgorithm.EcdsaP256:
                    var ecdsa = ECDsa.Create();
                    ecdsa.ImportPkcs8PrivateKey(pkcs8, out _);
                    if (ecdsa.ExportParameters(false).Curve.Oid?.Value != NistP256Oid)
                    {
                        ecdsa.Dispose();
                        throw new SignChainException("ECDSA key is not on NIST P-256.");
                    }
                    return ecdsa;
                case SignatureAlgorithm.SlhDsaSha2_128s:
                    var slh = SlhDsa.ImportPkcs8PrivateKey(pkcs8);
                    CheckAlgorithm(slh.Algorithm.Name == SlhDsaAlgorithm.SlhDsaSha2_128s.Name, slh, algorithm);
                    return slh;
                default:
                    var ml = MLDsa.ImportPkcs8PrivateKey(pkcs8);
                    CheckAlgorithm(ml.Algorithm.Name == MlDsaName(algorithm), ml, algorithm);
                    return ml;
            }
        }
        catch (CryptographicException ex)
        {
            throw new SignChainException($"Private key is not a valid {SignatureAlgorithms.ToName(algorithm)} key.", ex);
        }
    }

    public static byte[] Sign(IDisposable key, SignatureAlgorithm algorithm, byte[] data) => key switch
    {
        ECDsa ecdsa => ecdsa.SignData(data, HashAlgorithmName.SHA256),
        MLDsa ml => ml.SignData(data),
        SlhDsa slh => slh.SignData(data),
        _ => throw new SignChainException($"Cannot sign with {algorithm}."),
    };

    public static bool Verify(IDisposable key, byte[] data, byte[] signature) => key switch
    {
        ECDsa ecdsa => ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256),
        MLDsa ml => ml.VerifyData(data, signature),
        SlhDsa slh => slh.VerifyData(data, signature),
        _ => false,
    };

    public static byte[] ExportSubjectPublicKeyInfo(IDisposable key) => key switch
    {
        ECDsa ecdsa => ecdsa.ExportSubjectPublicKeyInfo(),
        MLDsa ml => ml.ExportSubjectPublicKeyInfo(),
        SlhDsa slh => slh.ExportSubjectPublicKeyInfo(),
        _ => throw new SignChainException("Unsupported key type."),
    };

    public static byte[] ExportPkcs8PrivateKey(IDisposable key) => key switch
    {
        ECDsa ecdsa => ecdsa.ExportPkcs8PrivateKey(),
        MLDsa ml => ml.ExportPkcs8PrivateKey(),
        SlhDsa slh => slh.ExportPkcs8PrivateKey(),
        _ => throw new SignChainException("Unsupported key type."),
    };

    private static string MlDsaName(SignatureAlgorithm algorithm) => algorithm switch
    {
        SignatureAlgorithm.MlDsa44 => MLDsaAlgorithm.MLDsa44.Name,
        SignatureAlgorithm.MlDsa65 => MLDsaAlgorithm.MLDsa65.Name,
        SignatureAlgorithm.MlDsa87 => MLDsaAlgorithm.MLDsa87.Name,
        _ => string.Empty,
    };

    private static void CheckAlgorithm(bool matches, IDisposable key, SignatureAlgorithm algorithm)
    {
        if (!matches)
        {
            key.Dispose();
            throw new SignChainException($"Key is not a {SignatureAlgorithms.ToName(algorithm)} key.");
        }
    }
}
