namespace SignChain;

/// <summary>
/// Chain-wide limits on how the policy may change. They are fixed in the genesis block
/// and cannot be changed by policy blocks.
/// </summary>
public sealed class ChainRules
{
    public ChainRules(int minMembers, int maxMembers, int minThreshold, int maxChangesPerPolicyBlock)
    {
        if (minMembers < 1 || maxMembers < minMembers)
        {
            throw new SignChainException("Member bounds must satisfy 1 <= min-members <= max-members.");
        }

        if (minThreshold < 1)
        {
            throw new SignChainException("The minimum threshold must be at least 1.");
        }

        if (maxChangesPerPolicyBlock < 1)
        {
            throw new SignChainException("A policy block must allow at least one change.");
        }

        MinMembers = minMembers;
        MaxMembers = maxMembers;
        MinThreshold = minThreshold;
        MaxChangesPerPolicyBlock = maxChangesPerPolicyBlock;
    }

    /// <summary>Smallest number of authorized members the chain may have.</summary>
    public int MinMembers { get; }

    /// <summary>Largest number of authorized members the chain may have.</summary>
    public int MaxMembers { get; }

    /// <summary>Smallest allowed data-block threshold (N).</summary>
    public int MinThreshold { get; }

    /// <summary>
    /// How many changes one policy block may make. Each added member, each removed member,
    /// each change of the data threshold and each change of the policy threshold counts as one.
    /// </summary>
    public int MaxChangesPerPolicyBlock { get; }

    /// <summary>Recommended defaults: at least 3 members, threshold at least 2, one change per policy block.</summary>
    public static ChainRules Default { get; } = new(3, 64, 2, 1);

    internal string ToText() =>
        $"min-members={MinMembers} max-members={MaxMembers} min-threshold={MinThreshold} max-changes={MaxChangesPerPolicyBlock}";

    private static readonly string[] Known = { "min-members", "max-members", "min-threshold", "max-changes" };

    internal static ChainRules Parse(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length != 2 || !Known.Contains(pair[0]))
            {
                throw new SignChainException($"Unknown chain rule '{part}'.");
            }
            if (!values.TryAdd(pair[0], pair[1]))
            {
                throw new SignChainException($"Chain rule '{pair[0]}' appears more than once.");
            }
        }

        return new ChainRules(
            Int(values, "min-members"),
            Int(values, "max-members"),
            Int(values, "min-threshold"),
            Int(values, "max-changes"));
    }

    private static int Int(Dictionary<string, string> values, string key)
    {
        if (!values.TryGetValue(key, out var text) ||
            !int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value))
        {
            throw new SignChainException($"Chain rules are missing a valid '{key}'.");
        }
        return value;
    }
}
