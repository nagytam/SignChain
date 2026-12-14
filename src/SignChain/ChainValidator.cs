using System.Text;

namespace SignChain;

/// <summary>Checks blocks against the chain rules, the policy in effect and the signatures.</summary>
internal static class ChainValidator
{
    /// <summary>
    /// Checks everything except signatures: position, linkage, hash, and the block's effect on the state.
    /// <paramref name="current"/> is null only for the genesis block. Unless
    /// <paramref name="requireTimestamp"/> is false, the block must carry a valid RFC 3161 timestamp.
    /// </summary>
    public static ValidationResult ValidateContent(Block block, long expectedIndex, string expectedPrevious,
        ChainState? current, out ChainState? next, bool requireTimestamp = true)
    {
        var errors = new List<string>();
        next = null;

        if (!block.HasPayload)
        {
            // Only blocks whose payload is loaded can be checked, so a block without one is never appended.
            errors.Add($"Block {block.Index}: its payload is not loaded.");
            return new ValidationResult(errors);
        }

        if (requireTimestamp)
        {
            errors.AddRange(CheckTimestamp(block));
        }

        if (block.Index != expectedIndex)
        {
            errors.Add($"Block at position {expectedIndex} has index {block.Index}.");
        }

        if (block.PreviousHash != expectedPrevious)
        {
            errors.Add($"Block {block.Index}: previous hash does not match the preceding block.");
        }

        if (block.RecordedHash is not null && block.RecordedHash != block.Hash)
        {
            errors.Add($"Block {block.Index}: recorded hash does not match its content.");
        }

        if (current is not null && block.Timestamp < current.LastTimestamp)
        {
            errors.Add($"Block {block.Index}: timestamp {TextFormat.FormatTimestamp(block.Timestamp)} is earlier " +
                       $"than the preceding block's {TextFormat.FormatTimestamp(current.LastTimestamp)}.");
        }

        if (current is null)
        {
            if (block.Kind != BlockKind.Policy)
            {
                errors.Add("Genesis block must be a policy block.");
            }
            else if (TryDecode(block, errors) is { } genesis)
            {
                if (genesis.Rules is null)
                {
                    errors.Add("Genesis block must define the chain rules.");
                }
                else
                {
                    errors.AddRange(CheckRules(genesis.Rules, genesis.Policy));
                    next = new ChainState(genesis.Policy, genesis.Rules, block.Timestamp);
                }
            }
        }
        else if (block.Kind == BlockKind.Data)
        {
            next = current with { LastTimestamp = block.Timestamp };
        }
        else if (TryDecode(block, errors) is { } change)
        {
            if (change.Rules is not null)
            {
                errors.Add($"Block {block.Index}: a policy change cannot replace the chain rules.");
            }
            errors.AddRange(CheckPolicyChange(current.Rules, current.Policy, change.Policy));
            next = current with { Policy = change.Policy, LastTimestamp = block.Timestamp };
        }

        return new ValidationResult(errors);
    }

    /// <summary>Checks the content and that the block carries enough valid signatures.</summary>
    public static ValidationResult ValidateBlock(Block block, long expectedIndex, string expectedPrevious,
        ChainState? current, out ChainState? next, bool requireTimestamp = true)
    {
        var content = ValidateContent(block, expectedIndex, expectedPrevious, current, out next, requireTimestamp);
        if (!content.IsValid || next is null)
        {
            return content;
        }

        var signatures = current is null
            ? ValidateSignatures(block, next.Policy, next.Policy.PolicyThreshold)
            : ValidateSignatures(block, current.Policy, RequiredSignatures(block, current));

        return new ValidationResult(content.Errors.Concat(signatures.Errors));
    }

    /// <summary>The number of signatures a block needs: the policy threshold for policy blocks, otherwise the threshold.</summary>
    public static int RequiredSignatures(Block block, ChainState state) =>
        block.Kind == BlockKind.Policy ? state.Policy.PolicyThreshold : state.Policy.Threshold;

