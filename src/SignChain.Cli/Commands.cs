using System.Globalization;
using Serilog;

namespace SignChain.Cli;

/// <summary>The command implementations. Each returns a process exit code.</summary>
internal static class Commands
{
    public const string Usage = """
        usage: signchain <command> [options]

        Keys
          algorithms                                 list signature algorithms (* = quantum safe)
          key new --algorithm <alg> --out <file> [--public <file>]
                                                     create a signing key (default ml-dsa-65)
          key public --key <file>                    print the member line of a signing key

        A key can also stay on a YubiKey: --key yubikey:<slot> (slot 9a, 9c, 9d, 9e or 82 to 95; the
        key must be ECDSA P-256 with a certificate, and the policy must allow ecdsa-p256). The PIV PIN
        is asked for once per command.

        Genesis
          genesis create --threshold N --policy-threshold P --member <pub-file>...
                         [--allow <alg>...] [--min-members n] [--max-members n]
                         [--min-threshold n] [--max-changes n]
                         --sign <key-file>... --out <block-file>

        Timestamps: every block carries an RFC 3161 timestamp from a time-stamping authority.
          --tsa <url> picks the authority (default: the SIGNCHAIN_TSA variable, else FreeTSA).
          If the authority is unavailable, a local time-stamping service is used instead.

        Chain (--dir is the chain folder; --genesis-hash pins the genesis block)
          chain init --dir <dir> --genesis <block-file>
          chain info --dir <dir> [--genesis-hash <hash>]
          chain verify --dir <dir> [--genesis-hash <hash>]
          chain show --dir <dir> --index <n>
          chain timestamp --dir <dir> [--tsa <url>]   stamp the blocks that have no timestamp yet

        Archives (a .signchain file is a ZIP archive of a whole chain or node folder)
          archive pack --dir <dir> --out <file.signchain>
          archive unpack --file <file.signchain> --dir <dir>

        Blocks
          block new --dir <dir> (--payload <text> | --payload-file <file>) --out <block-file>
          policy change --dir <dir> --threshold N --policy-threshold P --member <pub-file>...
                        [--allow <alg>...] --out <block-file>
          block sign --file <block-file> --key <key-file>
          block check --dir <dir> --file <block-file>
          block append --dir <dir> --file <block-file>
        """;

    public static int Run(Arguments args, TextWriter output)
    {
        if (args.Positional.Count == 0 || args.Positional[0] is "help" or "--help")
        {
            output.WriteLine(Usage);
            return 0;
        }

        var command = string.Join(' ', args.Positional.Take(2));
        return command switch
        {
            "algorithms" => Algorithms(output),
            "key new" => KeyNew(args, output),
            "key public" => KeyPublic(args, output),
            "genesis create" => GenesisCreate(args, output),
            "chain init" => ChainInit(args, output),
            "chain info" => ChainInfo(args, output),
            "chain verify" => ChainVerify(args, output),
            "chain show" => ChainShow(args, output),
            "chain timestamp" => ChainTimestamp(args, output),
            "archive pack" => ArchivePack(args, output),
            "archive unpack" => ArchiveUnpack(args, output),
            "block new" => BlockNew(args, output),
            "policy change" => PolicyChange(args, output),
            "block sign" => BlockSign(args, output),
            "block check" => BlockCheck(args, output),
            "block append" => BlockAppend(args, output),
            _ => throw new UsageException($"unknown command '{command}'"),
        };
    }

    private static int Algorithms(TextWriter output)
    {
        foreach (var algorithm in SignatureAlgorithms.All.OrderBy(SignatureAlgorithms.ToName, StringComparer.Ordinal))
        {
            var mark = SignatureAlgorithms.IsQuantumSafe(algorithm) ? "*" : " ";
            output.WriteLine($"{mark} {SignatureAlgorithms.ToName(algorithm)}");
        }
        output.WriteLine("(* = quantum safe; the default policy allows only these)");
        return 0;
    }

