namespace SignChain;

/// <summary>The proposer sends the unsigned content of the next block to the members.</summary>
public sealed record ProposalMessage(string BlockText);

/// <summary>A member's signature over the content in <see cref="BlockText"/>, sent back to the proposer.</summary>
public sealed record VoteMessage(string BlockText, BlockSignature Signature);

/// <summary>A block that has reached its quorum, with all collected signatures.</summary>
public sealed record CommitMessage(string BlockText);

/// <summary>Asks a peer for every block from <see cref="FromIndex"/> on.</summary>
public sealed record SyncRequestMessage(long FromIndex);

/// <summary>Blocks in index order, in their textual form.</summary>
public sealed record SyncResponseMessage(IReadOnlyList<string> BlockTexts);

/// <summary>Two signatures by the same member over different blocks at the same index.</summary>
public sealed record Equivocation(long Index, string Signer, string FirstHash, string SecondHash);
