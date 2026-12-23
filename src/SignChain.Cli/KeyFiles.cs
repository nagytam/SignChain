using System.Text;
using SignChain.Yubico;

namespace SignChain.Cli;

/// <summary>
/// File handling for key files. The text formats are the library's <see cref="KeyFile"/>, the same ones the
/// browser and desktop apps read and write. A signing key file holds the private key in plain text, so it is
/// created with owner-only permissions.
/// </summary>
internal static class KeyFiles
{
    public static void WriteSigningKey(string path, SigningKey key) =>
        WriteNew(path, KeyFile.Format(key), UnixFileMode.UserRead | UnixFileMode.UserWrite);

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

    /// <summary>
    /// Reads a signing key from a key file, or opens a key on a YubiKey when the reference is <c>yubikey:&lt;slot&gt;</c>.
    /// The caller disposes the key, which ends a YubiKey session.
    /// </summary>
    public static SigningKey ReadSigningKey(string path)
    {
        if (YubiKeySlot.IsReference(path))
        {
            return OpenYubiKey(path);
        }

        var text = ReadText(path);
        try
        {
            return KeyFile.Parse(text);
        }
        catch (SignChainException ex)
        {
            throw new SignChainException($"'{path}': {ex.Message}", ex);
        }
    }

    private static SigningKey OpenYubiKey(string reference)
    {
        // Check the slot before touching the device, so a typo fails without a PIN prompt.
        YubiKeySlot.ParseReference(reference);
        var signer = YubiKeyPivSigner.Open(reference[YubiKeySlot.Prefix.Length..], ReadPin);
        try
        {
            return SigningKey.FromDevice(signer);
        }
        catch
        {
            signer.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Asks for the PIV PIN without echoing it. Returns null when the user cancels. With redirected input the
    /// PIN is read as one line.
    /// </summary>
    private static string? ReadPin()
    {
        Console.Error.Write("YubiKey PIV PIN: ");
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine();
        }

        var pin = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }
            if (key.Key == ConsoleKey.Escape || (key.Modifiers.HasFlag(ConsoleModifiers.Control) && key.Key == ConsoleKey.C))
            {
                Console.Error.WriteLine();
                return null;
            }
            if (key.Key == ConsoleKey.Backspace)
            {
                if (pin.Length > 0)
                {
                    pin.Length--;
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                pin.Append(key.KeyChar);
            }
        }
        Console.Error.WriteLine();
        return pin.ToString();
    }

    public static string MemberLine(Member member) => KeyFile.MemberLine(member);

    public static Member ReadMember(string path)
    {
        var line = ReadText(path).Split('\n')
                       .Select(l => l.Trim())
                       .FirstOrDefault(l => l.Length > 0)
                   ?? throw new SignChainException($"'{path}' is empty.");
        try
        {
            return KeyFile.ParseMemberLine(line);
        }
        catch (SignChainException ex)
        {
            throw new SignChainException($"'{path}' is not a member file: {ex.Message}", ex);
        }
    }

    private static string ReadText(string path)
    {
        if (!File.Exists(path))
        {
            throw new SignChainException($"File not found: '{path}'.");
        }
        return File.ReadAllText(path);
    }

    private static void EnsureNew(string path)
    {
        if (File.Exists(path))
        {
            throw new SignChainException($"'{path}' already exists; refusing to overwrite it.");
        }
    }
}
