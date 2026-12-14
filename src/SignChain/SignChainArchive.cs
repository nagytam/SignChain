using System.IO.Compression;
using System.Text;

namespace SignChain;

/// <summary>
/// A single-file container for SignChain data. A <c>.signchain</c> file is a ZIP archive (deflate compressed)
/// holding every file of a SignChain folder: <c>chain.txt</c>, <c>blocks/NNNNNNNN.block</c> and, for a node,
/// <c>journal.txt</c> and its replica. The archive also has a marker entry, <c>signchain.txt</c>, that
/// identifies the format and its version. The marker is not extracted, so unpacking restores the folder exactly.
/// </summary>
public static class SignChainArchive
{
    /// <summary>The file extension of SignChain archives.</summary>
    public const string FileExtension = ".signchain";

    /// <summary>Name of the marker entry at the root of the archive.</summary>
    public const string MarkerEntryName = "signchain.txt";

    /// <summary>First line of the marker entry.</summary>
    public const string FormatHeader = "SIGNCHAIN-ARCHIVE 1";

    /// <summary>Limits applied when unpacking, so a small file cannot expand into an unbounded amount of data.</summary>
    /// <param name="MaxEntries">Most entries an archive may hold.</param>
    /// <param name="MaxUncompressedBytes">Most bytes all entries may hold once decompressed.</param>
    public sealed record UnpackLimits(int MaxEntries, long MaxUncompressedBytes)
    {
        /// <summary>The default: 100,000 entries and 8 GiB, enough for several blocks with payloads of up to 1 GiB each.</summary>
        public static UnpackLimits Default { get; } = new(100_000, 8L * 1024 * 1024 * 1024);
    }

    /// <summary>
    /// Packs every file under <paramref name="sourceDirectory"/> into a new archive at
    /// <paramref name="archivePath"/>. The archive name must end with <c>.signchain</c>, and an existing
    /// file is never overwritten. The archive is written to a temporary file first, so a failure never
    /// leaves a partial archive behind.
    /// </summary>
    public static void Pack(string sourceDirectory, string archivePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(sourceDirectory);
        ArgumentException.ThrowIfNullOrEmpty(archivePath);

        if (!Directory.Exists(sourceDirectory))
        {
            throw new SignChainException($"Folder '{sourceDirectory}' does not exist.");
        }
        if (!archivePath.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase))
        {
            throw new SignChainException($"A SignChain archive must have the '{FileExtension}' extension.");
        }
        if (File.Exists(archivePath))
        {
            throw new SignChainException($"'{archivePath}' already exists; refusing to overwrite it.");
        }

        var source = Path.GetFullPath(sourceDirectory);
        var target = Path.GetFullPath(archivePath);
        var tempPath = target + ".tmp";

        var files = Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
            .Where(f => !string.Equals(Path.GetFullPath(f), tempPath, StringComparison.Ordinal))
            .Select(f => (FullPath: f, EntryName: Path.GetRelativePath(source, f).Replace(Path.DirectorySeparatorChar, '/')))
            .OrderBy(f => f.EntryName, StringComparer.Ordinal)
            .ToList();

