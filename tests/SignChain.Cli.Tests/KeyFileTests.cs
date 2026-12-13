using SignChain.Cli;

namespace SignChain.Cli.Tests;

/// <summary>Key files are created private from the start and never overwrite an existing file.</summary>
[TestClass]
public sealed class KeyFileTests
{
    private TempFolder _folder = null!;

    [TestInitialize]
    public void Setup() => _folder = new TempFolder();

    [TestCleanup]
    public void Cleanup() => _folder.Dispose();

    private string File(string name) => Path.Combine(_folder.Path, name);

    private static void Run(params string[] args)
    {
        using var output = new StringWriter();
        Commands.Run(Arguments.Parse(args), output);
    }

    [TestMethod]
    public void Signing_key_is_readable_and_writable_only_by_its_owner()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("File modes are a Unix concept.");
        }

        Run("key", "new", "--algorithm", "ml-dsa-65", "--out", File("k.key"));

        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, System.IO.File.GetUnixFileMode(File("k.key")));
    }

    [TestMethod]
    public void Key_is_not_written_when_the_public_file_already_exists()
    {
        System.IO.File.WriteAllText(File("p.pub"), "existing");

        Assert.Throws<SignChainException>(() =>
            Run("key", "new", "--out", File("k.key"), "--public", File("p.pub")));

        Assert.IsFalse(System.IO.File.Exists(File("k.key")));
        Assert.AreEqual("existing", System.IO.File.ReadAllText(File("p.pub")));
    }

    [TestMethod]
    public void Existing_key_file_is_never_overwritten()
    {
        System.IO.File.WriteAllText(File("k.key"), "keep me");

        Assert.Throws<SignChainException>(() => Run("key", "new", "--out", File("k.key")));

        Assert.AreEqual("keep me", System.IO.File.ReadAllText(File("k.key")));
    }
}
