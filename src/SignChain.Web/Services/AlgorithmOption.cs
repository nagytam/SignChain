namespace SignChain.Web.Services;

/// <summary>An algorithm choice for a drop-down list.</summary>
public sealed record AlgorithmOption(string Name, SignatureAlgorithm Value)
{
    /// <summary>
    /// Algorithms the browser runtime can generate and sign with. ML-DSA and SLH-DSA need native OpenSSL,
    /// which WebAssembly does not provide, so only ECDSA P-256 is offered here.
    /// </summary>
    public static IReadOnlyList<SignatureAlgorithm> Supported { get; } = new[] { SignatureAlgorithm.EcdsaP256 };

    public static IReadOnlyList<AlgorithmOption> From(IEnumerable<SignatureAlgorithm> algorithms) =>
        algorithms.Select(a => new AlgorithmOption(SignatureAlgorithms.ToName(a), a)).ToList();
}
