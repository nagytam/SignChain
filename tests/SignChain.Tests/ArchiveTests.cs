using System.IO.Compression;
using SignChain;

namespace SignChain.Tests;

[TestClass]
public sealed class ArchiveTests
{
    private TempFolder _folder = null!;
    private SigningKey[] _keys = null!;
    private Block _genesis = null!;

    [TestInitialize]
    public void Setup()
    {
        _folder = new TempFolder();
        _keys = TestData.Keys(5);
        _genesis = TestData.Genesis(TestData.Policy(3, 4, _keys), _keys);
    }

    [TestCleanup]
    public void Cleanup() => _folder.Dispose();

    private string Path(string name) => System.IO.Path.Combine(_folder.Path, name);

    private Chain NewChainWithOneDataBlock()
    {
        var chain = Chain.Create(Path("chain"), _genesis);
        var block = TestData.Stamp(Block.Create(chain.NextIndex, chain.TipHash, "pay 10 to Dana"));
        foreach (var key in _keys.Take(3))
        {
            block.Sign(key);
        }
        chain.Append(block);
        return chain;
    }

    private static List<string> RelativeFiles(string root) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(f => System.IO.Path.GetRelativePath(root, f).Replace(System.IO.Path.DirectorySeparatorChar, '/'))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

    [TestMethod]
    public void Packed_chain_unpacks_to_identical_files_and_verifies()
    {
        var chain = NewChainWithOneDataBlock();
        var archive = Path("chain" + SignChainArchive.FileExtension);

        SignChainArchive.Pack(Path("chain"), archive);
        SignChainArchive.Unpack(archive, Path("restored"));

        CollectionAssert.AreEqual(RelativeFiles(Path("chain")), RelativeFiles(Path("restored")));
        foreach (var file in RelativeFiles(Path("chain")))
        {
            CollectionAssert.AreEqual(
                File.ReadAllBytes(System.IO.Path.Combine(Path("chain"), file)),
                File.ReadAllBytes(System.IO.Path.Combine(Path("restored"), file)));
        }

        var restored = Chain.Open(Path("restored"), chain.GenesisHash);
        Assert.AreEqual(2, restored.Blocks.Count);
        Assert.AreEqual(chain.TipHash, restored.TipHash);
        Assert.IsTrue(restored.Validate().IsValid);
    }

    [TestMethod]
    public void Archive_is_a_zip_file_with_the_marker_and_all_data_files()
    {
        NewChainWithOneDataBlock();
        var archive = Path("chain" + SignChainArchive.FileExtension);
        SignChainArchive.Pack(Path("chain"), archive);

        Assert.IsTrue(File.Exists(archive));
        using var zip = ZipFile.OpenRead(archive);
        var names = zip.Entries.Select(e => e.FullName).ToList();
        CollectionAssert.Contains(names, SignChainArchive.MarkerEntryName);
        CollectionAssert.Contains(names, Chain.ChainFileName);
        CollectionAssert.Contains(names, "blocks/00000000.block");
        CollectionAssert.Contains(names, "blocks/00000001.block");
    }

    [TestMethod]
    public void Journal_of_a_node_is_included_and_restored()
    {
        NewChainWithOneDataBlock();
        File.WriteAllText(Path("journal.txt"), "1 abcdef\n");
        var archive = Path("node" + SignChainArchive.FileExtension);

        SignChainArchive.Pack(_folder.Path, archive);
        Directory.CreateDirectory(Path("restored"));
        SignChainArchive.Unpack(archive, Path("restored"));

        Assert.AreEqual("1 abcdef\n", File.ReadAllText(Path("restored/journal.txt")));
        Assert.IsTrue(File.Exists(Path("restored/chain/" + Chain.ChainFileName)));
    }

    [TestMethod]
    public void Marker_is_not_extracted()
    {
        NewChainWithOneDataBlock();
        var archive = Path("chain" + SignChainArchive.FileExtension);
        SignChainArchive.Pack(Path("chain"), archive);

        SignChainArchive.Unpack(archive, Path("restored"));

        Assert.IsFalse(File.Exists(Path("restored/" + SignChainArchive.MarkerEntryName)));
    }

    [TestMethod]
    public void Pack_requires_the_signchain_extension()
    {
        NewChainWithOneDataBlock();

        Assert.ThrowsExactly<SignChainException>(() => SignChainArchive.Pack(Path("chain"), Path("chain.zip")));
        Assert.IsFalse(File.Exists(Path("chain.zip")));
    }

