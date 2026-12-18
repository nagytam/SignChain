namespace SignChain;

/// <summary>
/// The text formats of SignChain keys, shared by the command-line tool, the browser app and the desktop app.
/// </summary>
/// <remarks>
/// A signing key file (<c>.signkey</c>) holds one member's private key in plain text, so it must be kept
/// private and stays outside the chain. A member line (<c>fingerprint algorithm public-key</c>) holds only
/// the public half and is what a policy names as a member.
/// </remarks>
public static class KeyFile
{
    /// <summary>Extension of a signing key file.</summary>
    public const string FileExtension = ".signkey";

    /// <summary>First line of a signing key file.</summary>
    public const string Header = "SIGNCHAIN-KEY 1";

    /// <summary>The text of a signing key file: header, algorithm, fingerprint and the PKCS#8 private key.</summary>
    public static string Format(SigningKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return string.Join('\n',
            Header,
            $"algorithm: {SignatureAlgorithms.ToName(key.Algorithm)}",
            $"fingerprint: {key.Member.Fingerprint}",
            $"private: {key.ExportPrivateKey()}") + "\n";
    }

    /// <summary>
    /// Reads a signing key file. The fingerprint line is optional (older files omit it); when it is present it
    /// must match the private key. The caller disposes the returned key.
    /// </summary>
    public static SigningKey Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0 || lines[0].Trim() != Header)
        {
            throw new SignChainException("This is not a SignChain key file.");
        }

        string? algorithm = null, fingerprint = null, privateKey = null;
        foreach (var line in lines.Skip(1))
        {
            var colon = line.IndexOf(':');
            if (colon < 0)
            {
                throw new SignChainException($"Malformed key file line '{line}'; expected 'key: value'.");
            }

            var value = line[(colon + 1)..].Trim();
            switch (line[..colon].Trim())
            {
                case "algorithm": algorithm = value; break;
                case "fingerprint": fingerprint = value; break;
                case "private": privateKey = value; break;
                default: throw new SignChainException($"Unknown key file field '{line[..colon].Trim()}'.");
            }
        }

        if (algorithm is null || privateKey is null)
        {
            throw new SignChainException("Key file must define algorithm and private.");
        }

        var key = SigningKey.Import(SignatureAlgorithms.Parse(algorithm), privateKey);
        if (fingerprint is not null && key.Member.Fingerprint != fingerprint)
        {
            key.Dispose();
            throw new SignChainException("Key file fingerprint does not match its private key.");
        }
        return key;
    }

    /// <summary>The file name a key is saved under: <c>&lt;fingerprint&gt;.signkey</c>.</summary>
    public static string FileName(SigningKey key) => key.Member.Fingerprint + FileExtension;

    /// <summary>The member line of a member: <c>fingerprint algorithm public-key</c>.</summary>
    public static string MemberLine(Member member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return $"{member.Fingerprint} {SignatureAlgorithms.ToName(member.Algorithm)} {member.PublicKey}";
    }

    /// <summary>Reads a member line written by <see cref="MemberLine"/>. The fingerprint must match the public key.</summary>
    public static Member ParseMemberLine(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var parts = line.Trim().Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3)
        {
            throw new SignChainException("A member line has three parts: fingerprint, algorithm and public key.");
        }

        var member = Member.FromPublicKey(SignatureAlgorithms.Parse(parts[1]), parts[2]);
        if (member.Fingerprint != parts[0])
        {
            throw new SignChainException($"The fingerprint {parts[0]} does not match its public key.");
        }
        return member;
    }
}
