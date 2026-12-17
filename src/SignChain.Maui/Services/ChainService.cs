using System.Text;
using SignChain;

namespace SignChain.Maui.Services;

/// <summary>
/// Creates, opens, extends and verifies SignChain chains on disk. It has no UI types, so it runs
/// (and is tested) on every target.
/// </summary>
/// <remarks>
/// Key files hold two lines: <c>algorithm: &lt;name&gt;</c> and the PKCS#8 private key in Base64.
/// They are created with owner-only permissions on Linux. Keep the keys folder out of any shared location.
/// </remarks>
public sealed class ChainService
{
    /// <summary>Extension of a member key file.</summary>
    public const string KeyFileExtension = ".key";

    /// <summary>Longest payload preview shown in the block list.</summary>
    public const int PreviewLength = 80;

    private const string AlgorithmPrefix = "algorithm: ";
    private readonly ITimestampAuthority _authority;

    /// <param name="authority">
    /// The time-stamping authority. Defaults to FreeTSA with the local service as fallback, so a chain
    /// can be created offline.
    /// </param>
    public ChainService(ITimestampAuthority? authority = null)
    {
        _authority = authority
            ?? new FallbackTimestampAuthority(Rfc3161TimestampAuthority.FreeTsa, new LocalTimestampAuthority());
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

            // Keys are written before the chain, so a chain on disk always has its keys beside it.
            SaveKeys(keys, options.KeysDirectory);

            var genesis = Chain.CreateGenesis(policy, ChainRules.Default, keys.Take(options.PolicyThreshold));
            await genesis.StampAsync(_authority, cancellationToken);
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

    /// <summary>Opens a chain and returns its blocks.</summary>
    public ChainSnapshot OpenChain(string chainDirectory) => Snapshot(Chain.Open(chainDirectory));

    /// <summary>
    /// Appends a data block with text as its payload. It is signed by the first N policy members whose keys
    /// are in <paramref name="keysDirectory"/>, then stamped.
    /// </summary>
    public async Task<ChainSnapshot> AppendTextAsync(
        string chainDirectory,
        string keysDirectory,
        string text,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Enter the text to record.");
        }

        var chain = Chain.Open(chainDirectory);
        var signers = LoadSigners(keysDirectory, chain.Policy).ToList();
        try
        {
            if (signers.Count < chain.Policy.Threshold)
            {
                throw new InvalidOperationException(
                    $"Found {signers.Count} signing keys for this chain in {keysDirectory}; {chain.Policy.Threshold} are needed.");
            }

            var block = Block.Create(chain.NextIndex, chain.TipHash, text);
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

    /// <summary>Checks the chain's hashes, policy and signatures. An empty result means the chain is valid.</summary>
    public IReadOnlyList<string> Verify(string chainDirectory) => Chain.Open(chainDirectory).Validate().Errors;

    private static ChainSnapshot Snapshot(Chain chain)
    {
        var blocks = chain.Blocks
            .Select(block => new BlockView(
                block.Index,
                block.Kind.ToString().ToLowerInvariant(),
                block.Timestamp.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
                Preview(chain, block),
                block.Signatures.Count))
            .ToArray();
        return new ChainSnapshot(chain.Directory, chain.Policy.TotalMembers, chain.Policy.Threshold, chain.Policy.PolicyThreshold, blocks);
    }

    private static string Preview(Chain chain, Block block)
    {
        if (block.Kind == BlockKind.Policy)
        {
            return "policy change";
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
            var path = Path.Combine(keysDirectory, key.Member.Fingerprint + KeyFileExtension);
            File.WriteAllText(path, $"{AlgorithmPrefix}{SignatureAlgorithms.ToName(key.Algorithm)}\n{key.ExportPrivateKey()}\n");
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }
    }

    /// <summary>Loads the keys in the folder that belong to members of the policy. The caller disposes them.</summary>
    private static IEnumerable<SigningKey> LoadSigners(string keysDirectory, SigningPolicy policy)
    {
        if (!Directory.Exists(keysDirectory))
        {
            yield break;
        }

        foreach (var file in Directory.EnumerateFiles(keysDirectory, "*" + KeyFileExtension).Order(StringComparer.Ordinal))
        {
            var lines = File.ReadAllLines(file);
            if (lines.Length < 2 || !lines[0].StartsWith(AlgorithmPrefix, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Not a SignChain key file: {file}");
            }

            var algorithm = SignatureAlgorithms.Parse(lines[0][AlgorithmPrefix.Length..].Trim());
            var key = SigningKey.Import(algorithm, lines[1].Trim());
            if (policy.FindMember(key.Member.Fingerprint) is null)
            {
                key.Dispose();
                continue;
            }

            yield return key;
        }
    }
}
