using SignChain;

namespace SignChain.Tests;

/// <summary>A temporary folder that is deleted when disposed.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "signchain-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}

internal static class TestData
{
    public static readonly DateTimeOffset Timestamp = DateTimeOffset.Parse("2026-12-13T10:00:00Z");

    private static readonly Lazy<FakeTsaServer> SharedTsa = new(() => new FakeTsaServer());

    /// <summary>The local time-stamping service that every test chain and node uses.</summary>
    public static ITimestampAuthority Timestamps => new Rfc3161TimestampAuthority(new Uri(SharedTsa.Value.Url));

    /// <summary>Attaches an RFC 3161 timestamp to the block, as a real caller does before appending it.</summary>
    public static Block Stamp(Block block)
    {
        block.StampAsync(Timestamps).GetAwaiter().GetResult();
        return block;
    }

    /// <summary>Creates M fresh signing keys; by default ML-DSA-65, which is quantum safe.</summary>
    public static SigningKey[] Keys(int count, SignatureAlgorithm algorithm = SignatureAlgorithm.MlDsa65) =>
        Enumerable.Range(0, count).Select(_ => SigningKey.Generate(algorithm)).ToArray();

    /// <summary>Policy over the given keys, in order. Allowed algorithms default to quantum-safe only.</summary>
    public static SigningPolicy Policy(int threshold, int policyThreshold, params SigningKey[] keys) =>
        new(threshold, policyThreshold, keys.Select(k => k.Member));

    /// <summary>Policy over the given keys with an explicit set of allowed algorithms.</summary>
    public static SigningPolicy PolicyWith(IEnumerable<SignatureAlgorithm> allowed, int threshold,
        int policyThreshold, params SigningKey[] keys) =>
        new(threshold, policyThreshold, keys.Select(k => k.Member), allowed);

    /// <summary>
    /// Genesis for <paramref name="policy"/>, signed by the first P keys of the policy.
    /// The keys must be the policy's members, in order.
    /// </summary>
    public static Block Genesis(SigningPolicy policy, SigningKey[] keys, ChainRules? rules = null) =>
        Stamp(Chain.CreateGenesis(policy, rules ?? ChainRules.Default, keys.Take(policy.PolicyThreshold), Timestamp));

    /// <summary>
    /// Parses block text and attaches the payload of <paramref name="source"/>, as a reader of the chain
    /// folder does with the payload file. Use it when a parsed block is to be appended or checked.
    /// </summary>
    public static Block ParseWithPayload(string text, Block source)
    {
        var parsed = Block.Parse(text);
        parsed.AttachPayload(source.Payload);
        return parsed;
    }

    public static Block SignedBlock(long index, string previous, string payload, params SigningKey[] signers)
    {
        var block = Block.Create(index, previous, Timestamp, System.Text.Encoding.UTF8.GetBytes(payload));
        foreach (var signer in signers)
        {
            block.Sign(signer);
        }
        return Stamp(block);
    }
}
