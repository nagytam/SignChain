using System.Security.Cryptography;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;

namespace SignChain;

/// <summary>
/// Generation, import, signing and verification for each <see cref="SignatureAlgorithm"/>.
/// Uses BouncyCastle, a managed implementation, so the same code runs on .NET and in WebAssembly.
/// ECDSA signatures are DER-encoded (r, s) over SHA-256, as <see cref="ECDsa"/> produces them.
/// </summary>
internal static class KeyOperations
{
    private static readonly SecureRandom Random = new();

    private static readonly X9ECParameters P256Curve = ECNamedCurveTable.GetByOid(SecObjectIdentifiers.SecP256r1);

    private static readonly ECDomainParameters P256Domain =
        new(P256Curve.Curve, P256Curve.G, P256Curve.N, P256Curve.H);

    public static AsymmetricCipherKeyPair Generate(SignatureAlgorithm algorithm) => algorithm switch
    {
        SignatureAlgorithm.EcdsaP256 => Generate(new ECKeyPairGenerator(),
            new ECKeyGenerationParameters(P256Domain, Random)),
        SignatureAlgorithm.MlDsa44 => Generate(new MLDsaKeyPairGenerator(),
            new MLDsaKeyGenerationParameters(Random, MLDsaParameters.ml_dsa_44)),
        SignatureAlgorithm.MlDsa65 => Generate(new MLDsaKeyPairGenerator(),
            new MLDsaKeyGenerationParameters(Random, MLDsaParameters.ml_dsa_65)),
        SignatureAlgorithm.MlDsa87 => Generate(new MLDsaKeyPairGenerator(),
            new MLDsaKeyGenerationParameters(Random, MLDsaParameters.ml_dsa_87)),
        SignatureAlgorithm.SlhDsaSha2_128s => Generate(new SlhDsaKeyPairGenerator(),
            new SlhDsaKeyGenerationParameters(Random, SlhDsaParameters.slh_dsa_sha2_128s)),
        _ => throw new SignChainException($"Unsupported algorithm {algorithm}."),
    };

    /// <summary>Imports a public key from SubjectPublicKeyInfo DER and checks that it has the declared algorithm.</summary>
    public static AsymmetricKeyParameter ImportPublic(SignatureAlgorithm algorithm, byte[] subjectPublicKeyInfo)
    {
        AsymmetricKeyParameter key;
        try
        {
            key = PublicKeyFactory.CreateKey(subjectPublicKeyInfo);
        }
        catch (Exception ex) when (ex is not SignChainException)
        {
            throw new SignChainException($"Public key is not a valid {SignatureAlgorithms.ToName(algorithm)} key.", ex);
        }

        if (!key.IsPrivate && Matches(algorithm, key))
        {
            return key;
        }
        throw new SignChainException($"Key is not a {SignatureAlgorithms.ToName(algorithm)} key.");
    }

    public static AsymmetricCipherKeyPair ImportPrivate(SignatureAlgorithm algorithm, byte[] pkcs8)
    {
        AsymmetricKeyParameter privateKey;
        try
        {
            privateKey = PrivateKeyFactory.CreateKey(pkcs8);
        }
        catch (Exception ex) when (ex is not SignChainException)
        {
            throw new SignChainException($"Private key is not a valid {SignatureAlgorithms.ToName(algorithm)} key.", ex);
        }

        if (!privateKey.IsPrivate || !Matches(algorithm, privateKey))
        {
            throw new SignChainException($"Key is not a {SignatureAlgorithms.ToName(algorithm)} key.");
        }

        return new AsymmetricCipherKeyPair(PublicOf(privateKey), privateKey);
    }

    public static byte[] Sign(AsymmetricKeyParameter privateKey, SignatureAlgorithm algorithm, byte[] data) => algorithm switch
    {
        SignatureAlgorithm.EcdsaP256 => SignEcdsa((ECPrivateKeyParameters)privateKey, data),
        _ => SignPostQuantum(privateKey, data),
    };

    public static bool Verify(AsymmetricKeyParameter publicKey, SignatureAlgorithm algorithm, byte[] data, byte[] signature)
    {
        try
        {
            return algorithm == SignatureAlgorithm.EcdsaP256
                ? VerifyEcdsa((ECPublicKeyParameters)publicKey, data, signature)
                : VerifyPostQuantum(publicKey, data, signature);
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or ArgumentException or IOException)
        {
            return false;
        }
    }

