namespace SignChain;

/// <summary>The outcome of verifying a block, a set of signatures or a whole chain.</summary>
public sealed class ValidationResult
{
    public ValidationResult(IEnumerable<string> errors)
    {
        Errors = errors.ToList().AsReadOnly();
    }

    /// <summary>True when no problems were found.</summary>
    public bool IsValid => Errors.Count == 0;

    public IReadOnlyList<string> Errors { get; }

    public static ValidationResult Valid { get; } = new(Array.Empty<string>());

    public override string ToString() =>
        IsValid ? "Valid" : "Invalid: " + string.Join("; ", Errors);
}