    [TestMethod]
    public void Pack_never_overwrites_an_existing_archive()
    {
        NewChainWithOneDataBlock();
        var archive = Path("chain" + SignChainArchive.FileExtension);
        File.WriteAllText(archive, "precious");

        Assert.ThrowsExactly<SignChainException>(() => SignChainArchive.Pack(Path("chain"), archive));
        Assert.AreEqual("precious", File.ReadAllText(archive));
    }

    [TestMethod]
    public void Pack_leaves_no_temporary_file_behind()
    {
        NewChainWithOneDataBlock();
        var archive = Path("chain" + SignChainArchive.FileExtension);

        SignChainArchive.Pack(Path("chain"), archive);

        Assert.IsFalse(File.Exists(archive + ".tmp"));
    }

    [TestMethod]
    public void Unpack_refuses_a_non_empty_folder()
    {
        NewChainWithOneDataBlock();
        var archive = Path("chain" + SignChainArchive.FileExtension);
        SignChainArchive.Pack(Path("chain"), archive);
        Directory.CreateDirectory(Path("occupied"));
        File.WriteAllText(Path("occupied/keep.txt"), "keep");

        Assert.ThrowsExactly<SignChainException>(() => SignChainArchive.Unpack(archive, Path("occupied")));
        Assert.AreEqual("keep", File.ReadAllText(Path("occupied/keep.txt")));
    }

    [TestMethod]
    public void Unpack_rejects_a_file_that_is_not_a_zip_archive()
    {
        File.WriteAllText(Path("fake.signchain"), "not a zip");

        var ex = Assert.ThrowsExactly<SignChainException>(() => SignChainArchive.Unpack(Path("fake.signchain"), Path("out")));
        StringAssert.Contains(ex.Message, "not a SignChain archive");
    }

    [TestMethod]
    public void Unpack_rejects_a_zip_without_the_signchain_marker()
    {
        using (var zip = ZipFile.Open(Path("plain.signchain"), ZipArchiveMode.Create))
        {
            zip.CreateEntry("chain.txt").Open().Dispose();
        }

        Assert.ThrowsExactly<SignChainException>(() => SignChainArchive.Unpack(Path("plain.signchain"), Path("out")));
        Assert.IsFalse(Directory.Exists(Path("out")) && Directory.EnumerateFileSystemEntries(Path("out")).Any());
    }

    [TestMethod]
    public void Unpack_rejects_an_unknown_format_version()
    {
        using (var zip = ZipFile.Open(Path("future.signchain"), ZipArchiveMode.Create))
        {
            using var writer = new StreamWriter(zip.CreateEntry(SignChainArchive.MarkerEntryName).Open());
            writer.Write("SIGNCHAIN-ARCHIVE 99\n");
        }

        var ex = Assert.ThrowsExactly<SignChainException>(() => SignChainArchive.Unpack(Path("future.signchain"), Path("out")));
        StringAssert.Contains(ex.Message, "Unsupported");
    }

    [TestMethod]
    public void Unpack_rejects_path_traversal_and_writes_nothing()
    {
        using (var zip = ZipFile.Open(Path("evil.signchain"), ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(zip.CreateEntry(SignChainArchive.MarkerEntryName).Open()))
            {
                writer.Write("SIGNCHAIN-ARCHIVE 1\n");
            }
            using (var writer = new StreamWriter(zip.CreateEntry("ok.txt").Open()))
            {
                writer.Write("fine");
            }
            using (var writer = new StreamWriter(zip.CreateEntry("../escape.txt").Open()))
            {
                writer.Write("escaped");
            }
        }

        Assert.ThrowsExactly<SignChainException>(() => SignChainArchive.Unpack(Path("evil.signchain"), Path("out")));
        Assert.IsFalse(File.Exists(Path("escape.txt")));
        Assert.IsFalse(File.Exists(Path("out/ok.txt")));
    }

    [TestMethod]
    public void Unpack_rejects_absolute_entry_names()
    {
        using (var zip = ZipFile.Open(Path("abs.signchain"), ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(zip.CreateEntry(SignChainArchive.MarkerEntryName).Open()))
            {
                writer.Write("SIGNCHAIN-ARCHIVE 1\n");
            }
            using (var writer = new StreamWriter(zip.CreateEntry("/etc/passwd-like").Open()))
            {
                writer.Write("x");
            }
        }

        Assert.ThrowsExactly<SignChainException>(() => SignChainArchive.Unpack(Path("abs.signchain"), Path("out")));
    }

    [TestMethod]
    public void Pack_of_a_missing_folder_is_rejected()
    {
        Assert.ThrowsExactly<SignChainException>(() =>
            SignChainArchive.Pack(Path("missing"), Path("x" + SignChainArchive.FileExtension)));
    }
}
