using System.Text;
using Microsoft.JSInterop;

namespace SignChain.Web.Services;

/// <summary>
/// Keeps private signing keys in the browser's local storage, encrypted with a passphrase, as an alternative to
/// downloading them. Each key is stored under its fingerprint. Local storage belongs to this browser profile and
/// origin only; it is not part of any <c>.signchain</c> file.
/// </summary>
/// <remarks>
/// The encryption (PBKDF2-SHA256 and AES-256-GCM) runs in <c>keystore.js</c>. A script on the page can still read
/// a key while it is unlocked, and the passphrase is held in memory while it is typed and used. Without the
/// passphrase, a stored key is not usable. A key stored by an earlier version as plain text is encrypted the first
/// time it is used.
/// </remarks>
public sealed class BrowserKeyStore(IJSRuntime js)
{
    /// <summary>The shortest passphrase accepted for a key.</summary>
    public const int MinPassphraseLength = 12;

    /// <summary>The first line of a key file, which is how an unencrypted key stored by an earlier version starts.</summary>
    private const string PlainKeyPrefix = "SIGNCHAIN-KEY";

    /// <summary>The fingerprints of the keys stored in this browser, in storage order.</summary>
    public async Task<IReadOnlyList<string>> ListAsync() =>
        await js.InvokeAsync<string[]>("signchainKeysList");

    /// <summary>
    /// Checks a passphrase chosen for a new key. The passphrase must be at least <see cref="MinPassphraseLength"/>
    /// characters and must match its confirmation. Returns null when it is acceptable.
    /// </summary>
    public static PassphraseProblem? CheckNewPassphrase(string passphrase, string confirmation)
    {
        ArgumentNullException.ThrowIfNull(passphrase);
        ArgumentNullException.ThrowIfNull(confirmation);

        if (passphrase.Length < MinPassphraseLength)
        {
            return PassphraseProblem.TooShort;
        }
        return string.Equals(passphrase, confirmation, StringComparison.Ordinal) ? null : PassphraseProblem.Mismatch;
    }

    /// <summary>
    /// Stores one key file under its fingerprint, encrypted with <paramref name="passphrase"/>, replacing an earlier
    /// copy of the same key. <paramref name="keyFileText"/> is the text of a <c>.signkey</c> file, as
    /// <see cref="KeyFiles.Format"/> writes it.
    /// </summary>
    /// <exception cref="KeyPassphraseException">The passphrase is too short.</exception>
    public async Task SaveAsync(string fingerprint, string keyFileText, string passphrase)
    {
        ArgumentNullException.ThrowIfNull(keyFileText);
        RequireAcceptable(passphrase);

        var box = await js.InvokeAsync<string>("signchainKeyEncrypt", Normalize(passphrase), fingerprint, keyFileText);
        await js.InvokeVoidAsync("signchainKeySet", fingerprint, box);
    }

    /// <summary>
    /// Reads a stored key back with its passphrase. Returns null when no key with that fingerprint is stored.
    /// A key stored as plain text by an earlier version is read as it is, and then stored encrypted with
    /// <paramref name="passphrase"/>.
    /// </summary>
    /// <exception cref="KeyPassphraseException">The passphrase is wrong, or a plain-text key needs a passphrase that is too short.</exception>
    public async Task<SigningKey?> LoadAsync(string fingerprint, string passphrase)
    {
        ArgumentNullException.ThrowIfNull(passphrase);
        var stored = await js.InvokeAsync<string?>("signchainKeyGet", fingerprint);
        if (stored is null)
        {
            return null;
        }

        if (stored.StartsWith(PlainKeyPrefix, StringComparison.Ordinal))
        {
            RequireAcceptable(passphrase);
            var plain = KeyFiles.Parse(stored);
            try
            {
                await SaveAsync(fingerprint, stored, passphrase);
            }
            catch
            {
                plain.Dispose();
                throw;
            }
            return plain;
        }

        var text = await js.InvokeAsync<string?>("signchainKeyDecrypt", Normalize(passphrase), fingerprint, stored);
        if (text is null)
        {
            throw new KeyPassphraseException(PassphraseProblem.WrongPassphrase);
        }
        return KeyFiles.Parse(text);
    }

    /// <summary>Removes a stored key from this browser. No passphrase is needed.</summary>
    public Task RemoveAsync(string fingerprint) =>
        js.InvokeVoidAsync("signchainKeyRemove", fingerprint).AsTask();

    private static void RequireAcceptable(string passphrase)
    {
        if (passphrase.Length < MinPassphraseLength)
        {
            throw new KeyPassphraseException(PassphraseProblem.TooShort);
        }
    }

    /// <summary>The passphrase in one Unicode form, so the same text always gives the same key.</summary>
    private static string Normalize(string passphrase) => passphrase.Normalize(NormalizationForm.FormC);
}

/// <summary>What is wrong with a passphrase, or that it does not open a stored key.</summary>
public enum PassphraseProblem
{
    /// <summary>Shorter than <see cref="BrowserKeyStore.MinPassphraseLength"/>.</summary>
    TooShort,

    /// <summary>The passphrase and its confirmation differ.</summary>
    Mismatch,

    /// <summary>The passphrase does not open the stored key.</summary>
    WrongPassphrase,
}

/// <summary>A passphrase problem. <see cref="Problem"/> says which, so the page can show the matching text.</summary>
public sealed class KeyPassphraseException(PassphraseProblem problem)
    : SignChainException(problem.ToString())
{
    public PassphraseProblem Problem { get; } = problem;
}

/// <summary>The text that explains a passphrase problem, in the app's language.</summary>
public static class KeyPassphraseMessages
{
    public static string Describe(this KeyPassphraseException exception, Localizer localizer) => exception.Problem switch
    {
        PassphraseProblem.TooShort => localizer.Format("keys.passphraseTooShort", BrowserKeyStore.MinPassphraseLength),
        PassphraseProblem.Mismatch => localizer["keys.passphraseMismatch"],
        _ => localizer["keys.wrongPassphrase"],
    };

    /// <summary>The text for a new passphrase that is not acceptable, or null when it is.</summary>
    public static string? DescribeNew(string passphrase, string confirmation, Localizer localizer) =>
        BrowserKeyStore.CheckNewPassphrase(passphrase, confirmation) switch
        {
            null => null,
            PassphraseProblem.TooShort => localizer.Format("keys.passphraseTooShort", BrowserKeyStore.MinPassphraseLength),
            _ => localizer["keys.passphraseMismatch"],
        };
}
