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
/// A block of the chain. Its hash covers index, previous hash, kind, timestamp, the payload's size and SHA-256
/// digest, and the optional file name. Signatures are collected over that content and are not part of the hash.
/// Neither is the RFC 3161 timestamp token, which is issued over the hash.
/// <para>
/// The payload itself is not in the block file. It is stored under its digest, as <c>payloads/&lt;digest&gt;.bin</c>,
/// so a stored archive never reveals the original file name. The file name is kept in the block and signed.
/// </para>
/// </summary>
public sealed class Block
{
    /// <summary>First line of every block file. This is the only block format supported.</summary>
    public const string FormatHeader = "SIGNCHAIN-BLOCK 1";

    public const string GenesisPreviousHash = "0000000000000000000000000000000000000000000000000000000000000000";

    /// <summary>Folder, inside a chain or archive, that holds payload files.</summary>
    public const string PayloadsDirectoryName = "payloads";

    /// <summary>Extension of payload files.</summary>
    public const string PayloadFileExtension = ".bin";

    /// <summary>Largest payload a block may carry, in bytes: 1 GiB.</summary>
    public const int MaxPayloadBytes = 1024 * 1024 * 1024;

    /// <summary>Longest file name a block may record.</summary>
    public const int MaxFileNameLength = 255;

    /// <summary>Largest block text a parser accepts, in characters.</summary>
    public const int MaxTextLength = 4 * 1024 * 1024;

    private readonly List<BlockSignature> _signatures = new();
    private readonly long _payloadSize;
    private byte[]? _payload;
    private byte[]? _timestampToken;

    private Block(long index, string previousHash, DateTimeOffset timestamp, BlockKind kind,
        byte[]? payload, long payloadSize, string payloadDigest, string? fileName)
    {
        Index = index;
        PreviousHash = previousHash;
        Timestamp = timestamp.ToUniversalTime();
        Kind = kind;
        _payload = payload;
        _payloadSize = payloadSize;
        PayloadDigest = payloadDigest;
        FileName = fileName;
    }

    public long Index { get; }

    /// <summary>Hash of the previous block, or <see cref="GenesisPreviousHash"/> for the first one.</summary>
    public string PreviousHash { get; }

    public BlockKind Kind { get; }

    public DateTimeOffset Timestamp { get; }

    /// <summary>
    /// The block's content, as raw bytes. Throws if the block was parsed from a file and its payload
    /// has not been attached yet (see <see cref="AttachPayload"/>).
    /// </summary>
    public byte[] Payload => _payload ?? throw new SignChainException($"The payload of block {Index} is not loaded.");

    /// <summary>True when the payload is loaded and <see cref="Payload"/> is available.</summary>
    public bool HasPayload => _payload is not null;

    /// <summary>The payload's length in bytes, as recorded in the block.</summary>
    public long PayloadSize => _payloadSize;

    /// <summary>Lower-case hex SHA-256 of the payload, as recorded in the block. It names the payload file.</summary>
    public string PayloadDigest { get; }

    /// <summary>The original name of the file this payload came from, or null for text payloads. Signed with the block.</summary>
    public string? FileName { get; }

    /// <summary>The file name the payload is stored under: <c>payloads/&lt;digest&gt;.bin</c>.</summary>
    public string PayloadFileName => PayloadFileNameFor(PayloadDigest);

    /// <summary>The hash recorded in the block file, if the block was parsed from text.</summary>
    internal string? RecordedHash { get; private set; }

    /// <summary>
    /// The DER-encoded RFC 3161 token over this block's hash, or null if the block is not timestamped yet.
    /// The token is not part of the hash, and signatures do not cover it.
    /// </summary>
    public byte[]? TimestampToken => _timestampToken is null ? null : (byte[])_timestampToken.Clone();

    public IReadOnlyList<BlockSignature> Signatures => _signatures.AsReadOnly();

    /// <summary>Lower-case hex SHA-256 over the canonical content.</summary>
    public string Hash => Convert.ToHexString(SHA256.HashData(SigningBytes)).ToLowerInvariant();

    /// <summary>The file name a payload with this digest is stored under.</summary>
    public static string PayloadFileNameFor(string digest) => digest + PayloadFileExtension;

    /// <summary>
    /// Checks a payload length against the limit. Exposed separately so callers and tests can check the limit
    /// without allocating a payload of that size.
    /// </summary>
    internal static void RequirePayloadSize(long length)
    {
        if (length < 0 || length > MaxPayloadBytes)
        {
            throw new SignChainException($"Payload is {length} bytes; a block may carry at most {MaxPayloadBytes}.");
        }
    }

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

