using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace SignChain;

/// <summary>
/// Who may sign and how many signatures are needed:
/// <list type="bullet">
/// <item>a data block needs <see cref="Threshold"/> (N) valid signatures;</item>
/// <item>a policy block needs <see cref="PolicyThreshold"/> (P) valid signatures, and P is always higher than N.</item>
/// </list>
/// Both thresholds must be a strict majority of the M members, so two quorums always overlap.
/// </summary>
public sealed class SigningPolicy
{
    /// <summary>
    /// Creates a policy. <paramref name="allowedAlgorithms"/> lists the signature algorithms member keys may use;
    /// when omitted, only quantum-safe algorithms are allowed.
    /// </summary>
    public SigningPolicy(int threshold, int policyThreshold, IEnumerable<Member> members,
        IEnumerable<SignatureAlgorithm>? allowedAlgorithms = null)
    {
        ArgumentNullException.ThrowIfNull(members);

        var list = members.ToList();
        var allowed = (allowedAlgorithms ?? SignatureAlgorithms.QuantumSafe).ToFrozenSet();
        if (allowed.Count == 0)
        {
            throw new SignChainException("A signing policy must allow at least one signature algorithm.");
        }

        if (list.Count == 0)
        {
            throw new SignChainException("A signing policy needs at least one member.");
        }

        if (list.Select(m => m.Fingerprint).Distinct(StringComparer.Ordinal).Count() != list.Count)
        {
            throw new SignChainException("A signing policy cannot contain the same member twice.");
        }

        foreach (var member in list)
        {
            if (!allowed.Contains(member.Algorithm))
            {
                throw new SignChainException(
                    $"Member {member.Fingerprint} uses {SignatureAlgorithms.ToName(member.Algorithm)}, " +
                    "which the policy does not allow.");
            }
        }

        var total = list.Count;
        if (threshold < 1 || threshold > total)
        {
            throw new SignChainException($"Threshold must be between 1 and {total}, was {threshold}.");
        }

        if (2 * threshold <= total)
        {
            throw new SignChainException($"Threshold {threshold} must be a strict majority of {total} members.");
        }

        if (policyThreshold <= threshold || policyThreshold > total)
        {
            throw new SignChainException(
                $"Policy threshold must be higher than the threshold ({threshold}) and at most {total}, was {policyThreshold}.");
        }

        Threshold = threshold;
        PolicyThreshold = policyThreshold;
        Members = list.AsReadOnly();
        AllowedAlgorithms = allowed;
    }

    /// <summary>N: signatures a data block needs.</summary>
    public int Threshold { get; }

    /// <summary>P: signatures a policy block needs. Always higher than <see cref="Threshold"/>.</summary>
    public int PolicyThreshold { get; }

    /// <summary>The authorized members (M).</summary>
    public IReadOnlyList<Member> Members { get; }

    /// <summary>The signature algorithms member keys may use under this policy.</summary>
    public IReadOnlySet<SignatureAlgorithm> AllowedAlgorithms { get; }

    /// <summary>M: the number of authorized members.</summary>
    public int TotalMembers => Members.Count;

    public Member? FindMember(string fingerprint) =>
        Members.FirstOrDefault(m => string.Equals(m.Fingerprint, fingerprint, StringComparison.Ordinal));
}

/// <summary>Text encoding of a policy, carried as the payload of policy blocks.</summary>
internal static class PolicyPayload
{
    public static string Encode(SigningPolicy policy, ChainRules? rules)
    {
        var sb = new StringBuilder();
        sb.Append("threshold: ").Append(policy.Threshold).Append(TextFormat.Newline);
        sb.Append("policy-threshold: ").Append(policy.PolicyThreshold).Append(TextFormat.Newline);
        sb.Append("algorithms: ").Append(string.Join(' ',
            policy.AllowedAlgorithms.Select(SignatureAlgorithms.ToName).OrderBy(n => n, StringComparer.Ordinal)))
          .Append(TextFormat.Newline);
        foreach (var member in policy.Members)
        {
            sb.Append("member: ").Append(member.Fingerprint).Append(' ')
              .Append(SignatureAlgorithms.ToName(member.Algorithm)).Append(' ').Append(member.PublicKey)
              .Append(TextFormat.Newline);
        }
        if (rules is not null)
        {
            sb.Append("rules: ").Append(rules.ToText()).Append(TextFormat.Newline);
        }
        return sb.ToString();
    }

    /// <summary>Decodes a policy payload. The rules line is optional; only the genesis block carries it.</summary>
    public static (SigningPolicy Policy, ChainRules? Rules) Decode(string text)
    {
        int? threshold = null;
        int? policyThreshold = null;
        IReadOnlySet<SignatureAlgorithm>? algorithms = null;
        ChainRules? rules = null;
        var members = new List<Member>();

        foreach (var line in TextFormat.Lines(text))
        {
            var (key, value) = TextFormat.SplitKeyValue(line);
            switch (key)
            {
                case "threshold":
                    SetOnce(key, ParseInt(value), ref threshold);
                    break;
                case "policy-threshold":
                    SetOnce(key, ParseInt(value), ref policyThreshold);
                    break;
                case "algorithms":
                    if (algorithms is not null)
                    {
                        throw new SignChainException("Policy payload defines the algorithms more than once.");
                    }
                    algorithms = value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                        .Select(SignatureAlgorithms.Parse)
                        .ToFrozenSet();
                    break;
                case "member":
                    var parts = value.Split(' ', 3);
                    if (parts.Length != 3)
                    {
                        throw new SignChainException($"Malformed member line '{line}'.");
                    }
                    var member = Member.FromPublicKey(SignatureAlgorithms.Parse(parts[1]), parts[2]);
                    if (member.Fingerprint != parts[0])
                    {
                        throw new SignChainException($"Member fingerprint does not match its public key: {parts[0]}.");
                    }
                    members.Add(member);
                    break;
                case "rules":
                    if (rules is not null)
                    {
                        throw new SignChainException("Policy payload defines the rules more than once.");
                    }
                    rules = ChainRules.Parse(value);
                    break;
                default:
                    throw new SignChainException($"Unknown policy field '{key}'.");
            }
        }

        if (threshold is null || policyThreshold is null || algorithms is null)
        {
            throw new SignChainException("Policy payload must define threshold, policy-threshold and algorithms.");
        }

        return (new SigningPolicy(threshold.Value, policyThreshold.Value, members, algorithms), rules);
    }

    private static int ParseInt(string value)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
        {
            throw new SignChainException($"Invalid number '{value}'.");
        }
        return parsed;
    }

    private static void SetOnce(string key, int value, ref int? field)
    {
        if (field is not null)
        {
            throw new SignChainException($"Policy field '{key}' appears more than once.");
        }
        field = value;
    }
}
