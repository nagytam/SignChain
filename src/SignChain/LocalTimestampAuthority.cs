using System.Security.Cryptography;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Prng;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Tsp;
using Org.BouncyCastle.Utilities.Collections;
using Org.BouncyCastle.X509;

namespace SignChain;

/// <summary>
/// A time-stamping service that runs in-process. It issues RFC 3161 tokens in the same format as a remote
/// authority, takes the time from this machine's clock, and signs each token with a local ECDSA P-256 key.
/// The certificate is self-signed and carries the id-kp-timeStamping usage, so the tokens pass the same
/// offline checks as tokens from a remote authority.
/// <para>
/// It is a fallback for when no remote authority can be reached (see <see cref="FallbackTimestampAuthority"/>).
/// No third party vouches for the time, so a token from this service proves only what the local clock
/// said and that this service signed it.
/// </para>
/// </summary>
public sealed class LocalTimestampAuthority : ITimestampAuthority
{
    /// <summary>The subject of the local time-stamping certificate. It names the signer in every token.</summary>
    public const string SubjectName = "CN=SignChain local timestamp service (not a third-party authority)";

    /// <summary>The policy OID stated in every token. It is local to this service, so it names no published policy.</summary>
    private const string PolicyOid = "1.3.6.1.4.1.99999.1";

    private readonly TimeProvider _clock;
    private readonly AsymmetricKeyParameter _privateKey;
    private readonly X509Certificate _certificate;

    /// <summary>Creates a service with a new key pair and certificate. <paramref name="clock"/> defaults to the system clock.</summary>
    public LocalTimestampAuthority(TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        (_privateKey, _certificate) = CreateSigner(_clock.GetUtcNow().UtcDateTime);
    }

    /// <inheritdoc />
    public Task<byte[]> TimestampAsync(byte[] digest, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(digest);
        if (digest.Length != SHA256.HashSizeInBytes)
        {
            throw new SignChainException("A timestamp is requested over a SHA-256 digest.");
        }
        cancellationToken.ThrowIfCancellationRequested();

        var requests = new TimeStampRequestGenerator();
        requests.SetCertReq(true);
        var nonce = new BigInteger(1, RandomNumberGenerator.GetBytes(16));
        var request = requests.Generate(TspAlgorithms.Sha256, digest, nonce);

        // A token generator keeps per-call state, so one is built for each request.
        var generator = new TimeStampTokenGenerator(_privateKey, _certificate, TspAlgorithms.Sha256, PolicyOid);
        generator.SetCertificates(CollectionUtilities.CreateStore(new[] { _certificate }));

        var serial = new BigInteger(1, RandomNumberGenerator.GetBytes(16));
        var token = generator.Generate(request, serial, _clock.GetUtcNow().UtcDateTime);
        return Task.FromResult(token.GetEncoded());
    }

    private static (AsymmetricKeyParameter PrivateKey, X509Certificate Certificate) CreateSigner(DateTime now)
    {
        var random = new SecureRandom(new DigestRandomGenerator(new Org.BouncyCastle.Crypto.Digests.Sha256Digest()));
        var curve = SecNamedCurves.GetByName("secp256r1");
        var domain = new ECDomainParameters(curve.Curve, curve.G, curve.N, curve.H);
        var generator = new ECKeyPairGenerator();
        generator.Init(new ECKeyGenerationParameters(domain, random));
        var keys = generator.GenerateKeyPair();

        var subject = new X509Name(SubjectName);
        var certGenerator = new X509V3CertificateGenerator();
        certGenerator.SetSerialNumber(new BigInteger(1, RandomNumberGenerator.GetBytes(16)));
        certGenerator.SetIssuerDN(subject);
        certGenerator.SetSubjectDN(subject);
        certGenerator.SetNotBefore(now.AddDays(-1));
        certGenerator.SetNotAfter(now.AddYears(1));
        certGenerator.SetPublicKey(keys.Public);
        certGenerator.AddExtension(X509Extensions.ExtendedKeyUsage, true,
            new ExtendedKeyUsage(KeyPurposeID.id_kp_timeStamping));

        var certificate = certGenerator.Generate(new Asn1SignatureFactory("SHA256WITHECDSA", keys.Private, random));
        return (keys.Private, certificate);
    }
}

/// <summary>
/// Asks a primary authority for a timestamp and, when that authority is not available, uses a fallback instead.
/// "Not available" covers an unreachable server, an HTTP error, an invalid reply and a timeout.
/// Cancellation by the caller is not a failure and is passed through.
/// </summary>
public sealed class FallbackTimestampAuthority : ITimestampAuthority
{
    /// <summary>Creates an authority that uses <paramref name="fallback"/> when <paramref name="primary"/> fails.</summary>
    public FallbackTimestampAuthority(ITimestampAuthority primary, ITimestampAuthority fallback)
    {
        Primary = primary ?? throw new ArgumentNullException(nameof(primary));
        Fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
    }

    /// <summary>The authority tried first, normally a remote RFC 3161 service.</summary>
    public ITimestampAuthority Primary { get; }

    /// <summary>The authority used when the primary is not available.</summary>
    public ITimestampAuthority Fallback { get; }

    /// <inheritdoc />
    public async Task<byte[]> TimestampAsync(byte[] digest, CancellationToken cancellationToken = default)
    {
        try
        {
            return await Primary.TimestampAsync(digest, cancellationToken);
        }
        catch (Exception ex) when (ex is SignChainException ||
                                   (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return await Fallback.TimestampAsync(digest, cancellationToken);
        }
    }
}
