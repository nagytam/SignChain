using System.IO.Compression;
using System.Text;

namespace SignChain.Web.Services;

/// <summary>One step of the demo: its title and the explanation shown beside it.</summary>
public sealed record DemoStep(string Title, string[] Paragraphs);

/// <summary>
/// Builds a small <c>.signchain</c> file one step at a time, with the same library code the app uses. Each step
/// does one part of the work, keeps its result for the next step, and returns a text artifact for the page to show.
/// Steps run in order; the page decides when to run them.
/// </summary>
public sealed class DemoWalkthrough : IDisposable
{
    /// <summary>Members in the demo chain (M).</summary>
    public const int MemberCount = 5;

    /// <summary>Signatures a data block needs (N).</summary>
    public const int Threshold = 3;

    /// <summary>Signatures a policy block needs (P). Greater than N, and a strict majority of M.</summary>
    public const int PolicyThreshold = 4;

    /// <summary>Members that sign the genesis block: P of the policy.</summary>
    public const int GenesisSigners = 4;

    /// <summary>The file name of the packed demo chain, as the download offers it.</summary>
    public const string ArchiveName = "demo-chain.signchain";

    /// <summary>The file name recorded in the data block. It is part of the signed content.</summary>
    public const string AgreementFileName = "agreement.txt";

    private const string AgreementText = "Dana agrees to pay Lee 10 euros by Friday.";
    private const string TamperedFileName = "agreement-final.txt";
    private const int LongValue = 100;

