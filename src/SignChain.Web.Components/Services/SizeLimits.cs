using Microsoft.Extensions.Configuration;

namespace SignChain.Web.Services;

/// <summary>
/// Size limits of the browser app, read from configuration (<c>wwwroot/appsettings.json</c>).
/// <list type="bullet">
/// <item><c>Payload:MaxBytes</c>: the largest payload one block may carry. At most <see cref="Block.MaxPayloadBytes"/>, which is 1 GiB.</item>
/// <item><c>Chain:MaxUncompressedBytes</c>: the most bytes a chain file may expand to when it is opened in the browser.</item>
/// </list>
/// </summary>
public sealed record SizeLimits(long PayloadMaxBytes, long ChainMaxUncompressedBytes)
{
    public const long DefaultPayloadMaxBytes = Block.MaxPayloadBytes;
    public const long DefaultChainMaxUncompressedBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>
    /// The largest <c>.signchain</c> file the browser accepts. Deflate adds a little to incompressible data, and each
    /// ZIP entry adds a header, so the allowance is 1% plus 16 MiB on top of the uncompressed limit.
    /// </summary>
    public long MaxArchiveBytes => ChainMaxUncompressedBytes + ChainMaxUncompressedBytes / 100 + 16L * 1024 * 1024;

    public static SizeLimits From(IConfiguration configuration)
    {
        var payload = configuration.GetValue<long?>("Payload:MaxBytes") ?? DefaultPayloadMaxBytes;
        if (payload < 1 || payload > Block.MaxPayloadBytes)
        {
            throw new InvalidOperationException(
                $"Payload:MaxBytes must be between 1 and {Block.MaxPayloadBytes}, got {payload}.");
        }

        var chain = configuration.GetValue<long?>("Chain:MaxUncompressedBytes") ?? DefaultChainMaxUncompressedBytes;
        if (chain < payload)
        {
            throw new InvalidOperationException(
                $"Chain:MaxUncompressedBytes ({chain}) must be at least Payload:MaxBytes ({payload}).");
        }

        return new SizeLimits(payload, chain);
    }

    /// <summary>A human-readable size, for example "1 GiB" or "512 MiB".</summary>
    public static string Describe(long bytes) => bytes switch
    {
        >= 1024L * 1024 * 1024 when bytes % (1024L * 1024 * 1024) == 0 => $"{bytes / (1024L * 1024 * 1024)} GiB",
        >= 1024L * 1024 when bytes % (1024L * 1024) == 0 => $"{bytes / (1024L * 1024)} MiB",
        >= 1024L when bytes % 1024 == 0 => $"{bytes / 1024} KiB",
        _ => $"{bytes} bytes",
    };
}
