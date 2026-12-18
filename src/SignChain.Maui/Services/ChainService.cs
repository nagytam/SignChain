using System.Text;
using SignChain;

namespace SignChain.Maui.Services;

/// <summary>
/// Creates, opens, extends, changes, archives and verifies SignChain chains on disk. It offers the same
/// operations as the command-line tool and the browser app, and uses the same file formats. It has no UI
/// types, so it runs (and is tested) on every target.
/// </summary>
/// <remarks>
/// Key files are the library's <see cref="KeyFile"/> format: <c>&lt;fingerprint&gt;.signkey</c>, created with
/// owner-only permissions on Linux and macOS. Keep the keys folder out of any shared location.
/// </remarks>
public sealed class ChainService
{
    /// <summary>Extension of a member key file.</summary>
    public const string KeyFileExtension = KeyFile.FileExtension;

    /// <summary>Extension of an archive of a whole chain folder.</summary>
    public const string ArchiveExtension = SignChainArchive.FileExtension;

    /// <summary>Longest payload preview shown in the block list.</summary>
    public const int PreviewLength = 80;

    /// <summary>Environment variable that names the time-stamping service, as in the command-line tool.</summary>
    public const string TimestampAuthorityVariable = "SIGNCHAIN_TSA";

    /// <summary>Used when the remote authority is unavailable. One instance per process keeps one local key.</summary>
    private static readonly LocalTimestampAuthority LocalFallback = new();

    private readonly ITimestampAuthority _authority;

    /// <param name="authority">
    /// The time-stamping authority. Defaults to <see cref="DefaultAuthority"/>, so a chain can be created offline.
    /// </param>
    public ChainService(ITimestampAuthority? authority = null)
    {
        _authority = authority ?? DefaultAuthority();
    }

