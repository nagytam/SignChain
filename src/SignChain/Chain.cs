using System.Text;

namespace SignChain;

/// <summary>
/// A blockchain stored in a directory. <c>chain.txt</c> is the textual chain: a header and the
/// ordered block hashes. Each block is stored separately as <c>blocks/NNNNNNNN.block</c>.
/// The policy is not stored separately: it is the result of replaying the policy blocks from genesis.
/// </summary>
public sealed class Chain
{
    public const string FormatHeader = "SIGNCHAIN 2";
    public const string ChainFileName = "chain.txt";
    public const string BlocksDirectoryName = "blocks";
    public const string BlockFileExtension = ".block";

    private readonly List<Block> _blocks;
    private readonly List<string> _listedHashes;
    private ChainState _state;

    private Chain(string directory, ChainState state, List<Block> blocks, List<string> listedHashes)
    {
        Directory = directory;
        _state = state;
        _blocks = blocks;
        _listedHashes = listedHashes;
    }

    /// <summary>The folder holding <c>chain.txt</c> and the <c>blocks</c> folder.</summary>
    public string Directory { get; }

    /// <summary>The policy in effect for the next block.</summary>
    public SigningPolicy Policy => _state.Policy;

    /// <summary>The chain rules fixed at genesis.</summary>
    public ChainRules Rules => _state.Rules;

    internal ChainState State => _state;

    public IReadOnlyList<Block> Blocks => _blocks.AsReadOnly();

    /// <summary>Hash of the genesis block; nodes pin this to trust a chain.</summary>
    public string GenesisHash => _blocks[0].Hash;

    /// <summary>Hash of the last block, or the genesis previous-hash when the chain is empty.</summary>
    public string TipHash => _blocks.Count == 0 ? Block.GenesisPreviousHash : _blocks[^1].Hash;

    /// <summary>The index the next appended block must have.</summary>
    public long NextIndex => _blocks.Count;

    /// <summary>
    /// Builds the genesis policy block. It defines the initial policy and the chain rules, and it must be
    /// signed by at least P members of that policy. Every node must be started with the same genesis block.
    /// </summary>
    public static Block CreateGenesis(SigningPolicy policy, ChainRules rules, IEnumerable<SigningKey> signers,
        DateTimeOffset? timestamp = null)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(signers);

