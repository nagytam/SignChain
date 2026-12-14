using System.IO.Compression;
using System.Text;

namespace SignChain.Web.Services;

/// <summary>
/// Private signing keys as <c>.signkey</c> text files. A key file holds one member's private key, so it
/// stays outside the chain: a signer uploads it only when signing a block.
/// </summary>
public static class KeyFiles
{
    public const string FileExtension = ".signkey";
    private const string Header = "SIGNCHAIN-KEY 1";

    public static string Format(SigningKey key) =>
        string.Join('\n',
            Header,
            $"algorithm: {SignatureAlgorithms.ToName(key.Algorithm)}",
            $"fingerprint: {key.Member.Fingerprint}",
            $"private: {key.ExportPrivateKey()}") + "\n";

    public static SigningKey Parse(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0 || lines[0] != Header)
        {
            throw new SignChainException("This is not a SignChain key file.");
        }

        string? algorithm = null, fingerprint = null, privateKey = null;
        foreach (var line in lines.Skip(1))
        {
            var colon = line.IndexOf(':');
            if (colon < 0)
            {
                throw new SignChainException($"Malformed key file line '{line}'.");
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

        if (algorithm is null || fingerprint is null || privateKey is null)
        {
            throw new SignChainException("Key file must define algorithm, fingerprint and private.");
        }

        var key = SigningKey.Import(SignatureAlgorithms.Parse(algorithm), privateKey);
        if (key.Member.Fingerprint != fingerprint)
        {
            key.Dispose();
            throw new SignChainException("Key file fingerprint does not match its private key.");
        }
        return key;
    }

    /// <summary>The file name a key is saved under: <c>&lt;fingerprint&gt;.signkey</c>.</summary>
    public static string FileName(SigningKey key) => key.Member.Fingerprint + FileExtension;

    /// <summary>The bytes of one <c>.signkey</c> file, UTF-8 without a byte order mark.</summary>
    public static byte[] FileBytes(SigningKey key) => new UTF8Encoding(false).GetBytes(Format(key));

    /// <summary>Packs keys into a ZIP archive with one <c>&lt;fingerprint&gt;.signkey</c> entry per key.</summary>
    public static byte[] ZipKeys(IEnumerable<SigningKey> keys)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var key in keys)
            {
                var entry = zip.CreateEntry(FileName(key), CompressionLevel.Optimal);
                using var entryStream = entry.Open();
                entryStream.Write(FileBytes(key));
            }
        }
        return stream.ToArray();
    }
}