    /// <summary>
    /// The authority named by <c>SIGNCHAIN_TSA</c>, else FreeTSA. The local time-stamping service is used when
    /// the remote one is unavailable, the same as in the command-line tool.
    /// </summary>
    public static ITimestampAuthority DefaultAuthority()
    {
        var text = Environment.GetEnvironmentVariable(TimestampAuthorityVariable);
        var remote = string.IsNullOrWhiteSpace(text)
            ? Rfc3161TimestampAuthority.FreeTsa
            : new Rfc3161TimestampAuthority(Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri)
                ? uri
                : throw new InvalidOperationException($"{TimestampAuthorityVariable} is not a URL: '{text}'."));
        return new FallbackTimestampAuthority(remote, LocalFallback);
    }

    /// <summary>Creates a chain: generates M member keys, writes them, and writes the stamped genesis block.</summary>
    public async Task<ChainSnapshot> CreateChainAsync(NewChainOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (Directory.Exists(options.ChainDirectory) || File.Exists(options.ChainDirectory))
        {
            throw new InvalidOperationException($"The chain folder already exists: {options.ChainDirectory}");
        }

        var keys = Enumerable.Range(0, options.Members)
            .Select(_ => SigningKey.Generate(options.Algorithm))
            .ToArray();
        try
        {
            // The default policy allows quantum-safe algorithms only; the chosen key algorithm is added explicitly.
            var algorithms = SignatureAlgorithms.QuantumSafe.Append(options.Algorithm).Distinct().ToArray();
            var policy = new SigningPolicy(options.Threshold, options.PolicyThreshold, keys.Select(k => k.Member), algorithms);

            var genesis = Chain.CreateGenesis(policy, options.Rules ?? ChainRules.Default, keys.Take(options.PolicyThreshold));
            await genesis.StampAsync(_authority, cancellationToken);
            var result = Chain.VerifyGenesis(genesis);
            if (!result.IsValid)
            {
                throw new InvalidOperationException($"Genesis is not valid: {string.Join("; ", result.Errors)}");
            }

            // Keys are written before the chain, so a chain on disk always has its keys beside it.
            SaveKeys(keys, options.KeysDirectory);
            return Snapshot(Chain.Create(options.ChainDirectory, genesis));
        }
        finally
        {
            foreach (var key in keys)
            {
                key.Dispose();
            }
        }
    }

    /// <summary>Opens a chain and returns its blocks. A genesis hash, if given, must match the chain's first block.</summary>
    public ChainSnapshot OpenChain(string chainDirectory, string? genesisHash = null) =>
        Snapshot(Chain.Open(chainDirectory, PinnedHash(genesisHash)));

    /// <summary>
    /// Unpacks a <c>.signchain</c> archive into a new chain folder and opens it. Nothing is left behind when the
    /// archive is not a valid chain.
    /// </summary>
    public ChainSnapshot ImportArchive(string archivePath, string chainDirectory, string? genesisHash = null)
    {
        if (!File.Exists(archivePath))
        {
            throw new InvalidOperationException($"File not found: '{archivePath}'.");
        }

        var existed = Directory.Exists(chainDirectory);
        try
        {
            SignChainArchive.Unpack(archivePath, chainDirectory);
            return Snapshot(Chain.Open(chainDirectory, PinnedHash(genesisHash)));
        }
        catch
        {
            if (!existed && Directory.Exists(chainDirectory))
            {
                Directory.Delete(chainDirectory, recursive: true);
            }
            throw;
        }
    }

    /// <summary>Packs the chain folder into a new <c>.signchain</c> archive. An existing archive is never overwritten.</summary>
    public void ExportArchive(string chainDirectory, string archivePath) =>
        SignChainArchive.Pack(chainDirectory, archivePath);

    /// <summary>The block file text of one block, as the command-line tool prints it.</summary>
    public string BlockText(string chainDirectory, long index) =>
        (Chain.Open(chainDirectory).GetBlock(index)
         ?? throw new InvalidOperationException($"There is no block at index {index}.")).ToText();

    /// <summary>
    /// Appends a data block with text as its payload. It is signed by the first N policy members whose keys
    /// are in <paramref name="keysDirectory"/>, then stamped.
    /// </summary>
    public Task<ChainSnapshot> AppendTextAsync(
        string chainDirectory,
        string keysDirectory,
        string text,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Enter the text to record.");
        }

        return AppendPayloadAsync(chainDirectory, keysDirectory, Encoding.UTF8.GetBytes(text), null, cancellationToken);
    }

    /// <summary>
    /// Appends a data block whose payload is the bytes of a file. The block keeps the file's name, and the
    /// payload is stored under its digest, as with the command-line tool's <c>--payload-file</c>.
    /// </summary>
    public Task<ChainSnapshot> AppendFileAsync(
        string chainDirectory,
        string keysDirectory,
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
        {
            throw new InvalidOperationException($"File not found: '{filePath}'.");
        }

        return AppendPayloadAsync(chainDirectory, keysDirectory, File.ReadAllBytes(filePath),
            Path.GetFileName(filePath), cancellationToken);
    }

    /// <summary>
    /// Creates a policy block with the changes in <paramref name="options"/>. It is signed by P members of the
    /// policy in effect before it, and the keys of any generated members are saved in the keys folder first.
    /// </summary>
    public async Task<ChainSnapshot> PolicyChangeAsync(
        string chainDirectory,
        string keysDirectory,
        PolicyChangeOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var chain = Chain.Open(chainDirectory);
        var current = chain.Policy;

        var removed = options.RemoveFingerprints
            .Select(PinnedHash)
            .Where(f => f is not null)
            .Select(f => f!)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var fingerprint in removed)
        {
            if (current.FindMember(fingerprint) is null)
            {
                throw new InvalidOperationException($"{fingerprint} is not a member of the current policy.");
            }
        }

        var added = options.AddMemberLines
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(KeyFile.ParseMemberLine)
            .ToList();
        var generated = Enumerable.Range(0, options.GenerateCount)
            .Select(_ => SigningKey.Generate(options.GenerateAlgorithm))
            .ToList();
        var signers = LoadSigners(keysDirectory, current).ToList();
        try
        {
            var members = current.Members
                .Where(m => !removed.Contains(m.Fingerprint))
                .Concat(added)
                .Concat(generated.Select(k => k.Member))
                .ToList();
            // The new policy keeps the algorithms the chain allows, and allows any new member's algorithm too.
            var algorithms = current.AllowedAlgorithms.Concat(members.Select(m => m.Algorithm)).Distinct().ToList();
            var policy = new SigningPolicy(options.Threshold, options.PolicyThreshold, members, algorithms);

            EnsureSigners(signers.Count, current.PolicyThreshold, keysDirectory);
            SaveKeys(generated, keysDirectory);

            var block = Block.CreatePolicyChange(chain.NextIndex, chain.TipHash, policy);
            foreach (var key in signers.Take(current.PolicyThreshold))
            {
                block.Sign(key);
            }
            await block.StampAsync(_authority, cancellationToken);
            chain.Append(block);
            return Snapshot(chain);
        }
        finally
        {
            foreach (var key in signers.Concat(generated))
            {
                key.Dispose();
            }
        }
    }

    /// <summary>Gives every block without a timestamp one from the authority. Returns how many were stamped.</summary>
    public Task<int> AddMissingTimestampsAsync(string chainDirectory, CancellationToken cancellationToken = default) =>
        Chain.AddMissingTimestampsAsync(chainDirectory, _authority, cancellationToken);

    /// <summary>Checks the chain's hashes, policy and signatures. An empty result means the chain is valid.</summary>
    public IReadOnlyList<string> Verify(string chainDirectory, string? genesisHash = null) =>
        Chain.Open(chainDirectory, PinnedHash(genesisHash)).Validate().Errors;

    private async Task<ChainSnapshot> AppendPayloadAsync(
        string chainDirectory,
        string keysDirectory,
        byte[] payload,
        string? fileName,
        CancellationToken cancellationToken)
    {
        var chain = Chain.Open(chainDirectory);
        var signers = LoadSigners(keysDirectory, chain.Policy).ToList();
        try
        {
            EnsureSigners(signers.Count, chain.Policy.Threshold, keysDirectory);

            var block = Block.Create(chain.NextIndex, chain.TipHash, DateTimeOffset.UtcNow, payload, BlockKind.Data, fileName);
            foreach (var key in signers.Take(chain.Policy.Threshold))
            {
                block.Sign(key);
            }

            await block.StampAsync(_authority, cancellationToken);
            chain.Append(block);
            return Snapshot(chain);
        }
        finally
        {
            foreach (var key in signers)
            {
                key.Dispose();
            }
        }
    }

    private static ChainSnapshot Snapshot(Chain chain)
    {
        var policy = chain.Policy;
        var rules = chain.Rules;
        var blocks = chain.Blocks
            .Select(block => new BlockView(
                block.Index,
                block.Kind.ToString().ToLowerInvariant(),
                block.Timestamp.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
                Preview(chain, block),
                block.Signatures.Count,
                block.Hash))
            .ToArray();
        var algorithms = policy.AllowedAlgorithms
            .Select(SignatureAlgorithms.ToName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        var roster = policy.Members
            .Select(m => new MemberView(m.Fingerprint, SignatureAlgorithms.ToName(m.Algorithm)))
            .ToArray();
        var ruleText = $"members {rules.MinMembers}-{rules.MaxMembers}, min threshold {rules.MinThreshold}, " +
                       $"max changes per policy block {rules.MaxChangesPerPolicyBlock}";

        return new ChainSnapshot(chain.Directory, policy.TotalMembers, policy.Threshold, policy.PolicyThreshold, blocks,
            chain.GenesisHash, chain.TipHash, ruleText, algorithms, roster);
    }

    private static string Preview(Chain chain, Block block)
    {
        if (block.Kind == BlockKind.Policy)
        {
            return block.Index == 0 ? "genesis" : "policy change";
        }

        if (block.FileName is { } name)
        {
            return $"file: {name} ({block.PayloadSize} bytes)";
        }

        if (!block.HasPayload)
        {
            var path = Chain.PayloadFilePath(chain.Directory, block.PayloadDigest);
            if (!File.Exists(path))
            {
                return "(payload missing)";
            }

            block.AttachPayload(File.ReadAllBytes(path));
        }

        var text = Encoding.UTF8.GetString(block.Payload);
        return text.Length <= PreviewLength ? text : text[..PreviewLength] + "…";
    }

    private static void SaveKeys(IEnumerable<SigningKey> keys, string keysDirectory)
    {
        Directory.CreateDirectory(keysDirectory);
        foreach (var key in keys)
        {
            var path = Path.Combine(keysDirectory, KeyFile.FileName(key));
            var options = new FileStreamOptions
            {
                // Owner-only from the moment the file exists, so a private key is never readable by others.
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
            };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using var stream = new FileStream(path, options);
            using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.Write(KeyFile.Format(key));
        }
    }

    /// <summary>
    /// Loads the keys in the folder that belong to members of the policy. Files that are not key files are
    /// skipped, so keys made by the command-line tool can be used as they are. The caller disposes them.
    /// </summary>
    private static IEnumerable<SigningKey> LoadSigners(string keysDirectory, SigningPolicy policy)
    {
        if (!Directory.Exists(keysDirectory))
        {
            yield break;
        }

        var files = Directory.EnumerateFiles(keysDirectory)
            .Where(f => Path.GetExtension(f) is ".signkey" or ".key")
            .Order(StringComparer.Ordinal);
        foreach (var file in files)
        {
            SigningKey key;
            try
            {
                key = KeyFile.Parse(File.ReadAllText(file));
            }
            catch (SignChainException)
            {
                continue;
            }

            if (policy.FindMember(key.Member.Fingerprint) is null)
            {
                key.Dispose();
                continue;
            }

            yield return key;
        }
    }

    private static void EnsureSigners(int found, int required, string keysDirectory)
    {
        if (found < required)
        {
            throw new InvalidOperationException(
                $"Found {found} signing keys for this chain in {keysDirectory}; {required} are needed.");
        }
    }

    /// <summary>A genesis hash typed by the user, normalized; null when empty.</summary>
    private static string? PinnedHash(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim().ToLowerInvariant();
}