        try
        {
            using (var zip = ZipFile.Open(tempPath, ZipArchiveMode.Create))
            {
                var marker = zip.CreateEntry(MarkerEntryName, CompressionLevel.Optimal);
                using (var writer = new StreamWriter(marker.Open(), new UTF8Encoding(false)))
                {
                    writer.Write(FormatHeader + TextFormat.Newline);
                }

                foreach (var file in files)
                {
                    zip.CreateEntryFromFile(file.FullPath, file.EntryName, CompressionLevel.Optimal);
                }
            }

            File.Move(tempPath, target, overwrite: false);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
            throw;
        }
    }

    /// <summary>
    /// Unpacks a SignChain archive into <paramref name="destinationDirectory"/>. The folder is created if
    /// needed, but it must not already contain files. Every entry is checked before anything is written:
    /// entries must be relative paths inside the folder, with no duplicates, and the archive must carry
    /// the SignChain marker.
    /// </summary>
    public static void Unpack(string archivePath, string destinationDirectory) =>
        Unpack(archivePath, destinationDirectory, UnpackLimits.Default);

    /// <summary>
    /// Unpacks like <see cref="Unpack(string, string)"/>, with explicit limits on the entry count and the total
    /// uncompressed size. The sizes are counted while the data is read, not only from the declared sizes.
    /// </summary>
    public static void Unpack(string archivePath, string destinationDirectory, UnpackLimits limits)
    {
        ArgumentException.ThrowIfNullOrEmpty(archivePath);
        ArgumentException.ThrowIfNullOrEmpty(destinationDirectory);
        ArgumentNullException.ThrowIfNull(limits);

        if (!File.Exists(archivePath))
        {
            throw new SignChainException($"File not found: '{archivePath}'.");
        }

        var destination = Path.GetFullPath(destinationDirectory);
        if (Directory.Exists(destination) && Directory.EnumerateFileSystemEntries(destination).Any())
        {
            throw new SignChainException($"Folder '{destinationDirectory}' is not empty; refusing to unpack into it.");
        }

        using var zip = OpenArchive(archivePath);
        ValidateMarker(zip, archivePath);
        if (zip.Entries.Count > limits.MaxEntries)
        {
            throw new SignChainException($"The archive has {zip.Entries.Count} entries; the limit is {limits.MaxEntries}.");
        }
        var entries = PlanEntries(zip, destination);

        var declared = entries.Sum(e => e.Entry.Length);
        if (declared > limits.MaxUncompressedBytes)
        {
            throw new SignChainException($"The archive holds {declared} bytes; the limit is {limits.MaxUncompressedBytes}.");
        }

        Directory.CreateDirectory(destination);
        var total = 0L;
        foreach (var (entry, targetPath) in entries)
        {
            var directory = Path.GetDirectoryName(targetPath);
            if (directory is not null)
            {
                Directory.CreateDirectory(directory);
            }

            using var input = entry.Open();
            using var output = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write);
            total = CopyBounded(input, output, total, limits.MaxUncompressedBytes);
        }
    }

    /// <summary>Copies a stream, failing as soon as the running total of bytes passes the limit.</summary>
    private static long CopyBounded(Stream input, Stream output, long total, long maxTotal)
    {
        var buffer = new byte[81920];
        int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > maxTotal)
            {
                throw new SignChainException($"The archive expands beyond the limit of {maxTotal} bytes.");
            }
            output.Write(buffer, 0, read);
        }
        return total;
    }

    private static ZipArchive OpenArchive(string archivePath)
    {
        try
        {
            return ZipFile.OpenRead(archivePath);
        }
        catch (InvalidDataException)
        {
            throw new SignChainException($"'{archivePath}' is not a SignChain archive.");
        }
    }

    private static void ValidateMarker(ZipArchive zip, string archivePath)
    {
        var marker = zip.GetEntry(MarkerEntryName);
        if (marker is null)
        {
            throw new SignChainException($"'{archivePath}' is not a SignChain archive.");
        }

        using var reader = new StreamReader(marker.Open(), Encoding.UTF8);
        var header = reader.ReadLine();
        if (header != FormatHeader)
        {
            throw new SignChainException($"Unsupported SignChain archive format '{header}'.");
        }
    }

    /// <summary>Checks every entry and returns the files to extract with their target paths.</summary>
    private static List<(ZipArchiveEntry Entry, string TargetPath)> PlanEntries(ZipArchive zip, string destination)
    {
        var planned = new List<(ZipArchiveEntry Entry, string TargetPath)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var prefix = destination.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName;
            if (name == MarkerEntryName)
            {
                continue;
            }
            if (!IsSafeEntryName(name))
            {
                throw new SignChainException($"Unsafe entry name '{name}' in archive.");
            }
            if (!seen.Add(name))
            {
                throw new SignChainException($"Duplicate entry '{name}' in archive.");
            }

            var targetPath = Path.GetFullPath(Path.Combine(destination, name.Replace('/', Path.DirectorySeparatorChar)));
            if (!targetPath.StartsWith(prefix, StringComparison.Ordinal))
            {
                throw new SignChainException($"Entry '{name}' would be written outside the target folder.");
            }

            // Directory entries carry no data; their folders are created when their files are written.
            if (name.EndsWith('/'))
            {
                continue;
            }
            planned.Add((entry, targetPath));
        }
        return planned;
    }

    private static bool IsSafeEntryName(string name)
    {
        if (name.Length == 0 || name.StartsWith('/') || name.Contains('\\') || name.Contains(':'))
        {
            return false;
        }

        var segments = name.TrimEnd('/').Split('/');
        return segments.All(s => s.Length > 0 && s != "." && s != "..");
    }
}
