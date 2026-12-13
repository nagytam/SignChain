using System.Text;

namespace SignChain.Cli;

/// <summary>
/// Reads and writes key files. A signing key file holds the private key in plain text, so it is
/// created with owner-only permissions. A member file holds one line: fingerprint, algorithm, public key.
/// </summary>
internal static class KeyFiles
{
    private const string SigningKeyHeader = "SIGNCHAIN-KEY 1";

    public static void WriteSigningKey(string path, SigningKey key)
    {
        var text = $"{SigningKeyHeader}\nalgorithm: {SignatureAlgorithms.ToName(key.Algorithm)}\n" +
                   $"private: {key.ExportPrivateKey()}\n";
        WriteNew(path, text, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    /// <summary>
    /// Creates a new file and writes <paramref name="text"/> to it. The file is created with
    /// <paramref name="unixMode"/> in the same system call, so a private key is never readable by others,
    /// not even for an instant. Existing files are never overwritten.
    /// </summary>
    public static void WriteNew(string path, string text, UnixFileMode? unixMode = null)
    {
        EnsureNew(path);
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
        };
        if (unixMode is { } mode && !OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = mode;
        }

        using var stream = new FileStream(path, options);
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(text);
    }

    public static SigningKey ReadSigningKey(string path)
    {
        var lines = ReadLines(path);
        if (lines.Count == 0 || lines[0] != SigningKeyHeader)
        {
            throw new SignChainException($"'{path}' is not a SignChain key file.");
        }

        string? algorithm = null, privateKey = null;
        foreach (var line in lines.Skip(1))
        {
            var (key, value) = SplitKeyValue(line);
            switch (key)
            {
                case "algorithm": algorithm = value; break;
                case "private": privateKey = value; break;
                default: throw new SignChainException($"'{path}': unknown field '{key}'.");
            }
        }

        if (algorithm is null || privateKey is null)
        {
            throw new SignChainException($"'{path}' is missing the algorithm or the private key.");
        }

        return SigningKey.Import(SignatureAlgorithms.Parse(algorithm), privateKey);
    }

    public static string MemberLine(Member member) =>
        $"{member.Fingerprint} {SignatureAlgorithms.ToName(member.Algorithm)} {member.PublicKey}";

    public static Member ReadMember(string path)
    {
        var line = ReadLines(path).FirstOrDefault()
                   ?? throw new SignChainException($"'{path}' is empty.");
        var parts = line.Split(' ', 3);
        if (parts.Length != 3)
        {
            throw new SignChainException($"'{path}' is not a member file (expected: fingerprint algorithm public-key).");
        }

        var member = Member.FromPublicKey(SignatureAlgorithms.Parse(parts[1]), parts[2]);
        if (member.Fingerprint != parts[0])
        {
            throw new SignChainException($"'{path}': fingerprint does not match the public key.");
        }
        return member;
    }

    private static List<string> ReadLines(string path)
    {
        if (!File.Exists(path))
        {
            throw new SignChainException($"File not found: '{path}'.");
        }
        return File.ReadAllText(path).Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .Where(line => line.Length > 0)
            .ToList();
    }

    private static (string Key, string Value) SplitKeyValue(string line)
    {
        var separator = line.IndexOf(':');
        if (separator <= 0)
        {
            throw new SignChainException($"Malformed line '{line}'; expected 'key: value'.");
        }
        return (line[..separator].Trim(), line[(separator + 1)..].Trim());
    }

    private static void EnsureNew(string path)
    {
        if (File.Exists(path))
        {
            throw new SignChainException($"'{path}' already exists; refusing to overwrite it.");
        }
    }
}
