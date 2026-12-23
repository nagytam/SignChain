using System.Net.Http.Headers;
using System.Security.Cryptography;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Cms;
using Org.BouncyCastle.Tsp;
using Org.BouncyCastle.X509;

namespace SignChain;

/// <summary>Obtains RFC 3161 timestamp tokens over block digests.</summary>
public interface ITimestampAuthority
{
    /// <summary>Returns a DER-encoded RFC 3161 TimeStampToken over the SHA-256 <paramref name="digest"/>.</summary>
    Task<byte[]> TimestampAsync(byte[] digest, CancellationToken cancellationToken = default);
}

/// <summary>
/// A time-stamping service reached over HTTP (RFC 3161, <c>application/timestamp-query</c>).
/// The default is FreeTSA (<see cref="FreeTsaUrl"/>); any RFC 3161 service can be used instead.
/// </summary>
public sealed class Rfc3161TimestampAuthority : ITimestampAuthority
{
    /// <summary>The free public service used when no other authority is configured.</summary>
    public const string FreeTsaUrl = "https://freetsa.org/tsr";

    private const string QueryContentType = "application/timestamp-query";

    private static readonly HttpClient SharedClient = new() { Timeout = TimeSpan.FromSeconds(30) };

    private readonly HttpClient _http;

    /// <summary>Creates an authority at <paramref name="endpoint"/>. The optional client is used for testing.</summary>
    public Rfc3161TimestampAuthority(Uri endpoint, HttpClient? httpClient = null)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!endpoint.IsAbsoluteUri || endpoint.Scheme is not ("http" or "https"))
        {
            throw new SignChainException($"Timestamp authority URL must be an absolute http or https URL: '{endpoint}'.");
        }

        // Requests and replies cross the network in the clear over plain http. Only a service on this machine may use it.
        if (endpoint.Scheme == "http" && !endpoint.IsLoopback)
        {
            throw new SignChainException($"Timestamp authority URL must use https unless it is on this machine: '{endpoint}'.");
        }

        Endpoint = endpoint;
        _http = httpClient ?? SharedClient;
    }

    /// <summary>The authority's URL.</summary>
    public Uri Endpoint { get; }

    /// <summary>An authority for <see cref="FreeTsaUrl"/>.</summary>
    public static Rfc3161TimestampAuthority FreeTsa { get; } = new(new Uri(FreeTsaUrl));

    /// <inheritdoc />
    public async Task<byte[]> TimestampAsync(byte[] digest, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(digest);
        if (digest.Length != SHA256.HashSizeInBytes)
        {
            throw new SignChainException("A timestamp is requested over a SHA-256 digest.");
        }

        var generator = new TimeStampRequestGenerator();
        generator.SetCertReq(true);
        var request = generator.Generate(TspAlgorithms.Sha256, digest);

        using var content = new ByteArrayContent(request.GetEncoded());
        content.Headers.ContentType = new MediaTypeHeaderValue(QueryContentType);

        byte[] body;
        try
        {
            using var response = await _http.PostAsync(Endpoint, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new SignChainException(
                    $"Timestamp authority {Endpoint} answered HTTP {(int)response.StatusCode}.");
            }
            body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new SignChainException($"Timestamp authority {Endpoint} could not be reached: {ex.Message}", ex);
        }

        TimeStampResponse reply;
        try
        {
            reply = new TimeStampResponse(body);
            reply.Validate(request);
        }
        catch (Exception ex) when (ex is TspException or IOException or ArgumentException)
        {
            throw new SignChainException($"Timestamp authority {Endpoint} sent an invalid reply: {ex.Message}", ex);
        }

        if (reply.TimeStampToken is not { } token)
        {
            throw new SignChainException($"Timestamp authority {Endpoint} did not issue a token.");
        }
        return token.GetEncoded();
    }
}

/// <summary>
/// Reads who issued an RFC 3161 token, for display. The name is the subject of the certificate that signed the
/// token. The token does not prove it: the certificate is checked only for internal consistency, not against a
/// trusted authority (see the trust notes in the README).
/// </summary>
public static class TimestampTokens
{
    /// <summary>Returns the subject of the certificate that signed <paramref name="tokenBytes"/>, or null if none can be read.</summary>
    public static string? SignerName(byte[] tokenBytes)
    {
        ArgumentNullException.ThrowIfNull(tokenBytes);
        try
        {
            var token = new TimeStampToken(new CmsSignedData(tokenBytes));
            var certificate = token.ToCmsSignedData().GetCertificates().EnumerateMatches(token.SignerID).FirstOrDefault();
            return certificate?.SubjectDN.ToString();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>True if the token was signed by <see cref="LocalTimestampAuthority"/>, which runs on this machine.</summary>
    public static bool IsLocal(byte[] tokenBytes)
    {
        var signer = SignerName(tokenBytes);
        return signer is not null &&
               string.Equals(signer, new X509Name(LocalTimestampAuthority.SubjectName).ToString(), StringComparison.Ordinal);
    }
}

/// <summary>Checks RFC 3161 tokens offline: the digest they cover and the signature of the time-stamping certificate.</summary>
internal static class TimestampVerifier
{
    /// <summary>The id-kp-timeStamping extended key usage (RFC 3161, section 2.3).</summary>
    private const string TimeStampingUsage = "1.3.6.1.5.5.7.3.8";

    /// <summary>Returns null if the token is a valid timestamp over <paramref name="digest"/>; otherwise the reason.</summary>
    public static string? Verify(byte[] tokenBytes, byte[] digest)
    {
        try
        {
            var token = new TimeStampToken(new CmsSignedData(tokenBytes));
            var info = token.TimeStampInfo;
            if (info.MessageImprintAlgOid != TspAlgorithms.Sha256 ||
                !info.GetMessageImprintDigest().AsSpan().SequenceEqual(digest))
            {
                return "the token does not cover this block's hash";
            }

            var certificate = token.ToCmsSignedData().GetCertificates().EnumerateMatches(token.SignerID).FirstOrDefault();
            if (certificate is null)
            {
                return "the token has no signing certificate";
            }

            if (certificate.GetExtendedKeyUsage()?.Any(usage => usage.ToString() == TimeStampingUsage) != true)
            {
                return "the signing certificate is not a time-stamping certificate";
            }

            token.Validate(certificate);
            return null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return ex.Message;
        }
    }
}
