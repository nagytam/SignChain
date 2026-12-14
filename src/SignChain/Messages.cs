namespace SignChain;

// A block travels as its text plus, for current-format blocks, its payload bytes. The text holds the payload's
// size and digest, so the receiver checks the payload against the signed content.

/// <summary>The proposer sends the unsigned content of the next block to the members.</summary>
public sealed record ProposalMessage(string BlockText, byte[]? Payload = null);

/// <summary>A member's signature over the content in <see cref="BlockText"/>, sent back to the proposer.</summary>
public sealed record VoteMessage(string BlockText, BlockSignature Signature, byte[]? Payload = null);

/// <summary>A block that has reached its quorum, with all collected signatures.</summary>
public sealed record CommitMessage(string BlockText, byte[]? Payload = null);

/// <summary>Asks a peer for every block from <see cref="FromIndex"/> on.</summary>
public sealed record SyncRequestMessage(long FromIndex);

/// <summary>
/// Blocks in index order, in their textual form, with their payloads in the same order. <see cref="MoreAvailable"/>
/// is true when the responder stopped early because of the batch limits.
/// </summary>
public sealed record SyncResponseMessage(IReadOnlyList<string> BlockTexts, IReadOnlyList<byte[]?>? Payloads = null,
    bool MoreAvailable = false);

/// <summary>Two signatures by the same member over different blocks at the same index.</summary>
public sealed record Equivocation(long Index, string Signer, string FirstHash, string SecondHash);
