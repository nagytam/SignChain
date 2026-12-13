namespace SignChain;

/// <summary>The rules and the policy in effect after a given block.</summary>
internal sealed record ChainState(SigningPolicy Policy, ChainRules Rules);