    private static int KeyNew(Arguments args, TextWriter output)
    {
        var algorithm = SignatureAlgorithms.Parse(args.Get("algorithm") ?? "ml-dsa-65");
        var path = args.Require("out");

        // Check every output before anything is written, so a refused path leaves no half-made key behind.
        var publicPath = args.Get("public");
        if (publicPath is not null && File.Exists(publicPath))
        {
            throw new SignChainException($"'{publicPath}' already exists; refusing to overwrite it.");
        }

        using var key = SigningKey.Generate(algorithm);
        KeyFiles.WriteSigningKey(path, key);

        var line = KeyFiles.MemberLine(key.Member);
        if (publicPath is not null)
        {
            KeyFiles.WriteNew(publicPath, line + "\n");
            output.WriteLine($"key written to {path}; member file written to {publicPath}");
        }
        else
        {
            output.WriteLine($"key written to {path}");
            output.WriteLine(line);
        }
        Log.Information("Created {Algorithm} key {Fingerprint} in {Path}", SignatureAlgorithms.ToName(algorithm), key.Member.Fingerprint, path);
        return 0;
    }

    private static int KeyPublic(Arguments args, TextWriter output)
    {
        using var key = KeyFiles.ReadSigningKey(args.Require("key"));
        output.WriteLine(KeyFiles.MemberLine(key.Member));
        return 0;
    }

    private static int GenesisCreate(Arguments args, TextWriter output)
    {
        var policy = BuildPolicy(args, allowedDefault: null);
        var rules = new ChainRules(
            OptionalInt(args, "min-members") ?? ChainRules.Default.MinMembers,
            OptionalInt(args, "max-members") ?? ChainRules.Default.MaxMembers,
            OptionalInt(args, "min-threshold") ?? ChainRules.Default.MinThreshold,
            OptionalInt(args, "max-changes") ?? ChainRules.Default.MaxChangesPerPolicyBlock);

        var path = args.Require("out");
        var signers = args.GetAll("sign").Select(KeyFiles.ReadSigningKey).ToList();
        try
        {
            var genesis = Stamp(Chain.CreateGenesis(policy, rules, signers), args);
            var result = Chain.VerifyGenesis(genesis);
            if (!result.IsValid)
            {
                throw new SignChainException($"Genesis is not valid: {string.Join("; ", result.Errors)}");
            }

            WriteBlock(path, genesis);
            output.WriteLine($"genesis written to {path}");
            output.WriteLine($"genesis hash: {genesis.Hash}");
            Log.Information("Created genesis block {Hash} with {Signers} signer(s), written to {Path}", genesis.Hash, signers.Count, path);
            return 0;
        }
        finally
        {
            foreach (var signer in signers)
            {
                signer.Dispose();
            }
        }
    }

    private static int ChainInit(Arguments args, TextWriter output)
    {
        var dir = args.Require("dir");
        var genesis = ReadBlock(args.Require("genesis"));
        var chain = Chain.Create(dir, genesis);
        output.WriteLine($"chain created in {dir}");
        Log.Information("Initialized chain in {Directory} from genesis {Hash}", dir, chain.GenesisHash);
        output.WriteLine($"genesis hash: {chain.GenesisHash}");
        return 0;
    }

    private static int ChainInfo(Arguments args, TextWriter output)
    {
        var chain = OpenChain(args);
        output.WriteLine($"blocks:        {chain.Blocks.Count}");
        output.WriteLine($"next index:    {chain.NextIndex}");
        output.WriteLine($"genesis hash:  {chain.GenesisHash}");
        output.WriteLine($"tip hash:      {chain.TipHash}");
        output.WriteLine($"threshold:     {chain.Policy.Threshold} (data blocks)");
        output.WriteLine($"policy threshold: {chain.Policy.PolicyThreshold} (policy blocks)");
        output.WriteLine($"algorithms:    {string.Join(' ', chain.Policy.AllowedAlgorithms.Select(SignatureAlgorithms.ToName).OrderBy(n => n, StringComparer.Ordinal))}");
        output.WriteLine($"rules:         members {chain.Rules.MinMembers}-{chain.Rules.MaxMembers}, " +
                         $"min threshold {chain.Rules.MinThreshold}, max changes per policy block {chain.Rules.MaxChangesPerPolicyBlock}");
        output.WriteLine("members:");
        foreach (var member in chain.Policy.Members)
        {
            output.WriteLine($"  {member.Fingerprint} {SignatureAlgorithms.ToName(member.Algorithm)}");
        }
        return 0;
    }