    public static byte[] ExportSubjectPublicKeyInfo(AsymmetricKeyParameter publicKey) =>
        SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(publicKey).GetDerEncoded();

    public static byte[] ExportPkcs8PrivateKey(AsymmetricKeyParameter privateKey) =>
        PrivateKeyInfoFactory.CreatePrivateKeyInfo(privateKey).GetDerEncoded();

    public static AsymmetricKeyParameter PublicOf(AsymmetricKeyParameter privateKey) => privateKey switch
    {
        ECPrivateKeyParameters ec => new ECPublicKeyParameters(ec.Parameters.G.Multiply(ec.D).Normalize(), ec.Parameters),
        MLDsaPrivateKeyParameters ml => ml.GetPublicKey(),
        SlhDsaPrivateKeyParameters slh => slh.GetPublicKey(),
        _ => throw new SignChainException("Unsupported key type."),
    };

    private static AsymmetricCipherKeyPair Generate(IAsymmetricCipherKeyPairGenerator generator, KeyGenerationParameters parameters)
    {
        generator.Init(parameters);
        return generator.GenerateKeyPair();
    }

    private static bool Matches(SignatureAlgorithm algorithm, AsymmetricKeyParameter key) => (algorithm, key) switch
    {
        (SignatureAlgorithm.EcdsaP256, ECKeyParameters ec) => ec.Parameters.Curve.Equals(P256Domain.Curve),
        (SignatureAlgorithm.MlDsa44, MLDsaKeyParameters ml) => ml.Parameters.Name == MLDsaParameters.ml_dsa_44.Name,
        (SignatureAlgorithm.MlDsa65, MLDsaKeyParameters ml) => ml.Parameters.Name == MLDsaParameters.ml_dsa_65.Name,
        (SignatureAlgorithm.MlDsa87, MLDsaKeyParameters ml) => ml.Parameters.Name == MLDsaParameters.ml_dsa_87.Name,
        (SignatureAlgorithm.SlhDsaSha2_128s, SlhDsaKeyParameters slh) =>
            slh.Parameters.Name == SlhDsaParameters.slh_dsa_sha2_128s.Name,
        _ => false,
    };

    private static byte[] SignEcdsa(ECPrivateKeyParameters key, byte[] data)
    {
        var signer = new ECDsaSigner();
        signer.Init(true, key);
        var rs = signer.GenerateSignature(SHA256.HashData(data));
        return new DerSequence(new DerInteger(rs[0]), new DerInteger(rs[1])).GetDerEncoded();
    }

    private static bool VerifyEcdsa(ECPublicKeyParameters key, byte[] data, byte[] signature)
    {
        var seq = Asn1Sequence.GetInstance(Asn1Object.FromByteArray(signature));
        var r = DerInteger.GetInstance(seq[0]).Value;
        var s = DerInteger.GetInstance(seq[1]).Value;
        var signer = new ECDsaSigner();
        signer.Init(false, key);
        return signer.VerifySignature(SHA256.HashData(data), r, s);
    }

    private static byte[] SignPostQuantum(AsymmetricKeyParameter privateKey, byte[] data)
    {
        ISigner signer = privateKey switch
        {
            MLDsaPrivateKeyParameters ml => new MLDsaSigner(ml.Parameters, false),
            SlhDsaPrivateKeyParameters slh => new SlhDsaSigner(slh.Parameters, false),
            _ => throw new SignChainException("Unsupported key type."),
        };
        signer.Init(true, privateKey);
        signer.BlockUpdate(data, 0, data.Length);
        return signer.GenerateSignature();
    }

    private static bool VerifyPostQuantum(AsymmetricKeyParameter publicKey, byte[] data, byte[] signature)
    {
        ISigner signer = publicKey switch
        {
            MLDsaPublicKeyParameters ml => new MLDsaSigner(ml.Parameters, false),
            SlhDsaPublicKeyParameters slh => new SlhDsaSigner(slh.Parameters, false),
            _ => throw new SignChainException("Unsupported key type."),
        };
        signer.Init(false, publicKey);
        signer.BlockUpdate(data, 0, data.Length);
        return signer.VerifySignature(signature);
    }
}
