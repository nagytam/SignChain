using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace SignChain.Web.Services;

/// <summary>
/// The chain open in the browser. A <c>.signchain</c> file is a ZIP archive that holds the chain folder:
/// <c>chain.txt</c> and <c>blocks/NNNNNNNN.block</c>. The library works on folders, so the archive is
/// unpacked into a folder of the browser's file system while the chain is open, and re-packed on download.
/// Private keys are never stored in the archive.
/// </summary>
public sealed partial class ChainWorkspace(ILogger<ChainWorkspace> logger, ITimestampAuthority timestamps,
    SizeLimits limits) : IDisposable
{
    public const string FileExtension = ".signchain";

    /// <summary>Most entries an opened file may hold. The browser keeps the whole chain in memory.</summary>
    public const int MaxEntries = 100_000;

    /// <summary>Entries a SignChain file may hold: the chain file, its blocks and its payloads, which are named by digest.</summary>
    [GeneratedRegex(@"^(chain\.txt|blocks/\d+\.block|payloads/[0-9a-f]{64}\.bin)$")]
    private static partial Regex AllowedEntry();

    private string? _directory;

    /// <summary>The authority that timestamps every block before it is appended.</summary>
    public ITimestampAuthority Timestamps { get; } = timestamps;

    /// <summary>The open chain, or null when none is open.</summary>
    public Chain? Current { get; private set; }

    /// <summary>The file name the chain is saved under.</summary>
    public string FileName { get; private set; } = "chain" + FileExtension;

    /// <summary>True while the open chain has changes that have not been downloaded yet.</summary>
    public bool HasUnsavedChanges { get; private set; }

    /// <summary>Records that the open chain changed since it was last downloaded.</summary>
    public void MarkChanged() => HasUnsavedChanges = true;

    /// <summary>Records that the open chain was downloaded, so closing it loses nothing.</summary>
    public void MarkSaved() => HasUnsavedChanges = false;

    /// <summary>Creates a chain from a genesis block signed by <paramref name="signers"/>, timestamps it and opens it.</summary>
    public async Task<Chain> CreateNewAsync(string fileName, SigningPolicy policy, ChainRules rules,
        IEnumerable<SigningKey> signers)
    {
        var genesis = SignChain.Chain.CreateGenesis(policy, rules, signers);
        await genesis.StampAsync(Timestamps);
        var directory = NewDirectory();
        try
        {
            var chain = SignChain.Chain.Create(directory, genesis);
            Use(chain, directory, fileName);
            // A new chain exists only in the browser until it is downloaded.
            HasUnsavedChanges = true;
            logger.LogInformation("Created chain {FileName} with genesis {Hash}", FileName, chain.GenesisHash);
            return chain;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not create chain {FileName}", fileName);
            DeleteDirectory(directory);
            throw;
        }
    }

    /// <summary>
    /// Unpacks and validates a <c>.signchain</c> archive, then opens it. If <paramref name="expectedGenesisHash"/>
    /// is given, the chain must start from that genesis block; otherwise any valid chain is accepted.
    /// </summary>
    public Chain OpenArchive(Stream archive, string fileName, string? expectedGenesisHash = null)
    {
        var directory = NewDirectory();
        try
        {
            ExtractArchive(archive, directory);
            var chain = SignChain.Chain.Open(directory, expectedGenesisHash);
            Use(chain, directory, fileName);
            logger.LogInformation("Opened archive {FileName} with {Blocks} block(s)", FileName, chain.Blocks.Count);
            return chain;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not open archive {FileName}", fileName);
            DeleteDirectory(directory);
            throw;
        }
    }

    /// <summary>
    /// Packs the current chain folder into a <c>.signchain</c> archive. The returned stream is positioned at
    /// its start; the caller takes ownership and disposes it. The archive is not copied into another buffer.
    /// </summary>
    public MemoryStream ExportArchive()
    {
        if (_directory is null)
        {
            throw new InvalidOperationException("No chain is open.");
        }

        var stream = new MemoryStream();
        var root = Path.GetFullPath(_directory);
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(f => (FullPath: f, EntryName: Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/')))
            .OrderBy(f => f.EntryName, StringComparer.Ordinal)
            .ToList();

        // Same layout as SignChainArchive.Pack: the marker entry first, then the chain files in name order.
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var marker = zip.CreateEntry(SignChainArchive.MarkerEntryName, CompressionLevel.Fastest);
            using (var writer = new StreamWriter(marker.Open(), new UTF8Encoding(false)))
            {
                writer.Write(SignChainArchive.FormatHeader + "\n");
            }
            foreach (var file in files)
            {
                zip.CreateEntryFromFile(file.FullPath, file.EntryName, CompressionLevel.Fastest);
            }
        }
        stream.Position = 0;
        logger.LogInformation("Exported chain {FileName} ({Bytes} bytes)", FileName, stream.Length);
        return stream;
    }

    /// <summary>Closes the open chain and removes its working folder.</summary>
    public void Close()
    {
        if (_directory is not null)
        {
            DeleteDirectory(_directory);
        }
        _directory = null;
        Current = null;
        HasUnsavedChanges = false;
    }

    public void Dispose() => Close();

    private void Use(Chain chain, string directory, string fileName)
    {
        if (_directory is not null && _directory != directory)
        {
            DeleteDirectory(_directory);
        }

        _directory = directory;
        Current = chain;
        // A file that was just opened matches the copy on disk.
        HasUnsavedChanges = false;
        FileName = fileName.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase)
            ? fileName
            : fileName + FileExtension;
    }

    private void ExtractArchive(Stream archive, string directory)
    {
        using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);
        if (zip.Entries.Count > MaxEntries)
        {
            throw new SignChainException($"The file has {zip.Entries.Count} entries; the limit is {MaxEntries}.");
        }
        if (zip.Entries.Sum(e => e.Length) > limits.ChainMaxUncompressedBytes)
        {
            throw new SignChainException("The file expands beyond the browser limit of " +
                                         SizeLimits.Describe(limits.ChainMaxUncompressedBytes) + ".");
        }

        var root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        var hasChain = false;
        var total = 0L;

        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            if (name.EndsWith('/'))
            {
                continue;
            }

            if (name == SignChainArchive.MarkerEntryName)
            {
                // The marker names the format. Files written before the marker was added have none, and are still accepted.
                using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
                if (reader.ReadLine() != SignChainArchive.FormatHeader)
                {
                    throw new SignChainException("Unsupported signchain file format.");
                }
                continue;
            }

            if (!AllowedEntry().IsMatch(name))
            {
                throw new SignChainException($"Unexpected entry '{name}' in the signchain file.");
            }

            var target = Path.GetFullPath(Path.Combine(directory, name));
            if (!target.StartsWith(root, StringComparison.Ordinal))
            {
                throw new SignChainException($"Entry '{name}' points outside the chain.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using (var input = entry.Open())
            using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
            {
                // Count the bytes as they are read: the declared size in the file can be wrong.
                var buffer = new byte[81920];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > limits.ChainMaxUncompressedBytes)
                    {
                        throw new SignChainException("The file expands beyond the browser limit.");
                    }
                    output.Write(buffer, 0, read);
                }
            }
            hasChain |= name == Chain.ChainFileName;
        }

        if (!hasChain)
        {
            throw new SignChainException("The file does not contain a chain.txt.");
        }
    }

    private static string NewDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "signchain-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
