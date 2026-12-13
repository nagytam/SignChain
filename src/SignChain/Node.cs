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
public sealed class Node
{
    private const string ChainDirectoryName = "chain";
    private const string JournalFileName = "journal.txt";

    private readonly Network _network;
    private readonly string _journalPath;
    private readonly Dictionary<long, string> _journal = new();
    private readonly Dictionary<(long Index, string Signer), string> _votesSeen = new();
    private readonly Dictionary<long, Block> _proposals = new();
    private readonly List<Equivocation> _equivocations = new();

    private Node(Network network, string directory, SigningKey key, Chain replica, ITimestampAuthority? timestamps)
    {
        _network = network;
        Key = key;
        Replica = replica;
        Timestamps = timestamps;
        _journalPath = Path.Combine(directory, JournalFileName);

        if (File.Exists(_journalPath))
        {
            foreach (var line in TextFormat.Lines(File.ReadAllText(_journalPath)))
            {
                var parts = line.Split(' ', 2);
                if (parts.Length != 2 || !long.TryParse(parts[0], out var index))
                {
                    throw new SignChainException($"Malformed journal line '{line}'.");
                }
                _journal[index] = parts[1];
            }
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

    /// <summary>
    /// Starts a node in <paramref name="directory"/>. A new node is created from <paramref name="genesis"/>;
    /// an existing one is reopened and checked against the same genesis hash. Blocks must carry an RFC 3161
    /// timestamp, so <paramref name="genesis"/> must already be stamped.
    /// </summary>
    public static Node Start(Network network, string directory, SigningKey key, Block genesis,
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
    public string? SignedHash(long index) => _journal.TryGetValue(index, out var hash) ? hash : null;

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
            _network.Broadcast(Id, MemberIds().Where(id => id != Id), new ProposalMessage(unsigned.ToText()));
        }
    }

    /// <summary>Asks a peer for the blocks this node is missing.</summary>
    public void RequestSync(string peerId) =>
        _network.Send(Id, peerId, new SyncRequestMessage(Replica.NextIndex));

    /// <summary>Handles a message delivered by the network.</summary>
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
                OnSyncResponse(response);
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

        _network.Broadcast(Id, MemberIds().Where(id => id != Id), new ProposalMessage(unsignedText));
        TryFinalize(proposal.Index);
    }

    private void OnProposal(string from, ProposalMessage message)
    {
        var block = TryParse(message.BlockText);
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
            _network.Send(Id, from, new VoteMessage(block.ToText(), signature));
        }
    }

    private void OnVote(VoteMessage message)
    {
        var block = TryParse(message.BlockText);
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
            if (seenHash != block.Hash)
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

        _network.Broadcast(Id, _network.NodeIds, new CommitMessage(block.ToText()));
    }

    private void OnCommit(string from, CommitMessage message)
    {
        var block = TryParse(message.BlockText);
        if (block is null || block.Index < Replica.NextIndex)
        {
            return;
        }

        if (block.Index > Replica.NextIndex)
        {
            RequestSync(from);
            return;
        }

        try
        {
            Replica.Append(block);
        }
        catch (SignChainException)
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

        var texts = Replica.Blocks.Skip((int)request.FromIndex).Select(b => b.ToText()).ToList();
        _network.Send(Id, from, new SyncResponseMessage(texts));
    }

    private void OnSyncResponse(SyncResponseMessage message)
    {
        foreach (var text in message.BlockTexts)
        {
            var block = TryParse(text);
            if (block is null || block.Index < Replica.NextIndex)
            {
                continue;
            }
            if (block.Index > Replica.NextIndex)
            {
                break;
            }

            try
            {
                Replica.Append(block);
            }
            catch (SignChainException)
            {
                break;
            }
        }
        CleanupProposals();
    }

    /// <summary>
    /// Signs the block unless this node has already signed a different block at its index.
    /// The choice is journaled to disk before the signature is returned.
    /// </summary>
    private BlockSignature? SignIfAllowed(Block block)
    {
        if (_journal.TryGetValue(block.Index, out var signedHash) && signedHash != block.Hash)
        {
            return null;
        }

        if (signedHash is null)
        {
            File.AppendAllText(_journalPath, $"{block.Index} {block.Hash}{TextFormat.Newline}");
            _journal[block.Index] = block.Hash;
        }

        var copy = block.CopyContent();
        copy.Sign(Key);
        return copy.Signatures[^1];
    }

    private void CleanupProposals()
    {
        foreach (var index in _proposals.Keys.Where(i => i < Replica.NextIndex).ToList())
        {
            _proposals.Remove(index);
        }
    }

    private IEnumerable<string> MemberIds() => Replica.Policy.Members.Select(m => m.Fingerprint);

    private static Block? TryParse(string text)
    {
        try
        {
            return Block.Parse(text);
        }
        catch (SignChainException)
        {
            return null;
        }
    }
}
