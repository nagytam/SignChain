using System.Text;

namespace SignChain;

/// <summary>
/// A participant that keeps a replica of the chain and runs the signing protocol.
/// <list type="bullet">
/// <item>The proposer for index i is the member at position i mod M of the policy in effect.</item>
/// <item>A member signs at most one block per index. The choice is written to a journal before it is sent,
/// so a restarted node cannot sign a second block for the same index.</item>
/// <item>A block is committed by its proposer once it has the required number of signatures, and is then
/// broadcast to all nodes. Nodes that fall behind catch up with sync requests.</item>
/// </list>
/// </summary>
public sealed class Node : IDisposable
{
    private const string ChainDirectoryName = "chain";
    private const string JournalFileName = "journal.txt";

    /// <summary>Most blocks one sync response carries. A node that is further behind asks again.</summary>
    private const int SyncBatchSize = 100;

    /// <summary>Most payload bytes one sync response carries, except that it always carries at least one block.</summary>
    private const long SyncByteBudget = 256L * 1024 * 1024;

    /// <summary>Equivocations kept in memory. Further ones are still rejected, but not listed.</summary>
    private const int MaxRecordedEquivocations = 1000;

    private readonly INetwork _network;
    private readonly FileStream _journal;
    private readonly Dictionary<long, string> _signedHashes = new();
    private readonly Dictionary<(long Index, string Signer), string> _votesSeen = new();
    private readonly Dictionary<long, Block> _proposals = new();
    private readonly List<Equivocation> _equivocations = new();

