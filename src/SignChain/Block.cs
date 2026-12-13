using System.Security.Cryptography;
using System.Text;

namespace SignChain;

/// <summary>A signature by one member over a block's content.</summary>
/// <param name="Fingerprint">The signer's <see cref="Member.Fingerprint"/>.</param>
/// <param name="Signature">Base64-encoded ECDSA signature.</param>
public sealed record BlockSignature(string Fingerprint, string Signature);

/// <summary>Data blocks carry application payloads. Policy blocks carry a new <see cref="SigningPolicy"/>.</summary>
public enum BlockKind
{
    Data,
    Policy,
}

/// <summary>
/// A block of the chain. Its hash covers index, previous hash, kind, timestamp and payload.
/// Signatures are collected over that content and are not part of the hash. Neither is the RFC 3161
/// timestamp token, which is issued over the hash.
/// </summary>
public sealed class Block
{
    public const string FormatHeader = "SIGNCHAIN-BLOCK 2";
    public const string GenesisPreviousHash = "0000000000000000000000000000000000000000000000000000000000000000";

    /// <summary>Largest payload a block may carry, in bytes.</summary>
    public const int MaxPayloadBytes = 1024 * 1024;

    /// <summary>Largest textual block a parser accepts, in characters. Covers the payload in Base64 and the signatures.</summary>
    public const int MaxTextLength = 4 * 1024 * 1024;

    private readonly List<BlockSignature> _signatures = new();

    private Block(long index, string previousHash, DateTimeOffset timestamp, byte[] payload, BlockKind kind)
    {
        Index = index;
        PreviousHash = previousHash;
        Timestamp = timestamp.ToUniversalTime();
        Payload = (byte[])payload.Clone();
        Kind = kind;
    }

    public long Index { get; }

    /// <summary>Hash of the previous block, or <see cref="GenesisPreviousHash"/> for the first one.</summary>
    public string PreviousHash { get; }

    public BlockKind Kind { get; }

    public DateTimeOffset Timestamp { get; }

    /// <summary>The block's content, as raw bytes.</summary>
    public byte[] Payload { get; }

    public IReadOnlyList<BlockSignature> Signatures => _signatures.AsReadOnly();

    /// <summary>The hash recorded in the block file, if the block was parsed from text.</summary>
    internal string? RecordedHash { get; private set; }

    private byte[]? _timestampToken;

    /// <summary>
    /// The DER-encoded RFC 3161 token over this block's hash, or null if the block is not timestamped yet.
    /// The token is not part of the hash, and signatures do not cover it.
    /// </summary>
    public byte[]? TimestampToken => _timestampToken is null ? null : (byte[])_timestampToken.Clone();

    /// <summary>Lower-case hex SHA-256 over the canonical content.</summary>
    public string Hash => Convert.ToHexString(SHA256.HashData(SigningBytes)).ToLowerInvariant();

    /// <summary>
    /// Obtains an RFC 3161 timestamp over this block's hash from <paramref name="authority"/> and attaches it.
    /// The token is checked before it is attached. Signatures stay valid, because the token is not signed content.
    /// </summary>
    public async Task StampAsync(ITimestampAuthority authority, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authority);

