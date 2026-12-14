using Microsoft.JSInterop;

namespace SignChain.Web.Services;

/// <summary>
/// Keeps private signing keys in the browser's local storage, as an alternative to downloading them.
/// Each key is stored as its <c>.signkey</c> text under its fingerprint. Local storage belongs to this
/// browser profile and origin only; it is not part of any <c>.signchain</c> file.
/// </summary>
/// <remarks>
/// Any script running on the page can read local storage, so the keys are only as safe as the page.
/// The user chooses this storage explicitly, and the UI says so.
/// </remarks>
public sealed class BrowserKeyStore(IJSRuntime js)
{
    /// <summary>The fingerprints of the keys stored in this browser, in storage order.</summary>
    public async Task<IReadOnlyList<string>> ListAsync() =>
        await js.InvokeAsync<string[]>("signchainKeysList");

    /// <summary>
    /// Stores one key file under its fingerprint, replacing an earlier copy of the same key.
    /// <paramref name="keyFileText"/> is the text of a <c>.signkey</c> file, as <see cref="KeyFiles.Format"/> writes it.
    /// </summary>
    public Task SaveAsync(string fingerprint, string keyFileText) =>
        js.InvokeVoidAsync("signchainKeySet", fingerprint, keyFileText).AsTask();

    /// <summary>Reads a stored key back. Returns null when no key with that fingerprint is stored.</summary>
    public async Task<SigningKey?> LoadAsync(string fingerprint)
    {
        var text = await js.InvokeAsync<string?>("signchainKeyGet", fingerprint);
        return text is null ? null : KeyFiles.Parse(text);
    }

    /// <summary>Removes a stored key from this browser.</summary>
    public Task RemoveAsync(string fingerprint) =>
        js.InvokeVoidAsync("signchainKeyRemove", fingerprint).AsTask();
}
