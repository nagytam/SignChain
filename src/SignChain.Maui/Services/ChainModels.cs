using SignChain;

namespace SignChain.Maui.Services;

/// <summary>What the user chose on the "New chain" form.</summary>
/// <param name="ChainDirectory">Folder that will hold the chain (must not exist yet).</param>
/// <param name="KeysDirectory">Folder where the members' private keys are written.</param>
/// <param name="Members">Number of members M.</param>
/// <param name="Threshold">Signatures N needed for a data block.</param>
/// <param name="PolicyThreshold">Signatures P needed for a policy block and the genesis; P &gt; N and a strict majority of M.</param>
/// <param name="Algorithm">Key algorithm for every member; the policy allows it in addition to the quantum-safe defaults.</param>
public sealed record NewChainOptions(
    string ChainDirectory,
    string KeysDirectory,
    int Members,
    int Threshold,
    int PolicyThreshold,
    SignatureAlgorithm Algorithm);

/// <summary>One block as shown in the block list.</summary>
public sealed record BlockView(long Index, string Kind, string Timestamp, string Preview, int Signatures);

/// <summary>A read-only view of a chain for the UI.</summary>
public sealed record ChainSnapshot(
    string Directory,
    int Members,
    int Threshold,
    int PolicyThreshold,
    IReadOnlyList<BlockView> Blocks);