        var digest = SHA256.HashData(SigningBytes);
        var token = await authority.TimestampAsync(digest, cancellationToken);
        var problem = TimestampVerifier.Verify(token, digest);
        if (problem is not null)
        {
            throw new SignChainException($"Timestamp authority returned an invalid token: {problem}.");
        }
        _timestampToken = (byte[])token.Clone();
    }

    /// <summary>A copy with the same content, signatures excluded, and the same timestamp token.</summary>
    internal Block CopyContent()
    {
        var copy = new Block(Index, PreviousHash, Timestamp, Payload, Kind) { _timestampToken = _timestampToken };
        return copy;
    }

    public static Block Create(long index, string previousHash, DateTimeOffset timestamp, byte[] payload,
        BlockKind kind = BlockKind.Data)
    {
        ArgumentException.ThrowIfNullOrEmpty(previousHash);
        ArgumentNullException.ThrowIfNull(payload);
        if (index < 0)
        {
            throw new SignChainException("Block index cannot be negative.");
        }
        if (payload.Length > MaxPayloadBytes)
        {
            throw new SignChainException($"Payload is {payload.Length} bytes; a block may carry at most {MaxPayloadBytes}.");
        }
        return new Block(index, previousHash, timestamp, payload, kind);
    }

    /// <summary>Creates an unsigned data block with a UTF-8 text payload, timestamped now.</summary>
    public static Block Create(long index, string previousHash, string payloadText) =>
        Create(index, previousHash, DateTimeOffset.UtcNow, Encoding.UTF8.GetBytes(payloadText));

    /// <summary>Creates an unsigned policy block that replaces the policy with <paramref name="policy"/>.</summary>
    public static Block CreatePolicyChange(long index, string previousHash, SigningPolicy policy,
        DateTimeOffset? timestamp = null) =>
        Create(index, previousHash, timestamp ?? DateTimeOffset.UtcNow,
            Encoding.UTF8.GetBytes(PolicyPayload.Encode(policy, null)), BlockKind.Policy);

    /// <summary>Adds this key's signature over the block's content.</summary>
    public void Sign(SigningKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        var fingerprint = key.Member.Fingerprint;
        if (_signatures.Any(s => s.Fingerprint == fingerprint))
        {
            throw new SignChainException($"Member {fingerprint} has already signed this block.");
        }

        _signatures.Add(new BlockSignature(fingerprint, key.SignBase64(SigningBytes)));
    }

    internal void AddSignature(BlockSignature signature) => _signatures.Add(signature);

    /// <summary>The exact bytes that members sign.</summary>
    internal byte[] SigningBytes => Encoding.UTF8.GetBytes(CanonicalContent);

    private string CanonicalContent =>
        string.Join(TextFormat.Newline,
            FormatHeader,
            $"index: {Index}",
            $"previous: {PreviousHash}",
            $"kind: {KindText(Kind)}",
            $"timestamp: {TextFormat.FormatTimestamp(Timestamp)}",
            $"payload: {Convert.ToBase64String(Payload)}");

    /// <summary>Serializes the block to its textual file format.</summary>
    public string ToText()
    {
        var sb = new StringBuilder(CanonicalContent);
        sb.Append(TextFormat.Newline).Append("hash: ").Append(Hash);
        if (_timestampToken is not null)
        {
            sb.Append(TextFormat.Newline).Append("rfc3161: ").Append(Convert.ToBase64String(_timestampToken));
        }
        foreach (var signature in _signatures)
        {
            sb.Append(TextFormat.Newline)
              .Append("signature: ").Append(signature.Fingerprint).Append(' ').Append(signature.Signature);
        }
        return sb.Append(TextFormat.Newline).ToString();
    }

    /// <summary>Parses a block from its textual file format. Hashes and signatures are checked by validation, not here.</summary>
    public static Block Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaxTextLength)
        {
            throw new SignChainException($"Block text is {text.Length} characters; the limit is {MaxTextLength}.");
        }

        var lines = TextFormat.Lines(text).ToList();
        if (lines.Count == 0 || lines[0] != FormatHeader)
        {
            throw new SignChainException($"Block file must start with '{FormatHeader}'.");
        }

        string? index = null, previous = null, kind = null, timestamp = null, payload = null, hash = null;
        string? tokenText = null;
        var signatures = new List<BlockSignature>();

        foreach (var line in lines.Skip(1))
        {
            var (key, value) = TextFormat.SplitKeyValue(line);
            switch (key)
            {
                case "index": Once(ref index, key, value); break;
                case "previous": Once(ref previous, key, value); break;
                case "kind": Once(ref kind, key, value); break;
                case "timestamp": Once(ref timestamp, key, value); break;
                case "payload": Once(ref payload, key, value); break;
                case "hash": Once(ref hash, key, value); break;
                case "rfc3161": Once(ref tokenText, key, value); break;
                case "signature":
                    var parts = value.Split(' ', 2);
                    if (parts.Length != 2)
                    {
                        throw new SignChainException($"Malformed signature line '{line}'.");
                    }
                    signatures.Add(new BlockSignature(parts[0], parts[1]));
                    break;
                default:
                    throw new SignChainException($"Unknown block field '{key}'.");
            }
        }

        if (index is null || previous is null || kind is null || timestamp is null || payload is null)
        {
            throw new SignChainException("Block file is missing index, previous, kind, timestamp or payload.");
        }

        if (!long.TryParse(index, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var blockIndex))
        {
            throw new SignChainException($"Invalid block index '{index}'.");
        }

        byte[] payloadBytes;
        try
        {
            payloadBytes = Convert.FromBase64String(payload);
        }
        catch (FormatException ex)
        {
            throw new SignChainException("Block payload is not valid Base64.", ex);
        }

        if (!IsHash(previous))
        {
            throw new SignChainException("Block previous hash must be 64 lower-case hex characters.");
        }

        Block block;
        try
        {
            block = Create(blockIndex, previous, TextFormat.ParseTimestamp(timestamp), payloadBytes, ParseKind(kind));
        }
        catch (ArgumentException ex)
        {
            throw new SignChainException("Block file has an invalid field.", ex);
        }
        block.RecordedHash = hash;
        if (tokenText is not null)
        {
            try
            {
                block._timestampToken = Convert.FromBase64String(tokenText);
            }
            catch (FormatException ex)
            {
                throw new SignChainException("Block timestamp is not valid Base64.", ex);
            }
        }
        foreach (var signature in signatures)
        {
            block.AddSignature(signature);
        }
        return block;
    }

    private static bool IsHash(string text) =>
        text.Length == 64 && text.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static string KindText(BlockKind kind) => kind == BlockKind.Policy ? "policy" : "data";

    private static BlockKind ParseKind(string text) => text switch
    {
        "data" => BlockKind.Data,
        "policy" => BlockKind.Policy,
        _ => throw new SignChainException($"Unknown block kind '{text}'."),
    };

    private static void Once(ref string? field, string key, string value)
    {
        if (field is not null)
        {
            throw new SignChainException($"Block field '{key}' appears more than once.");
        }
        field = value;
    }
}