    private static int ChainVerify(Arguments args, TextWriter output)
    {
        var chain = OpenChain(args);
        var result = chain.Validate();
        if (!result.IsValid)
        {
            throw new SignChainException(string.Join(Environment.NewLine, result.Errors));
        }
        output.WriteLine($"chain is valid: {chain.Blocks.Count} blocks");
        return 0;
    }

    private static int ChainShow(Arguments args, TextWriter output)
    {
        var chain = OpenChain(args);
        var index = Int(args.Require("index"), "index");
        var block = chain.GetBlock(index)
                    ?? throw new SignChainException($"There is no block at index {index}.");
        output.Write(block.ToText());
        return 0;
    }

    private static int ChainTimestamp(Arguments args, TextWriter output)
    {
        var dir = args.Require("dir");
        var count = Chain.AddMissingTimestampsAsync(dir, Authority(args)).GetAwaiter().GetResult();
        output.WriteLine(count == 0
            ? "every block already has a timestamp"
            : $"added timestamps to {count} block(s) in {dir}");
        return 0;
    }

    private static int ArchivePack(Arguments args, TextWriter output)
    {
        var dir = args.Require("dir");
        var path = args.Require("out");
        SignChainArchive.Pack(dir, path);
        Log.Information("Packed chain folder {Directory} into archive {Path}", dir, path);
        output.WriteLine($"archive written to {path}");
        return 0;
    }

    private static int ArchiveUnpack(Arguments args, TextWriter output)
    {
        var path = args.Require("file");
        var dir = args.Require("dir");
        SignChainArchive.Unpack(path, dir);
        Log.Information("Unpacked archive {Path} into {Directory}", path, dir);
        output.WriteLine($"archive unpacked to {dir}; run 'chain verify' to check it");
        return 0;
    }

    private static int BlockNew(Arguments args, TextWriter output)
    {
        var chain = OpenChain(args);
        byte[] payload;
        string? fileName = null;
        if (args.Get("payload") is { } text)
        {
            payload = System.Text.Encoding.UTF8.GetBytes(text);
        }
        else if (args.Get("payload-file") is { } file)
        {
            payload = ReadPayloadFile(file);
            fileName = Path.GetFileName(file);
        }
        else
        {
            throw new UsageException("give --payload or --payload-file");
        }

        var block = Stamp(Block.Create(chain.NextIndex, chain.TipHash, DateTimeOffset.UtcNow, payload,
            BlockKind.Data, fileName), args);
        var path = args.Require("out");
        WriteBlock(path, block);
        output.WriteLine($"block {block.Index} written to {path}; sign it, then append it");
        return 0;
    }

    private static int PolicyChange(Arguments args, TextWriter output)
    {
        var chain = OpenChain(args);
        var policy = BuildPolicy(args, allowedDefault: chain.Policy.AllowedAlgorithms);
        var block = Stamp(Block.CreatePolicyChange(chain.NextIndex, chain.TipHash, policy), args);
        var path = args.Require("out");
        WriteBlock(path, block);
        output.WriteLine($"policy block {block.Index} written to {path}; it needs {chain.Policy.PolicyThreshold} signatures");
        return 0;
    }

    private static int BlockSign(Arguments args, TextWriter output)
    {
        var path = args.Require("file");
        var block = ReadBlock(path);
        using var key = KeyFiles.ReadSigningKey(args.Require("key"));
        block.Sign(key);
        File.WriteAllText(path, block.ToText());
        output.WriteLine($"signed by {key.Member.Fingerprint}; block now has {block.Signatures.Count} signature(s)");
        Log.Information("Block {Index} signed by {Fingerprint}; {Count} signature(s) now", block.Index, key.Member.Fingerprint, block.Signatures.Count);
        return 0;
    }

    private static int BlockCheck(Arguments args, TextWriter output)
    {
        var chain = OpenChain(args);
        var block = ReadBlock(args.Require("file"));
        var result = chain.VerifyPendingSignatures(block);
        if (!result.IsValid)
        {
            throw new SignChainException(string.Join(Environment.NewLine, result.Errors));
        }
        output.WriteLine($"signatures are sufficient: {block.Signatures.Count} signature(s)");
        return 0;
    }

