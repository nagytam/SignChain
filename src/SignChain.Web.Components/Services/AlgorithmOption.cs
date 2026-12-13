namespace SignChain.Web.Services;

/// <summary>An algorithm choice for a drop-down list.</summary>
public sealed record AlgorithmOption(string Name, SignatureAlgorithm Value)
{
    /// <summary>
    /// Algorithms offered in the browser, quantum-safe ones first. The default is ML-DSA-65. The library runs on
    /// managed BouncyCastle, so these work in WebAssembly as well as on the server.
    /// </summary>
    public static IReadOnlyList<SignatureAlgorithm> Supported { get; } = new[]
    {
        SignatureAlgorithm.MlDsa65,
        SignatureAlgorithm.MlDsa44,
        SignatureAlgorithm.MlDsa87,
        SignatureAlgorithm.SlhDsaSha2_128s,
        SignatureAlgorithm.EcdsaP256,
    };

    public static IReadOnlyList<AlgorithmOption> From(IEnumerable<SignatureAlgorithm> algorithms) =>
        algorithms.Select(a => new AlgorithmOption(SignatureAlgorithms.ToName(a), a)).ToList();
}
