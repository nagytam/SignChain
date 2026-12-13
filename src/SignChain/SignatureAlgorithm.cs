using System.Collections.Frozen;

namespace SignChain;

/// <summary>Signature algorithms a member key can use.</summary>
public enum SignatureAlgorithm
{
    /// <summary>ECDSA over NIST P-256 with SHA-256. Classical: broken by a large quantum computer.</summary>
    EcdsaP256,

    /// <summary>ML-DSA-44 (FIPS 204). Quantum safe.</summary>
    MlDsa44,

    /// <summary>ML-DSA-65 (FIPS 204). Quantum safe.</summary>
    MlDsa65,

    /// <summary>ML-DSA-87 (FIPS 204). Quantum safe.</summary>
    MlDsa87,

    /// <summary>SLH-DSA-SHA2-128s (FIPS 205). Quantum safe, hash-based.</summary>
    SlhDsaSha2_128s,
}

/// <summary>Names, quantum-safety and the default sets of <see cref="SignatureAlgorithm"/>.</summary>
public static class SignatureAlgorithms
{
    private static readonly FrozenDictionary<SignatureAlgorithm, (string Name, bool QuantumSafe)> Info =
        new Dictionary<SignatureAlgorithm, (string, bool)>
        {
            [SignatureAlgorithm.EcdsaP256] = ("ecdsa-p256", false),
            [SignatureAlgorithm.MlDsa44] = ("ml-dsa-44", true),
            [SignatureAlgorithm.MlDsa65] = ("ml-dsa-65", true),
            [SignatureAlgorithm.MlDsa87] = ("ml-dsa-87", true),
            [SignatureAlgorithm.SlhDsaSha2_128s] = ("slh-dsa-sha2-128s", true),
        }.ToFrozenDictionary();

    /// <summary>Every supported algorithm.</summary>
    public static IReadOnlySet<SignatureAlgorithm> All { get; } =
        Enum.GetValues<SignatureAlgorithm>().ToFrozenSet();

    /// <summary>The default for a policy: quantum-safe algorithms only.</summary>
    public static IReadOnlySet<SignatureAlgorithm> QuantumSafe { get; } =
        All.Where(IsQuantumSafe).ToFrozenSet();

    public static bool IsQuantumSafe(SignatureAlgorithm algorithm) => Info[algorithm].QuantumSafe;

    /// <summary>The stable name used in chain files, for example <c>ml-dsa-65</c>.</summary>
    public static string ToName(SignatureAlgorithm algorithm) => Info[algorithm].Name;

    public static SignatureAlgorithm Parse(string name)
    {
        foreach (var (algorithm, info) in Info)
        {
            if (info.Name == name)
            {
                return algorithm;
            }
        }
        throw new SignChainException($"Unknown signature algorithm '{name}'.");
    }
}