    private static int BlockAppend(Arguments args, TextWriter output)
    {
        var chain = OpenChain(args);
        var block = ReadBlock(args.Require("file"));
        chain.Append(block);
        output.WriteLine($"appended block {block.Index}: {block.Hash}");
        Log.Information("Appended block {Index} with hash {Hash}", block.Index, block.Hash);
        return 0;
    }

    /// <summary>Builds the policy from --threshold, --policy-threshold, --member and --allow.</summary>
    private static SigningPolicy BuildPolicy(Arguments args, IReadOnlySet<SignatureAlgorithm>? allowedDefault)
    {
        var threshold = Int(args.Require("threshold"), "threshold");
        var policyThreshold = Int(args.Require("policy-threshold"), "policy-threshold");
        var members = args.GetAll("member").Select(KeyFiles.ReadMember).ToList();
        if (members.Count == 0)
        {
            throw new UsageException("give at least one --member");
        }

        var allowed = args.GetAll("allow").Select(SignatureAlgorithms.Parse).ToList();
        IEnumerable<SignatureAlgorithm>? allowedAlgorithms = allowed.Count > 0
            ? allowed
            : allowedDefault;
        return new SigningPolicy(threshold, policyThreshold, members, allowedAlgorithms);
    }

    /// <summary>The time-stamping authority from --tsa, else the SIGNCHAIN_TSA variable, else FreeTSA. A local service is used when it is unavailable.</summary>
    private static ITimestampAuthority Authority(Arguments args)
    {
        var text = args.Get("tsa")
                   ?? Environment.GetEnvironmentVariable("SIGNCHAIN_TSA")
                   ?? Rfc3161TimestampAuthority.FreeTsaUrl;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            throw new UsageException($"the timestamp authority '{text}' is not a URL");
        }
        return new FallbackTimestampAuthority(new Rfc3161TimestampAuthority(uri), LocalFallback);
    }

    /// <summary>Used when the remote authority is not available. One instance per process keeps one local key.</summary>
    private static readonly LocalTimestampAuthority LocalFallback = new();

    /// <summary>Attaches an RFC 3161 timestamp from the configured authority to the block.</summary>
    private static Block Stamp(Block block, Arguments args)
    {
        block.StampAsync(Authority(args)).GetAwaiter().GetResult();
        return block;
    }

    private static Chain OpenChain(Arguments args) => Chain.Open(args.Require("dir"), args.Get("genesis-hash"));

    private static Block ReadBlock(string path)
    {
        if (!File.Exists(path))
        {
            throw new SignChainException($"File not found: '{path}'.");
        }
        var block = Block.Parse(File.ReadAllText(path));
        // The payload sits in a payloads folder beside the block file, under its digest.
        var payloadFile = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,
            Block.PayloadsDirectoryName, block.PayloadFileName);
        if (!File.Exists(payloadFile))
        {
            throw new SignChainException($"Payload file '{payloadFile}' is missing.");
        }
        block.AttachPayload(File.ReadAllBytes(payloadFile));
        return block;
    }

    /// <summary>Writes a new block file, and its payload into the payloads folder beside it.</summary>
    private static void WriteBlock(string path, Block block)
    {
        WriteNew(path, block.ToText());
        var directory = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Block.PayloadsDirectoryName);
        Directory.CreateDirectory(directory);
        var payloadFile = Path.Combine(directory, block.PayloadFileName);
        if (!File.Exists(payloadFile))
        {
            File.WriteAllBytes(payloadFile, block.Payload);
        }
    }

    private static byte[] ReadPayloadFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new SignChainException($"File not found: '{path}'.");
        }
        return File.ReadAllBytes(path);
    }

    private static void WriteNew(string path, string text) => KeyFiles.WriteNew(path, text);

    private static int Int(string value, string name) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw new UsageException($"--{name} must be a whole number, got '{value}'");

    private static int? OptionalInt(Arguments args, string name) =>
        args.Get(name) is { } value ? Int(value, name) : null;
}