    private Node(INetwork network, string directory, SigningKey key, Chain replica, ITimestampAuthority? timestamps)
    {
        _network = network;
        Key = key;
        Replica = replica;
        Timestamps = timestamps;

        // The journal stays open, locked against other processes, for as long as the node lives.
        // A second node on the same folder would otherwise be able to sign a second block for the same index.
        var journalPath = Path.Combine(directory, JournalFileName);
        try
        {
            _journal = new FileStream(journalPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex)
        {
            throw new SignChainException($"The node folder '{directory}' is in use by another process.", ex);
        }

        try
        {
            using var reader = new StreamReader(_journal, leaveOpen: true);
            while (reader.ReadLine() is { } line)
            {
                if (line.Length == 0)
                {
                    continue;
                }
                var parts = line.Split(' ', 2);
                if (parts.Length != 2 || !long.TryParse(parts[0], out var index))
                {
                    throw new SignChainException($"Malformed journal line '{line}'.");
                }
                _signedHashes[index] = parts[1];
            }
            _journal.Seek(0, SeekOrigin.End);
        }
        catch
        {
            _journal.Dispose();
            throw;
        }
    }

    /// <summary>This node's identity: the fingerprint of its key.</summary>
    public string Id => Key.Member.Fingerprint;

    public SigningKey Key { get; }

    /// <summary>The node's local replica of the chain.</summary>
    public Chain Replica { get; }

    /// <summary>
    /// The timestamp authority used to stamp the blocks this node proposes. A node without one can still
    /// sign and relay blocks, but it cannot propose them.
    /// </summary>
    public ITimestampAuthority? Timestamps { get; }

    public IReadOnlyList<Equivocation> Equivocations => _equivocations.AsReadOnly();

    /// <summary>Releases the journal lock. Call this before starting another node on the same folder.</summary>
    public void Dispose() => _journal.Dispose();

    /// <summary>
    /// Starts a node in <paramref name="directory"/>. A new node is created from <paramref name="genesis"/>;
    /// an existing one is reopened and checked against the same genesis hash. Blocks must carry an RFC 3161
    /// timestamp, so <paramref name="genesis"/> must already be stamped.
    /// </summary>
    public static Node Start(INetwork network, string directory, SigningKey key, Block genesis,
        ITimestampAuthority? timestamps = null)
    {
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(genesis);

        System.IO.Directory.CreateDirectory(directory);
        var chainDirectory = Path.Combine(directory, ChainDirectoryName);
        var replica = File.Exists(Path.Combine(chainDirectory, Chain.ChainFileName))
            ? Chain.Open(chainDirectory, genesis.Hash)
            : Chain.Create(chainDirectory, genesis);

        var node = new Node(network, directory, key, replica, timestamps);
        network.Register(node);
        return node;
    }

    /// <summary>The member that proposes the block at <paramref name="index"/> under the current policy.</summary>
    public Member ProposerFor(long index)
    {
        var members = Replica.Policy.Members;
        return members[(int)(index % members.Count)];
    }

    public bool IsProposerFor(long index) => ProposerFor(index).Fingerprint == Id;

    /// <summary>The hash this node has signed at <paramref name="index"/>, or null if it has signed nothing there.</summary>
    public string? SignedHash(long index) => _signedHashes.TryGetValue(index, out var hash) ? hash : null;

    /// <summary>
    /// Proposes a data block with the given payload at the next index. This node must be the proposer.
    /// The block is timestamped with <see cref="Timestamps"/> before it is sent.
    /// </summary>
    public Task ProposeData(string payload, CancellationToken cancellationToken = default) =>
        ProposeAsync(Block.Create(Replica.NextIndex, Replica.TipHash, payload), cancellationToken);

    /// <summary>
    /// Proposes a policy change at the next index. This node must be the proposer.
    /// The block is timestamped with <see cref="Timestamps"/> before it is sent.
    /// </summary>
    public Task ProposePolicy(SigningPolicy policy, CancellationToken cancellationToken = default) =>
        ProposeAsync(Block.CreatePolicyChange(Replica.NextIndex, Replica.TipHash, policy), cancellationToken);

    /// <summary>
    /// Resends this node's stalled proposals to the members. Members that already signed the same block
    /// sign again (the journal allows the same hash), so votes lost while members were offline come back.
    /// </summary>
    public void RebroadcastPending()
    {
        foreach (var proposal in _proposals.Values)
        {
            var unsigned = proposal.CopyContent();
            _network.Broadcast(Id, MemberIds().Where(id => id != Id), new ProposalMessage(unsigned.ToText(), PayloadOf(unsigned)));
        }
    }

    /// <summary>Asks a peer for the blocks this node is missing.</summary>
    public void RequestSync(string peerId) =>
        _network.Send(Id, peerId, new SyncRequestMessage(Replica.NextIndex));

    /// <summary>
    /// Handles a message delivered by the network. <paramref name="from"/> must be the authenticated sender
    /// (see <see cref="INetwork"/>). Malformed messages are dropped.
    /// </summary>
    public void Receive(string from, object message)
    {
        switch (message)
        {
            case ProposalMessage proposal:
                OnProposal(from, proposal);
                break;
            case VoteMessage vote:
                OnVote(vote);
                break;
            case CommitMessage commit:
                OnCommit(from, commit);
                break;
            case SyncRequestMessage request:
                OnSyncRequest(from, request);
                break;
            case SyncResponseMessage response:
                OnSyncResponse(from, response);
                break;
        }
    }

    private async Task ProposeAsync(Block block, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(block);
        CheckCanPropose(block);

        var authority = Timestamps
            ?? throw new SignChainException($"Node {Id} has no timestamp authority, so it cannot propose blocks.");
        await block.StampAsync(authority, cancellationToken);
        Propose(block);
    }

    private void CheckCanPropose(Block block)
    {
        if (!IsProposerFor(block.Index))
        {
            throw new SignChainException($"Node {Id} is not the proposer for index {block.Index}.");
        }

        if (block.Index != Replica.NextIndex || block.PreviousHash != Replica.TipHash)
        {
            throw new SignChainException("Block does not extend this node's tip.");
        }

        if (_proposals.ContainsKey(block.Index))
        {
            throw new SignChainException($"Index {block.Index} is already proposed by this node.");
        }
    }

    private void Propose(Block block)
    {
        // Checked again: the tip may have moved while the block was being timestamped.
        CheckCanPropose(block);
        var proposal = block.CopyContent();
        var check = ChainValidator.ValidateContent(proposal, Replica.NextIndex, Replica.TipHash, Replica.State, out _);
        if (!check.IsValid)
        {
            throw new SignChainException($"Proposal rejected: {string.Join("; ", check.Errors)}");
        }

        var unsignedText = proposal.ToText();
        var ownSignature = SignIfAllowed(proposal)
            ?? throw new SignChainException($"Node {Id} has already signed another block at index {proposal.Index}.");
        proposal.AddSignature(ownSignature);
        _proposals[proposal.Index] = proposal;

        _network.Broadcast(Id, MemberIds().Where(id => id != Id), new ProposalMessage(unsignedText, PayloadOf(proposal)));
        TryFinalize(proposal.Index);
    }

    private void OnProposal(string from, ProposalMessage message)
    {
        var block = TryParse(message.BlockText, message.Payload);
        if (block is null)
        {
            return;
        }

        if (block.Index > Replica.NextIndex)
        {
            RequestSync(from);
            return;
        }

        if (block.Index < Replica.NextIndex || ProposerFor(block.Index).Fingerprint != from)
        {
            return;
        }

        var check = ChainValidator.ValidateContent(block, Replica.NextIndex, Replica.TipHash, Replica.State, out _);
        if (!check.IsValid)
        {
            return;
        }

        var signature = SignIfAllowed(block);
        if (signature is not null)
        {
            _network.Send(Id, from, new VoteMessage(block.ToText(), signature, PayloadOf(block)));
        }
    }

    private void OnVote(VoteMessage message)
    {
        var block = TryParse(message.BlockText, message.Payload);
        if (block is null || block.Index != Replica.NextIndex)
        {
            return;
        }

        var signer = Replica.Policy.FindMember(message.Signature.Fingerprint);
        if (signer is null || !signer.Verify(block.SigningBytes, message.Signature.Signature))
        {
            return;
        }

        // Track every verified vote so that a member signing two different blocks at one index is detected.
        var seenKey = (block.Index, signer.Fingerprint);
        if (_votesSeen.TryGetValue(seenKey, out var seenHash))
        {
            if (seenHash != block.Hash && _equivocations.Count < MaxRecordedEquivocations)
            {
                _equivocations.Add(new Equivocation(block.Index, signer.Fingerprint, seenHash, block.Hash));
            }
        }
        else
        {
            _votesSeen[seenKey] = block.Hash;
        }

        if (!_proposals.TryGetValue(block.Index, out var pending) || pending.Hash != block.Hash)
        {
            return;
        }

        if (pending.Signatures.All(s => s.Fingerprint != signer.Fingerprint))
        {
            pending.AddSignature(message.Signature);
        }
        TryFinalize(block.Index);
    }

    private void TryFinalize(long index)
    {
        if (!_proposals.TryGetValue(index, out var block))
        {
            return;
        }

        var required = block.Kind == BlockKind.Policy
            ? Replica.Policy.PolicyThreshold
            : Replica.Policy.Threshold;
        if (block.Signatures.Count < required)
        {
            return;
        }

        _proposals.Remove(index);
        Replica.Append(block);
        CleanupProposals();

        _network.Broadcast(Id, _network.NodeIds, new CommitMessage(block.ToText(), PayloadOf(block)));
    }

    private void OnCommit(string from, CommitMessage message)
    {
        var block = TryParse(message.BlockText, message.Payload);
        if (block is null || block.Index < Replica.NextIndex)
        {
            return;
        }

        if (block.Index > Replica.NextIndex)
        {
            RequestSync(from);
            return;
        }

        if (!TryAppend(block))
        {
            return;
        }
        CleanupProposals();
    }

    private void OnSyncRequest(string from, SyncRequestMessage request)
    {
        if (request.FromIndex < 0 || request.FromIndex >= Replica.NextIndex)
        {
            return;
        }

        var texts = new List<string>();
        var payloads = new List<byte[]?>();
        long bytes = 0;
        var more = false;
        for (var index = request.FromIndex; index < Replica.NextIndex; index++)
        {
            var block = Replica.GetBlock(index)!;
            var payload = PayloadOf(block);
            var size = payload?.LongLength ?? 0;
            if (texts.Count > 0 && (texts.Count >= SyncBatchSize || bytes + size > SyncByteBudget))
            {
                more = true;
                break;
            }
            texts.Add(block.ToText());
            payloads.Add(payload);
            bytes += size;
        }
        _network.Send(Id, from, new SyncResponseMessage(texts, payloads, more));
    }

    private void OnSyncResponse(string from, SyncResponseMessage message)
    {
        var before = Replica.NextIndex;
        for (var i = 0; i < message.BlockTexts.Count; i++)
        {
            var payload = message.Payloads is { } payloads && i < payloads.Count ? payloads[i] : null;
            var block = TryParse(message.BlockTexts[i], payload);
            if (block is null || block.Index < Replica.NextIndex)
            {
                continue;
            }
            if (block.Index > Replica.NextIndex || !TryAppend(block))
            {
                break;
            }
        }
        CleanupProposals();

        // The responder stopped early because of its batch limits. Ask again only if this batch helped.
        if (message.MoreAvailable && Replica.NextIndex > before)
        {
            RequestSync(from);
        }
    }

    /// <summary>
    /// Signs the block unless this node has already signed a different block at its index.
    /// The choice is journaled to disk before the signature is returned.
    /// </summary>
    private BlockSignature? SignIfAllowed(Block block)
    {
        if (_signedHashes.TryGetValue(block.Index, out var signedHash) && signedHash != block.Hash)
        {
            return null;
        }

        if (signedHash is null)
        {
            AppendJournal(block.Index, block.Hash);
            _signedHashes[block.Index] = block.Hash;
        }

        var copy = block.CopyContent();
        copy.Sign(Key);
        return copy.Signatures[^1];
    }

    /// <summary>Writes one journal line and forces it to disk, so the choice survives a power cut.</summary>
    private void AppendJournal(long index, string hash)
    {
        var bytes = Encoding.UTF8.GetBytes($"{index} {hash}{TextFormat.Newline}");
        _journal.Write(bytes);
        _journal.Flush(flushToDisk: true);
    }

    /// <summary>Appends a block to the replica. Returns false if the block is not valid next block.</summary>
    private bool TryAppend(Block block)
    {
        try
        {
            Replica.Append(block);
            return true;
        }
        catch (Exception ex) when (ex is SignChainException or ArgumentException)
        {
            return false;
        }
    }

    private void CleanupProposals()
    {
        foreach (var index in _proposals.Keys.Where(i => i < Replica.NextIndex).ToList())
        {
            _proposals.Remove(index);
        }

        // Votes for blocks already committed are no longer needed to detect equivocation at a live index.
        foreach (var key in _votesSeen.Keys.Where(k => k.Index < Replica.NextIndex).ToList())
        {
            _votesSeen.Remove(key);
        }
    }

    private IEnumerable<string> MemberIds() => Replica.Policy.Members.Select(m => m.Fingerprint);

    /// <summary>The payload a message must carry with this block.</summary>
    private static byte[]? PayloadOf(Block block) => block.HasPayload ? block.Payload : null;

    /// <summary>
    /// Parses a message from a peer and attaches its payload. Anything malformed, or a payload that does not
    /// match the block, is dropped: it never throws out of the node.
    /// </summary>
    private static Block? TryParse(string text, byte[]? payload)
    {
        try
        {
            var block = Block.Parse(text);
            if (payload is null)
            {
                return null;
            }
            block.AttachPayload(payload);
            return block;
        }
        catch (Exception ex) when (ex is SignChainException or ArgumentException or FormatException)
        {
            return null;
        }
    }
}
