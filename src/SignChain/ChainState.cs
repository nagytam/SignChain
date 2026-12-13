namespace SignChain;

/// <summary>
/// The rules and the policy in effect after a given block, and the timestamp of that block.
/// The timestamp lets the next block be checked against it: timestamps never move backwards.
/// </summary>
internal sealed record ChainState(SigningPolicy Policy, ChainRules Rules, DateTimeOffset LastTimestamp);
