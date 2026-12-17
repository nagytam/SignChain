using System.IO.Compression;
using Microsoft.Extensions.Logging.Abstractions;
using SignChain.Web.Services;

namespace SignChain.Web.Tests;

[TestClass]
public class ChainWorkspaceArchiveTests
{
    private static readonly SizeLimits Limits = new(Block.MaxPayloadBytes, SizeLimits.DefaultChainMaxUncompressedBytes);

    private static async Task<(ChainWorkspace Workspace, string Genesis)> CreateChainAsync(string fileName)
    {
        var workspace = new ChainWorkspace(NullLogger<ChainWorkspace>.Instance, new LocalTimestampAuthority(), Limits);
        var keys = Enumerable.Range(0, 3).Select(_ => SigningKey.Generate()).ToArray();
        var policy = new SigningPolicy(2, 3, keys.Select(k => k.Member));
        var chain = await workspace.CreateNewAsync(fileName, policy, ChainRules.Default, keys);
        return (workspace, chain.GenesisHash);
    }

    [TestMethod]
    public async Task ExportedArchiveHasTheMarkerFirstAndUnpacksWithTheLibrary()
    {
        var (workspace, genesis) = await CreateChainAsync("demo");
        using var workspaceDisposer = workspace;
        using var exported = workspace.ExportArchive();

        using (var zip = new ZipArchive(exported, ZipArchiveMode.Read, leaveOpen: true))
        {
            Assert.AreEqual(SignChainArchive.MarkerEntryName, zip.Entries[0].FullName);
        }
        exported.Position = 0;

        var path = Path.Combine(Path.GetTempPath(), "signchain-web-test-" + Guid.NewGuid().ToString("N") + ".signchain");
        try
        {
            await File.WriteAllBytesAsync(path, exported.ToArray());
            var restored = Path.Combine(Path.GetTempPath(), "signchain-web-restored-" + Guid.NewGuid().ToString("N"));
            try
            {
                SignChainArchive.Unpack(path, restored);
                var chain = Chain.Open(restored, genesis);
                Assert.AreEqual(1, chain.Blocks.Count);
            }
            finally
            {
                if (Directory.Exists(restored))
                {
                    Directory.Delete(restored, recursive: true);
                }
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task OpensArchivesWithAndWithoutTheMarker()
    {
        var (workspace, genesis) = await CreateChainAsync("demo");
        using (workspace)
        {
            using var exported = workspace.ExportArchive();
            var reopened = new ChainWorkspace(NullLogger<ChainWorkspace>.Instance, new LocalTimestampAuthority(), Limits);
            using (reopened)
            {
                var chain = reopened.OpenArchive(exported, "demo.signchain", genesis);
                Assert.AreEqual(1, chain.Blocks.Count);
            }

            // A file written before the marker was added has no signchain.txt entry, and still opens.
            var legacy = new MemoryStream();
            using (var source = new ZipArchive(exported, ZipArchiveMode.Read, leaveOpen: true))
            using (var target = new ZipArchive(legacy, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var entry in source.Entries.Where(e => e.FullName != SignChainArchive.MarkerEntryName))
                {
                    var copy = target.CreateEntry(entry.FullName);
                    using var input = entry.Open();
                    using var output = copy.Open();
                    input.CopyTo(output);
                }
            }
            legacy.Position = 0;
            var legacyWorkspace = new ChainWorkspace(NullLogger<ChainWorkspace>.Instance, new LocalTimestampAuthority(), Limits);
            using (legacyWorkspace)
            {
                Assert.AreEqual(1, legacyWorkspace.OpenArchive(legacy, "legacy.signchain", genesis).Blocks.Count);
            }
        }
    }
}
