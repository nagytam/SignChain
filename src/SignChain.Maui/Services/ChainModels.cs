using SignChain;

namespace SignChain.Maui.Services;

/// <summary>What the user chose on the "New chain" form.</summary>
/// <param name="ChainDirectory">Folder that will hold the chain (must not exist yet).</param>
/// <param name="KeysDirectory">Folder where the members' private keys are written.</param>
/// <param name="Members">Number of members M.</param>
/// <param name="Threshold">Signatures N needed for a data block.</param>
/// <param name="PolicyThreshold">Signatures P needed for a policy block and the genesis; P &gt; N and a strict majority of M.</param>
/// <param name="Algorithm">Key algorithm for every member. The policy allows it in addition to the quantum-safe defaults.</param>
/// <param name="Rules">Chain rules fixed in the genesis block. Null means <see cref="ChainRules.Default"/>.</param>
public sealed record NewChainOptions(
    string ChainDirectory,
    string KeysDirectory,
    int Members,
    int Threshold,
    int PolicyThreshold,
    SignatureAlgorithm Algorithm,
    ChainRules? Rules = null);

/// <summary>
/// The changes for a policy block. Members are removed by fingerprint, added from member lines, and/or generated
/// as new keys in the keys folder. The new policy keeps the algorithms the chain already allows.
/// </summary>
/// <param name="RemoveFingerprints">Fingerprints of members to remove.</param>
/// <param name="AddMemberLines">Member lines (<c>fingerprint algorithm public-key</c>) of members to add.</param>
/// <param name="GenerateCount">How many new members to generate in the keys folder.</param>
/// <param name="GenerateAlgorithm">Algorithm of the generated members.</param>
/// <param name="Threshold">Signatures N for the new policy.</param>
/// <param name="PolicyThreshold">Signatures P for the new policy.</param>
public sealed record PolicyChangeOptions(
    IReadOnlyList<string> RemoveFingerprints,
    IReadOnlyList<string> AddMemberLines,
    int GenerateCount,
    SignatureAlgorithm GenerateAlgorithm,
    int Threshold,
    int PolicyThreshold);

/// <summary>One block as shown in the block list.</summary>
public sealed record BlockView(long Index, string Kind, string Timestamp, string Preview, int Signatures, string Hash = "");

/// <summary>One member of the current policy.</summary>
public sealed record MemberView(string Fingerprint, string Algorithm);

/// <summary>A read-only view of a chain for the UI.</summary>
public sealed record ChainSnapshot(
    string Directory,
    int Members,
    int Threshold,
    int PolicyThreshold,
    IReadOnlyList<BlockView> Blocks,
    string GenesisHash = "",
    string TipHash = "",
    string Rules = "",
    IReadOnlyList<string>? Algorithms = null,
    IReadOnlyList<MemberView>? MemberList = null)
{
    /// <summary>The algorithms the policy allows.</summary>
    public IReadOnlyList<string> AllowedAlgorithms => Algorithms ?? Array.Empty<string>();

    /// <summary>The members of the current policy.</summary>
    public IReadOnlyList<MemberView> Roster => MemberList ?? Array.Empty<MemberView>();
}