    /// <summary>Checks that the block has at least <paramref name="required"/> valid, distinct, authorized signatures.</summary>
    public static ValidationResult ValidateSignatures(Block block, SigningPolicy policy, int required)
    {
        var errors = new List<string>();
        var signedBy = new HashSet<string>(StringComparer.Ordinal);
        var valid = 0;

        foreach (var signature in block.Signatures)
        {
            var member = policy.FindMember(signature.Fingerprint);
            if (member is null)
            {
                errors.Add($"Block {block.Index}: signer {signature.Fingerprint} is not authorized.");
                continue;
            }

            if (!policy.AllowedAlgorithms.Contains(member.Algorithm))
            {
                errors.Add($"Block {block.Index}: signer {signature.Fingerprint} uses a disallowed algorithm.");
                continue;
            }

            if (!signedBy.Add(signature.Fingerprint))
            {
                errors.Add($"Block {block.Index}: signer {signature.Fingerprint} signed more than once.");
                continue;
            }

            if (member.Verify(block.SigningBytes, signature.Signature))
            {
                valid++;
            }
            else
            {
                errors.Add($"Block {block.Index}: signature by {signature.Fingerprint} is invalid.");
            }
        }

        if (valid < required)
        {
            errors.Add($"Block {block.Index}: {valid} valid signature(s), {required} of " +
                       $"{policy.TotalMembers} required.");
        }

        return new ValidationResult(errors);
    }

    private static IEnumerable<string> CheckTimestamp(Block block)
    {
        if (block.TimestampToken is not { } token)
        {
            yield return $"Block {block.Index} has no RFC 3161 timestamp.";
            yield break;
        }

        var problem = TimestampVerifier.Verify(token, System.Security.Cryptography.SHA256.HashData(block.SigningBytes));
        if (problem is not null)
        {
            yield return $"Block {block.Index}: invalid RFC 3161 timestamp: {problem}.";
        }
    }

    private static (SigningPolicy Policy, ChainRules? Rules)? TryDecode(Block block, List<string> errors)
    {
        try
        {
            return PolicyPayload.Decode(Encoding.UTF8.GetString(block.Payload));
        }
        catch (SignChainException ex)
        {
            errors.Add($"Block {block.Index}: invalid policy payload: {ex.Message}");
            return null;
        }
    }

    private static List<string> CheckRules(ChainRules rules, SigningPolicy policy)
    {
        var errors = new List<string>();
        if (policy.TotalMembers < rules.MinMembers || policy.TotalMembers > rules.MaxMembers)
        {
            errors.Add($"Policy has {policy.TotalMembers} members; rules allow {rules.MinMembers} to {rules.MaxMembers}.");
        }

        if (policy.Threshold < rules.MinThreshold)
        {
            errors.Add($"Threshold {policy.Threshold} is below the rule minimum {rules.MinThreshold}.");
        }
        return errors;
    }

    private static List<string> CheckPolicyChange(ChainRules rules, SigningPolicy old, SigningPolicy updated)
    {
        var errors = CheckRules(rules, updated);

        var added = updated.Members.Count(m => old.FindMember(m.Fingerprint) is null);
        var removed = old.Members.Count(m => updated.FindMember(m.Fingerprint) is null);
        var thresholdChanged = old.Threshold != updated.Threshold ? 1 : 0;
        var policyThresholdChanged = old.PolicyThreshold != updated.PolicyThreshold ? 1 : 0;
        var algorithmsChanged = !old.AllowedAlgorithms.SetEquals(updated.AllowedAlgorithms) ? 1 : 0;
        var changes = added + removed + thresholdChanged + policyThresholdChanged + algorithmsChanged;

        if (changes == 0)
        {
            errors.Add("Policy block makes no change.");
        }
        else if (changes > rules.MaxChangesPerPolicyBlock)
        {
            errors.Add($"Policy block makes {changes} changes; rules allow {rules.MaxChangesPerPolicyBlock} per block.");
        }

        return errors;
    }
}
