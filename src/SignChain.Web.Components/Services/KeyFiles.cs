using System.IO.Compression;
using System.Text;

namespace SignChain.Web.Services;

/// <summary>
/// Private signing keys as <c>.signkey</c> text files. The format is the library's <see cref="SignChain.KeyFile"/>,
/// shared with the command-line and desktop apps. A key file holds one member's private key, so it
/// stays outside the chain: a signer uploads it only when signing a block.
/// </summary>
public static class KeyFiles
{
    public const string FileExtension = KeyFile.FileExtension;

    public static string Format(SigningKey key) => KeyFile.Format(key);

    public static SigningKey Parse(string text) => KeyFile.Parse(text);

    /// <summary>The file name a key is saved under: <c>&lt;fingerprint&gt;.signkey</c>.</summary>
    public static string FileName(SigningKey key) => KeyFile.FileName(key);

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
