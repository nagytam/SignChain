using System.Globalization;

namespace SignChain;

/// <summary>Helpers for the line-based "key: value" text format used by chain and block files.</summary>
internal static class TextFormat
{
    public const string Newline = "\n";

    public static string FormatTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

    public static DateTimeOffset ParseTimestamp(string text)
    {
        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value))
        {
            throw new SignChainException($"Invalid timestamp '{text}'.");
        }
        return value;
    }

    public static IEnumerable<string> Lines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n')
            .Where(line => line.Length > 0);

    /// <summary>Splits "key: value" into its parts. The value keeps everything after the first ": ".</summary>
    public static (string Key, string Value) SplitKeyValue(string line)
    {
        var separator = line.IndexOf(':');
        if (separator <= 0)
        {
            throw new SignChainException($"Malformed line '{line}'; expected 'key: value'.");
        }

        return (line[..separator].Trim(), line[(separator + 1)..].Trim());
    }
}