    /// <summary>
    /// Attaches the payload of a block parsed from its file. The bytes must match the recorded size and digest.
    /// </summary>
    public void AttachPayload(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (_payload is not null)
        {
            throw new SignChainException($"The payload of block {Index} is already loaded.");
        }
        if (payload.LongLength != _payloadSize)
        {
            throw new SignChainException($"Payload is {payload.LongLength} bytes; block {Index} records {_payloadSize}.");
        }
        if (Digest(payload) != PayloadDigest)
        {
            throw new SignChainException($"Payload does not match the digest recorded in block {Index}.");
        }
        _payload = payload;
    }

    /// <summary>A copy with the same content, signatures excluded, and the same timestamp token.</summary>
    internal Block CopyContent()
    {
        var copy = new Block(Index, PreviousHash, Timestamp, Kind, _payload, _payloadSize, PayloadDigest, FileName)
        {
            _timestampToken = _timestampToken,
        };
        return copy;
    }

    /// <summary>
    /// Creates an unsigned data block, timestamped as given. The payload array is kept, not copied, so callers
    /// must not change it afterwards. <paramref name="fileName"/> is the original name of the payload file, if any.
    /// </summary>
    public static Block Create(long index, string previousHash, DateTimeOffset timestamp, byte[] payload,
        BlockKind kind = BlockKind.Data, string? fileName = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(previousHash);
        ArgumentNullException.ThrowIfNull(payload);
        if (index < 0)
        {
            throw new SignChainException("Block index cannot be negative.");
        }
        RequirePayloadSize(payload.Length);
        if (fileName is not null)
        {
            ValidateFileName(fileName);
        }
        return new Block(index, previousHash, timestamp, kind, payload, payload.Length, Digest(payload), fileName);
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

    private string CanonicalContent
    {
        get
        {
            var lines = new List<string>
            {
                FormatHeader,
                $"index: {Index}",
                $"previous: {PreviousHash}",
                $"kind: {KindText(Kind)}",
                $"timestamp: {TextFormat.FormatTimestamp(Timestamp)}",
                $"payload-size: {_payloadSize}",
                $"payload-sha256: {PayloadDigest}",
            };
            if (FileName is not null)
            {
                lines.Add($"file-name: {FileName}");
            }
            return string.Join(TextFormat.Newline, lines);
        }
    }

    /// <summary>Serializes the block to its textual file format. The payload itself is written separately.</summary>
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

    /// <summary>
    /// Parses a block from its textual file format. Hashes and signatures are checked by validation, not here.
    /// A current block's payload is not in the text: attach it with <see cref="AttachPayload"/>.
    /// </summary>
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

        string? index = null, previous = null, kind = null, timestamp = null;
        string? payloadSize = null, payloadDigest = null, fileName = null, hash = null, tokenText = null;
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
                case "payload-size": Once(ref payloadSize, key, value); break;
                case "payload-sha256": Once(ref payloadDigest, key, value); break;
                case "file-name": Once(ref fileName, key, value); break;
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

        if (index is null || previous is null || kind is null || timestamp is null
            || payloadSize is null || payloadDigest is null)
        {
            throw new SignChainException("Block file is missing index, previous, kind, timestamp, payload-size or payload-sha256.");
        }

        if (!long.TryParse(index, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var blockIndex))
        {
            throw new SignChainException($"Invalid block index '{index}'.");
        }

        if (!IsHash(previous))
        {
            throw new SignChainException("Block previous hash must be 64 lower-case hex characters.");
        }

        Block block;
        try
        {
            var when = TextFormat.ParseTimestamp(timestamp);
            var blockKind = ParseKind(kind);
            block = FromFields(blockIndex, previous, when, blockKind, payloadSize, payloadDigest, fileName);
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

    /// <summary>Checks a file name taken from a block or from the user: a plain name without path parts.</summary>
    public static string ValidateFileName(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name.Length > MaxFileNameLength || name != name.Trim() || name is "." or ".."
            || name.Any(c => c < ' ' || c is '/' or '\\'))
        {
            throw new SignChainException($"'{name}' is not a usable file name.");
        }
        return name;
    }

    private static Block FromFields(long index, string previous, DateTimeOffset timestamp, BlockKind kind,
        string payloadSize, string payloadDigest, string? fileName)
    {
        if (!long.TryParse(payloadSize, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var size))
        {
            throw new SignChainException($"Invalid payload size '{payloadSize}'.");
        }
        RequirePayloadSize(size);
        if (!IsHash(payloadDigest))
        {
            throw new SignChainException("Payload digest must be 64 lower-case hex characters.");
        }
        if (fileName is not null)
        {
            ValidateFileName(fileName);
        }
        return new Block(index, previous, timestamp, kind, null, size, payloadDigest, fileName);
    }

    private static string Digest(byte[] payload) =>
        Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();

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