    private readonly ITimestampAuthority _timestamps;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "signchain-demo-" + Guid.NewGuid().ToString("N"));
    private readonly Func<Task<string>>[] _actions;
    private SigningKey[] _keys = [];
    private SigningPolicy? _policy;
    private Block? _genesis;
    private Block? _data;
    private Chain? _chain;
    private bool _disposed;

    public DemoWalkthrough(ITimestampAuthority timestamps)
    {
        _timestamps = timestamps;
        _actions =
        [
            Overview,
            CreateMembers,
            WritePolicy,
            SetRules,
            CreateGenesis,
            StampGenesis,
            CreateFolder,
            DraftDataBlock,
            SignDataBlock,
            StampAndAppend,
            ReadFiles,
            PackArchive,
            VerifyArchive,
            TamperCheck,
        ];
        Artifacts = new string[_actions.Length];
    }

    /// <summary>The steps, in order. Each has an entry in <see cref="Artifacts"/> once it has run.</summary>
    public static IReadOnlyList<DemoStep> Steps { get; } =
    [
        new("What a .signchain file holds",
        [
            "A .signchain file is one file that holds a whole SignChain chain: the list of its blocks, every block, and the payloads the blocks carry. It is a ZIP archive, so it can be copied, sent or stored like any other file, and anyone can open it to check that nothing in it has been changed.",
            "Inside the archive, a chain is a set of plain files. chain.txt lists the blocks in order. blocks/ holds one text file per block, and each block is signed. payloads/ holds the bytes each block carries, and every payload is named by its SHA-256 digest. A marker entry, signchain.txt, names the format version.",
            "The steps below build a small chain from nothing, using the library the app uses: five members, a policy, a genesis block, one data block, then packing and verification. Use Next to go one step at a time, or Play to let the demo run. Long values such as public keys and signatures are shortened on screen; the files themselves are complete.",
        ]),
        new("Create five members",
        [
            "A member is a signer. Each member holds a key pair. The private key stays with its owner and is used to sign. The public key can be shared, and anyone can use it to check a signature. Here, the five members' keys are generated in this browser with ML-DSA-65, the quantum-safe default of the library.",
            "A member is identified by the SHA-256 fingerprint of its public key, so a member is named by the key itself and cannot be renamed or impersonated by a different key. This demo keeps the private keys in memory only. They are never written to a file and never appear in the archive, which holds public data only.",
        ]),
        new("Write the policy",
        [
            "The policy says who may sign and how many signatures a block needs. The threshold N is the number of signatures a data block needs. The policy threshold P is the number a policy block needs, which is a change to the policy itself. Here N is 3 and P is 4, so a change to the rules needs more agreement than writing data.",
            "Both thresholds must be a strict majority of the member count M, which is 5 here: more than half, so at least 3. Two groups that are each a strict majority always share at least one member. That shared member can sign only one of two conflicting blocks, so a conflict cannot be fully approved by honest members. P must also be larger than N.",
        ]),
        new("Set the chain rules",
        [
            "The rules bound what the policy may ever become. They are fixed in the genesis block, and no later policy block can change them. They set the smallest and largest number of members, the lowest threshold a policy may use, and how many changes a single policy block may make.",
            "The default rules used here allow between 3 and 64 members, a threshold of at least 2, and one change per policy block. To use different rules, a new chain has to be created.",
        ]),
        new("Create the genesis block",
        [
            "Block 0, the genesis block, is a policy block. Its payload is the initial policy and the rules, written as text. It has no previous block, so its previous hash is 64 zeros. It must be signed by at least P members of the policy it defines. Here, members 1 to 4 sign it.",
            "Every copy of the chain starts from this block. Its hash identifies the chain. The app and the command-line tool pin it, so a copy that starts from a different genesis block is refused.",
        ]),
        new("Timestamp the genesis block",
        [
            "A timestamp token, defined by the RFC 3161 standard, is a statement from a time-stamping authority that the block's hash existed at a given time. The token is signed by the authority. It covers the block's hash, not the signatures, so it is added after signing without invalidating them.",
            "The app asks FreeTSA first. A web page cannot get FreeTSA's answer, because the service does not allow cross-origin requests, so the app falls back to its local service. That service uses this device's clock and a self-signed certificate, so the block is labelled \"This device\": no third party vouches for the time. The command-line tool, with network access, gets a token from the third-party service instead.",
        ]),
        new("Create the chain folder",
        [
            "Creating a chain writes the genesis block into a new folder. The folder gets blocks/00000000.block, the block's payload under payloads/, and chain.txt. chain.txt holds the header and the ordered hashes of the blocks, so the order of the chain is recorded in one place.",
            "The folder is the working copy. The .signchain file is made from it later, in one step.",
        ]),
        new("Draft a data block",
        [
            "A data block carries an application payload. Here the payload is a short agreement. The block records its index (1), the hash of the block before it (the tip of the chain), its kind (data), a UTC timestamp, the payload's size and SHA-256 digest, and the original file name.",
            "The file name is part of the signed content, so renaming a file inside a chain is detected. The payload is not written into the block file. It is stored under its digest, so the archive does not reveal the file name of a payload that has no name in the block.",
        ]),
        new("Collect signatures",
        [
            "Each signer signs the block's content with its private key. A data block needs N = 3 valid signatures from members of the policy in effect. Members 1, 2 and 3 sign here. Members 4 and 5 do not sign, which is allowed because 3 is enough.",
            "Signing does not change the hash. Signatures are not part of the hash, so the hash is the same before and after signing. A member can sign a given block only once.",
        ]),
        new("Timestamp and append the block",
        [
            "The block is timestamped over its hash, then appended. Appending checks the block again: its index and previous hash must follow the tip, its signatures must come from the policy and reach the threshold, and its timestamp must be valid. If any check fails, nothing is written.",
            "When the checks pass, the block file and its payload are written, and chain.txt gains one line. Earlier blocks are not touched.",
        ]),
        new("Read the files",
        [
            "A block file is plain text, so any text editor can show it. The fields are the content that was hashed. The hash line is the block's fingerprint. The rfc3161 line is the timestamp token, in Base64. Each signature line names a member's fingerprint and gives that member's signature.",
            "The payload file is named by the SHA-256 digest of its bytes. When the chain is opened, each payload must match the size and digest recorded in its block, so a changed payload is detected.",
        ]),
        new("Pack the folder into one file",
        [
            "Packing writes a ZIP archive. The first entry is the marker, signchain.txt, which holds SIGNCHAIN-ARCHIVE 1. The other entries are every file of the folder in name order, each deflate-compressed. Packing never overwrites an existing file, and it writes to a temporary file first, so a failure leaves no partial archive.",
            "Download the file below. The command-line tool can unpack it with: signchain archive unpack --file demo-chain.signchain --dir restored",
        ]),
        new("Unpack and verify",
        [
            "Unpacking checks every entry name before it writes anything. Each name must be a relative path inside the target folder, and no name may appear twice. The chain is then opened and replayed from genesis. The genesis hash is compared with the one this demo recorded, and each block is checked against the policy and its timestamp.",
            "Anyone who knows the genesis hash can run this check on a file they received, without trusting whoever sent it.",
        ]),
        new("Change the file and check again",
        [
            "The hash covers the file name, so a change to the name is a change to signed content. This step edits the file name recorded in block 1, in a copy of the chain, and opens the copy.",
            "The copy must be refused. Editing a block changes its hash, so the hash stored in chain.txt, the signatures and the timestamp no longer match the block. The original chain is still accepted.",
        ]),
    ];

    /// <summary>The text each step produced, or null for a step that has not run yet.</summary>
    public string?[] Artifacts { get; }

    /// <summary>How many steps have run. Steps always run in order.</summary>
    public int Completed { get; private set; }

    /// <summary>The packed <c>.signchain</c> file, once the pack step has run.</summary>
    public byte[]? ArchiveBytes { get; private set; }

    private string ChainDirectory => Path.Combine(_root, "chain");
    private string ArchivePath => Path.Combine(_root, ArchiveName);
    private string RestoredDirectory => Path.Combine(_root, "restored");
    private string TamperedDirectory => Path.Combine(_root, "tampered");

    /// <summary>Runs the next step and stores its artifact. Throws if the step fails; the step then stays pending.</summary>
    public async Task RunNextAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Completed >= _actions.Length)
        {
            return;
        }

        Artifacts[Completed] = await _actions[Completed]();
        Completed++;
    }

    private static Task<string> Overview() => Task.FromResult(
        """
        demo-chain.signchain          a ZIP archive
        ├── signchain.txt             marker: SIGNCHAIN-ARCHIVE 1
        ├── chain.txt                 header and ordered block hashes
        ├── blocks/
        │   ├── 00000000.block        genesis: the policy and rules
        │   └── 00000001.block        a data block
        └── payloads/
            └── <sha-256>.bin         payload bytes, named by digest
        """);

    private Task<string> CreateMembers()
    {
        _keys = Enumerable.Range(0, MemberCount).Select(_ => SigningKey.Generate()).ToArray();

        var sb = new StringBuilder();
        for (var i = 0; i < _keys.Length; i++)
        {
            var member = _keys[i].Member;
            sb.Append("M").Append(i + 1).Append("  ").AppendLine(SignatureAlgorithms.ToName(member.Algorithm));
            sb.Append("    fingerprint  ").AppendLine(member.Fingerprint);
            sb.Append("    public key   ").Append(Shorten(member.PublicKey, 40))
              .Append("  (").Append(member.PublicKey.Length).AppendLine(" characters)");
        }
        sb.AppendLine();
        sb.Append("Private keys are kept in memory only. They are not shown, saved or archived.");
        return Task.FromResult(sb.ToString());
    }

    private Task<string> WritePolicy()
    {
        var members = _keys.Select(k => k.Member).ToArray();
        _policy = new SigningPolicy(Threshold, PolicyThreshold, members);
        var m = members.Length;

        var algorithms = _policy.AllowedAlgorithms
            .Select(SignatureAlgorithms.ToName)
            .OrderBy(name => name, StringComparer.Ordinal);

        return Task.FromResult(Lines(
            $"Members (M)              {m}",
            $"Threshold (N)           {Threshold}   data blocks need {Threshold} signatures",
            $"Policy threshold (P)    {PolicyThreshold}   policy blocks need {PolicyThreshold} signatures",
            $"Allowed algorithms      {string.Join(", ", algorithms)}",
            "",
            "Checks",
            Check($"N is a strict majority of M      2N = {2 * Threshold} > M = {m}", 2 * Threshold > m),
            Check($"P is a strict majority of M      2P = {2 * PolicyThreshold} > M = {m}", 2 * PolicyThreshold > m),
            Check($"P is larger than N               {PolicyThreshold} > {Threshold}", PolicyThreshold > Threshold)
        ));
    }

    private static Task<string> SetRules()
    {
        var rules = ChainRules.Default;
        return Task.FromResult(Lines(
            $"Minimum members              {rules.MinMembers}",
            $"Maximum members              {rules.MaxMembers}",
            $"Minimum threshold            {rules.MinThreshold}",
            $"Changes per policy block     {rules.MaxChangesPerPolicyBlock}",
            "",
            "Fixed in the genesis block. No policy block can change them."
        ));
    }

    private Task<string> CreateGenesis()
    {
        _genesis = Chain.CreateGenesis(_policy!, ChainRules.Default, _keys.Take(GenesisSigners));

        var payload = Encoding.UTF8.GetString(_genesis.Payload);
        return Task.FromResult(
            "Payload (the policy and rules):" + Environment.NewLine +
            Indent(Abbreviate(payload)) + Environment.NewLine +
            "Block file, before timestamping:" + Environment.NewLine +
            Indent(Abbreviate(_genesis.ToText())));
    }

    private async Task<string> StampGenesis()
    {
        await _genesis!.StampAsync(_timestamps);
        return Describe(_genesis);
    }

    private Task<string> CreateFolder()
    {
        _chain = Chain.Create(ChainDirectory, _genesis!);
        return Task.FromResult(ChainView());
    }

    private Task<string> DraftDataBlock()
    {
        var payload = Encoding.UTF8.GetBytes(AgreementText);
        _data = Block.Create(1, _chain!.TipHash, DateTimeOffset.UtcNow, payload, BlockKind.Data, AgreementFileName);

        return Task.FromResult(
            Abbreviate(_data.ToText()) + Environment.NewLine +
            "Payload: " + AgreementText);
    }

    private Task<string> SignDataBlock()
    {
        var hashBefore = _data!.Hash;
        for (var i = 0; i < Threshold; i++)
        {
            _data.Sign(_keys[i]);
        }
        var hashAfter = _data.Hash;

        var sb = new StringBuilder();
        sb.Append("Hash before signing  ").AppendLine(hashBefore);
        sb.Append("Hash after signing   ").AppendLine(hashAfter);
        sb.Append("Unchanged            ").AppendLine(hashBefore == hashAfter ? "yes" : "no");
        sb.AppendLine();
        sb.Append("Signatures (").Append(Threshold).AppendLine(" required):");
        for (var i = 0; i < _data.Signatures.Count; i++)
        {
            var signature = _data.Signatures[i];
            var size = Convert.FromBase64String(signature.Signature).Length;
            sb.Append("  M").Append(i + 1)
              .Append("  ").Append(Shorten(signature.Fingerprint, 16))
              .Append("  ").Append(size).AppendLine(" bytes");
        }
        return Task.FromResult(sb.ToString().TrimEnd());
    }

    private async Task<string> StampAndAppend()
    {
        await _data!.StampAsync(_timestamps);
        _chain!.Append(_data);
        return Describe(_data) + Environment.NewLine + Environment.NewLine + ChainView();
    }

    private Task<string> ReadFiles()
    {
        var blockText = File.ReadAllText(Chain.BlockFilePath(ChainDirectory, 1));
        var payloadPath = Chain.PayloadFilePath(ChainDirectory, _data!.PayloadDigest);
        var payloadText = Encoding.UTF8.GetString(File.ReadAllBytes(payloadPath));

        return Task.FromResult(
            "blocks/00000001.block" + Environment.NewLine +
            Indent(Abbreviate(blockText)) + Environment.NewLine +
            "payloads/" + Path.GetFileName(payloadPath) + " holds:" + Environment.NewLine +
            Indent(payloadText));
    }

    private Task<string> PackArchive()
    {
        SignChainArchive.Pack(ChainDirectory, ArchivePath);
        ArchiveBytes = File.ReadAllBytes(ArchivePath);

        var sb = new StringBuilder();
        using var zip = ZipFile.OpenRead(ArchivePath);
        var width = zip.Entries.Max(e => e.FullName.Length) + 2;
        sb.Append("Entry".PadRight(width)).AppendLine("Size   Packed");
        foreach (var entry in zip.Entries)
        {
            sb.Append(entry.FullName.PadRight(width))
              .Append(entry.Length.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(8))
              .Append(entry.CompressedLength.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(9))
              .AppendLine();
        }
        sb.AppendLine();
        sb.Append(ArchiveName).Append(": ").Append(ArchiveBytes.Length).Append(" bytes");
        return Task.FromResult(sb.ToString());
    }

    private Task<string> VerifyArchive()
    {
        SignChainArchive.Unpack(ArchivePath, RestoredDirectory);
        var restored = Chain.Open(RestoredDirectory, _genesis!.Hash);

        var sb = new StringBuilder();
        sb.Append("Unpacked ").Append(Directory.GetFiles(RestoredDirectory, "*", SearchOption.AllDirectories).Length)
          .AppendLine(" files into a new folder.");
        sb.Append("Opened with the genesis hash pinned: ").AppendLine(Shorten(restored.GenesisHash, 16));
        sb.AppendLine();
        foreach (var block in restored.Blocks)
        {
            var signatures = Chain.VerifySignatures(block, restored.Policy).IsValid ? "all valid" : "INVALID";
            sb.Append("#").Append(block.Index).Append("  ").Append(block.Kind.ToString().ToLowerInvariant().PadRight(7))
              .Append("hash ").Append(Shorten(block.Hash, 16)).Append("  ")
              .Append(block.Signatures.Count).Append(" signatures, ").Append(signatures)
              .Append("  timestamp: ").AppendLine(SourceOf(block));
        }
        sb.AppendLine();
        var result = restored.Validate();
        sb.Append("Whole chain: ").AppendLine(result.IsValid ? "valid" : "invalid: " + string.Join("; ", result.Errors));
        return Task.FromResult(sb.ToString().TrimEnd());
    }

    private Task<string> TamperCheck()
    {
        SignChainArchive.Unpack(ArchivePath, TamperedDirectory);
        var blockPath = Chain.BlockFilePath(TamperedDirectory, 1);
        var text = File.ReadAllText(blockPath);
        var changed = text.Replace("file-name: " + AgreementFileName, "file-name: " + TamperedFileName, StringComparison.Ordinal);
        if (changed == text)
        {
            throw new InvalidOperationException("The file name line was not found in the copy.");
        }
        File.WriteAllText(blockPath, changed);

        string copyOutcome;
        try
        {
            Chain.Open(TamperedDirectory, _genesis!.Hash);
            copyOutcome = "accepted. This should not happen.";
        }
        catch (SignChainException ex)
        {
            copyOutcome = "refused: " + ex.Message;
        }

        var original = Chain.Open(RestoredDirectory, _genesis!.Hash);
        return Task.FromResult(
            "The changed copy: file-name: " + TamperedFileName + Environment.NewLine +
            "Opening the copy is " + copyOutcome + Environment.NewLine + Environment.NewLine +
            "The original, unchanged chain: " + original.Blocks.Count + " blocks, still accepted.");
    }

    private string ChainView()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Files in the chain folder:");
        foreach (var file in Directory.GetFiles(ChainDirectory, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var name = Path.GetRelativePath(ChainDirectory, file).Replace(Path.DirectorySeparatorChar, '/');
            sb.Append("  ").Append(name).Append("  (").Append(new FileInfo(file).Length).AppendLine(" bytes)");
        }
        sb.AppendLine();
        sb.AppendLine("chain.txt:");
        sb.Append(Indent(File.ReadAllText(Path.Combine(ChainDirectory, Chain.ChainFileName)).TrimEnd()));
        return sb.ToString();
    }

    private static string Describe(Block block)
    {
        var token = block.TimestampToken ?? throw new InvalidOperationException("The block has no timestamp.");
        return
            $"Block {block.Index} hash     {Shorten(block.Hash, 16)}" + Environment.NewLine +
            $"Timestamp token   {token.Length} bytes, RFC 3161" + Environment.NewLine +
            $"Source            {SourceOf(block)}" + Environment.NewLine +
            $"Signer            {TimestampTokens.SignerName(token) ?? "unknown"}";
    }

    private static string SourceOf(Block block)
    {
        var token = block.TimestampToken;
        return token is not null && TimestampTokens.IsLocal(token) ? "This device" : "Third party";
    }

    private static string Lines(params string[] lines) => string.Join(Environment.NewLine, lines);

    private static string Check(string label, bool ok) => (ok ? "  ok    " : "  FAIL  ") + label;

    private static string Indent(string text) =>
        string.Join(Environment.NewLine, text.Split('\n').Select(line => "    " + line.TrimEnd('\r')));

    /// <summary>Shortens lines that hold long values, so the page stays readable. The files are not changed.</summary>
    private static string Abbreviate(string text) =>
        string.Join('\n', text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Select(line => line.Length <= LongValue ? line : line[..LongValue] + $"... ({line.Length} characters)"));

    private static string Shorten(string text, int length) =>
        text.Length <= length ? text : text[..length] + "...";

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        foreach (var key in _keys)
        {
            key.Dispose();
        }
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