        var block = Block.Create(0, Block.GenesisPreviousHash, timestamp ?? DateTimeOffset.UtcNow,
            Encoding.UTF8.GetBytes(PolicyPayload.Encode(policy, rules)), BlockKind.Policy);
        foreach (var signer in signers)
        {
            block.Sign(signer);
        }
        return block;
    }

    /// <summary>Creates a new chain in <paramref name="directory"/> from a signed genesis block.</summary>
    public static Chain Create(string directory, Block genesis)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentNullException.ThrowIfNull(genesis);

        if (File.Exists(Path.Combine(directory, ChainFileName)))
        {
            throw new SignChainException($"A chain already exists in '{directory}'.");
        }

        var result = ChainValidator.ValidateBlock(genesis, 0, Block.GenesisPreviousHash, null, out var state);
        if (!result.IsValid || state is null)
        {
            throw new SignChainException($"Genesis block rejected: {string.Join("; ", result.Errors)}");
        }

        System.IO.Directory.CreateDirectory(Path.Combine(directory, BlocksDirectoryName));
        WriteBlockFile(directory, genesis);

        var chain = new Chain(directory, state, new List<Block> { genesis }, new List<string> { genesis.Hash });
        chain.WriteChainFile();
        return chain;
    }

    /// <summary>
    /// Opens an existing chain and replays it from genesis. Throws if any block is invalid.
    /// If <paramref name="expectedGenesisHash"/> is given, the genesis block must have that hash.
    /// </summary>
    public static Chain Open(string directory, string? expectedGenesisHash = null) =>
        OpenCore(directory, expectedGenesisHash, requireTimestamps: true);

    /// <summary>
    /// Replays an existing chain like <see cref="Open"/>, but accepts blocks without an RFC 3161 timestamp.
    /// Only <see cref="AddMissingTimestampsAsync"/> needs this, to bring an older chain up to date.
    /// </summary>
    private static Chain OpenCore(string directory, string? expectedGenesisHash, bool requireTimestamps)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);

        var chainFile = Path.Combine(directory, ChainFileName);
        if (!File.Exists(chainFile))
        {
            throw new SignChainException($"No {ChainFileName} found in '{directory}'.");
        }

        var lines = TextFormat.Lines(File.ReadAllText(chainFile)).ToList();
        if (lines.Count == 0 || lines[0] != FormatHeader)
        {
            throw new SignChainException($"Chain file must start with '{FormatHeader}'.");
        }

        var listedHashes = new List<string>();
        foreach (var line in lines.Skip(1))
        {
            var (key, value) = TextFormat.SplitKeyValue(line);
            if (key != "block")
            {
                throw new SignChainException($"Unknown chain field '{key}'.");
            }

            var parts = value.Split(' ', 2);
            if (parts.Length != 2 || parts[0] != listedHashes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
            {
                throw new SignChainException($"Malformed or out-of-order block line '{line}'.");
            }
            listedHashes.Add(parts[1]);
        }

        if (listedHashes.Count == 0)
        {
            throw new SignChainException("Chain has no genesis block.");
        }

        var blocks = new List<Block>();
        for (var i = 0; i < listedHashes.Count; i++)
        {
            var blockFile = BlockFilePath(directory, i);
            if (!File.Exists(blockFile))
            {
                throw new SignChainException($"Block file '{blockFile}' is missing.");
            }
            var block = Block.Parse(File.ReadAllText(blockFile));
            var payloadFile = PayloadFilePath(directory, block.PayloadDigest);
            if (!File.Exists(payloadFile))
            {
                throw new SignChainException($"Payload file '{payloadFile}' is missing.");
            }
            block.AttachPayload(File.ReadAllBytes(payloadFile));
            blocks.Add(block);
        }

        if (expectedGenesisHash is not null && blocks[0].Hash != expectedGenesisHash)
        {
            throw new SignChainException("Genesis block does not match the pinned genesis hash.");
        }

        var (state, errors) = Replay(blocks, listedHashes, requireTimestamps);
        if (errors.Count > 0 || state is null)
        {
            throw new SignChainException($"Chain is invalid: {string.Join("; ", errors)}");
        }

        return new Chain(directory, state, blocks, listedHashes);
    }

    /// <summary>
    /// Gives every block without an RFC 3161 timestamp one from <paramref name="authority"/>, rewriting the block
    /// files. Hashes and signatures do not change, so <c>chain.txt</c> stays as it is. The chain is validated
    /// in full afterwards. Returns the number of blocks stamped.
    /// </summary>
    public static async Task<int> AddMissingTimestampsAsync(string directory, ITimestampAuthority authority,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentNullException.ThrowIfNull(authority);

        var chain = OpenCore(directory, null, requireTimestamps: false);
        var stamped = 0;
        foreach (var block in chain._blocks.Where(b => b.TimestampToken is null))
        {
            await block.StampAsync(authority, cancellationToken);
            WriteBlockFile(directory, block);
            stamped++;
        }

        Open(directory);
        return stamped;
    }

    /// <summary>
    /// Appends a block. It must follow the tip, satisfy the chain rules and the policy in effect,
    /// and carry enough valid signatures. Otherwise nothing is written.
    /// </summary>
    public void Append(Block block)
    {
        ArgumentNullException.ThrowIfNull(block);

        var result = ChainValidator.ValidateBlock(block, NextIndex, TipHash, _state, out var next);
        if (!result.IsValid || next is null)
        {
            throw new SignChainException($"Block rejected: {string.Join("; ", result.Errors)}");
        }

        WriteBlockFile(Directory, block);

        _blocks.Add(block);
        _listedHashes.Add(block.Hash);
        _state = next;
        WriteChainFile();
    }

    /// <summary>Replays the whole chain from genesis and reports every problem found.</summary>
    public ValidationResult Validate()
    {
        var (_, errors) = Replay(_blocks, _listedHashes, requireTimestamps: true);
        return new ValidationResult(errors);
    }

    /// <summary>Returns the block with the given index, or null if there is none.</summary>
    public Block? GetBlock(long index) =>
        index >= 0 && index < _blocks.Count ? _blocks[(int)index] : null;

    /// <summary>
    /// Checks whether a single block carries at least N valid signatures from the given policy.
    /// Useful for collecting data-block signatures before the block is appended.
    /// </summary>
    public static ValidationResult VerifySignatures(Block block, SigningPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(policy);
        return ChainValidator.ValidateSignatures(block, policy, policy.Threshold);
    }

    /// <summary>Checks a genesis block on its own: it must define the policy and rules and be signed by P members.</summary>
    public static ValidationResult VerifyGenesis(Block genesis)
    {
        ArgumentNullException.ThrowIfNull(genesis);
        return ChainValidator.ValidateBlock(genesis, 0, Block.GenesisPreviousHash, null, out _);
    }

    /// <summary>
    /// Checks the signatures of a block that would be appended next, using the policy in effect and the
    /// threshold for its kind (N for data blocks, P for policy blocks).
    /// </summary>
    public ValidationResult VerifyPendingSignatures(Block block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return ChainValidator.ValidateSignatures(block, _state.Policy, ChainValidator.RequiredSignatures(block, _state));
    }

    /// <summary>Path of the file that stores the block with the given index.</summary>
    public static string BlockFilePath(string directory, long index) =>
        Path.Combine(directory, BlocksDirectoryName, $"{index:D8}{BlockFileExtension}");

    /// <summary>Path of the payload file with the given digest. Payloads are named by digest, never by their original name.</summary>
    public static string PayloadFilePath(string directory, string digest) =>
        Path.Combine(directory, Block.PayloadsDirectoryName, Block.PayloadFileNameFor(digest));

    private static (ChainState? State, List<string> Errors) Replay(IReadOnlyList<Block> blocks,
        IReadOnlyList<string> listedHashes, bool requireTimestamps)
    {
        var errors = new List<string>();
        ChainState? state = null;
        var previous = Block.GenesisPreviousHash;

        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            var result = ChainValidator.ValidateBlock(block, i, previous, state, out var next, requireTimestamps);
            errors.AddRange(result.Errors);

            if (listedHashes[i] != block.Hash)
            {
                errors.Add($"Block {i}: hash in {ChainFileName} does not match the block file.");
            }

            if (!result.IsValid || next is null)
            {
                break;
            }

            state = next;
            previous = block.Hash;
        }

        return (state, errors);
    }

    /// <summary>
    /// Writes a block file atomically. The block is listed in <c>chain.txt</c> only after this succeeds, so a file
    /// left over from a crash that is not listed is simply replaced: nothing committed depends on it.
    /// </summary>
    private static void WriteBlockFile(string directory, Block block)
    {
        // The payload is written first, so a block file never refers to a payload that is not there.
        WritePayloadFile(directory, block);

        var path = BlockFilePath(directory, block.Index);
        var tempFile = path + ".tmp";
        File.WriteAllText(tempFile, block.ToText(), new UTF8Encoding(false));
        File.Move(tempFile, path, overwrite: true);
    }

    /// <summary>Writes a payload under its digest. The name depends only on the content, so an existing file is kept.</summary>
    private static void WritePayloadFile(string directory, Block block)
    {
        var path = PayloadFilePath(directory, block.PayloadDigest);
        if (File.Exists(path))
        {
            return;
        }

        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tempFile = path + ".tmp";
        using (var stream = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(block.Payload);
            stream.Flush(flushToDisk: true);
        }
        File.Move(tempFile, path, overwrite: true);
    }

    private void WriteChainFile()
    {
        var sb = new StringBuilder();
        sb.Append(FormatHeader).Append(TextFormat.Newline);
        for (var i = 0; i < _listedHashes.Count; i++)
        {
            sb.Append("block: ").Append(i).Append(' ').Append(_listedHashes[i]).Append(TextFormat.Newline);
        }

        // Write to a temporary file and move it into place so a crash never leaves a half-written manifest.
        var chainFile = Path.Combine(Directory, ChainFileName);
        var tempFile = chainFile + ".tmp";
        using (var stream = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.Write(sb.ToString());
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }
        File.Move(tempFile, chainFile, overwrite: true);
    }
}
