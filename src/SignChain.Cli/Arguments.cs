namespace SignChain.Cli;

/// <summary>A command line that is wrong: the message is shown with the usage text.</summary>
internal sealed class UsageException(string message) : Exception(message);

/// <summary>Parses "command subcommand --option value ..." Every option takes exactly one value and may repeat.</summary>
internal sealed class Arguments
{
    private readonly Dictionary<string, List<string>> _options = new(StringComparer.Ordinal);

    public List<string> Positional { get; } = new();

    public static Arguments Parse(IReadOnlyList<string> args)
    {
        var parsed = new Arguments();
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                parsed.Positional.Add(arg);
                continue;
            }

            var name = arg[2..];
            if (name.Length == 0 || i + 1 >= args.Count)
            {
                throw new UsageException($"option '{arg}' needs a value");
            }

            if (!parsed._options.TryGetValue(name, out var values))
            {
                parsed._options[name] = values = new List<string>();
            }
            values.Add(args[++i]);
        }
        return parsed;
    }

    /// <summary>The last value given for the option, or null.</summary>
    public string? Get(string name) =>
        _options.TryGetValue(name, out var values) ? values[^1] : null;

    public string Require(string name) =>
        Get(name) ?? throw new UsageException($"missing --{name}");

    public IReadOnlyList<string> GetAll(string name) =>
        _options.TryGetValue(name, out var values) ? values : Array.Empty<string>();
}
