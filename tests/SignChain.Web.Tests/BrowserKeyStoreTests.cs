using System.Security.Cryptography;
using System.Text;
using Microsoft.JSInterop;
using SignChain.Web.Services;

namespace SignChain.Web.Tests;

/// <summary>
/// Tests the key store's logic against a fake of the browser's script functions. The encryption itself runs in
/// keystore.js and is checked separately; the fake only keeps the same shape: a box that opens with the right
/// passphrase and fingerprint, and nothing else.
/// </summary>
[TestClass]
public class BrowserKeyStoreTests
{
    private const string Passphrase = "correct horse battery staple";

    [TestMethod]
    public void New_passphrase_must_be_long_enough_and_match_its_confirmation()
    {
        Assert.AreEqual(PassphraseProblem.TooShort, BrowserKeyStore.CheckNewPassphrase("short", "short"));
        Assert.AreEqual(PassphraseProblem.Mismatch, BrowserKeyStore.CheckNewPassphrase(Passphrase, Passphrase + "!"));
        Assert.IsNull(BrowserKeyStore.CheckNewPassphrase(Passphrase, Passphrase));
    }

    [TestMethod]
    public async Task A_saved_key_is_stored_encrypted_and_opens_with_its_passphrase()
    {
        var js = new FakeJs();
        var store = new BrowserKeyStore(js);
        using var key = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);

        await store.SaveAsync(key.Member.Fingerprint, KeyFiles.Format(key), Passphrase);

        var stored = js.Store[key.Member.Fingerprint];
        Assert.IsFalse(stored.Contains("SIGNCHAIN-KEY", StringComparison.Ordinal), "the stored value must not be a key file");
        Assert.IsFalse(stored.Contains(key.ExportPrivateKey(), StringComparison.Ordinal), "the private key must not appear in clear");

        using var loaded = await store.LoadAsync(key.Member.Fingerprint, Passphrase);
        Assert.IsNotNull(loaded);
        Assert.AreEqual(key.Member.Fingerprint, loaded.Member.Fingerprint);
    }

    [TestMethod]
    public async Task A_wrong_passphrase_does_not_open_a_key()
    {
        var js = new FakeJs();
        var store = new BrowserKeyStore(js);
        using var key = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);
        await store.SaveAsync(key.Member.Fingerprint, KeyFiles.Format(key), Passphrase);

        var error = await Assert.ThrowsExactlyAsync<KeyPassphraseException>(() =>
            store.LoadAsync(key.Member.Fingerprint, "a different passphrase"));
        Assert.AreEqual(PassphraseProblem.WrongPassphrase, error.Problem);
    }

    [TestMethod]
    public async Task A_stored_box_does_not_open_under_another_fingerprint()
    {
        var js = new FakeJs();
        var store = new BrowserKeyStore(js);
        using var key = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);
        await store.SaveAsync(key.Member.Fingerprint, KeyFiles.Format(key), Passphrase);

        js.Store["moved-to-another-fingerprint"] = js.Store[key.Member.Fingerprint];
        await Assert.ThrowsExactlyAsync<KeyPassphraseException>(() =>
            store.LoadAsync("moved-to-another-fingerprint", Passphrase));
    }

    [TestMethod]
    public async Task Saving_with_a_short_passphrase_is_refused_and_stores_nothing()
    {
        var js = new FakeJs();
        var store = new BrowserKeyStore(js);
        using var key = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);

        var error = await Assert.ThrowsExactlyAsync<KeyPassphraseException>(() =>
            store.SaveAsync(key.Member.Fingerprint, KeyFiles.Format(key), "short"));
        Assert.AreEqual(PassphraseProblem.TooShort, error.Problem);
        Assert.IsFalse(js.Store.ContainsKey(key.Member.Fingerprint));
    }

    [TestMethod]
    public async Task A_plain_text_key_from_an_earlier_version_is_encrypted_when_it_is_used()
    {
        var js = new FakeJs();
        var store = new BrowserKeyStore(js);
        using var key = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);
        js.Store[key.Member.Fingerprint] = KeyFiles.Format(key);

        using (var used = await store.LoadAsync(key.Member.Fingerprint, Passphrase))
        {
            Assert.AreEqual(key.Member.Fingerprint, used!.Member.Fingerprint);
        }

        Assert.IsFalse(js.Store[key.Member.Fingerprint].StartsWith("SIGNCHAIN-KEY", StringComparison.Ordinal));
        using var again = await store.LoadAsync(key.Member.Fingerprint, Passphrase);
        Assert.IsNotNull(again);
    }

    [TestMethod]
    public async Task A_plain_text_key_is_left_alone_when_the_passphrase_is_too_short()
    {
        var js = new FakeJs();
        var store = new BrowserKeyStore(js);
        using var key = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);
        var plain = KeyFiles.Format(key);
        js.Store[key.Member.Fingerprint] = plain;

        await Assert.ThrowsExactlyAsync<KeyPassphraseException>(() => store.LoadAsync(key.Member.Fingerprint, "short"));
        Assert.AreEqual(plain, js.Store[key.Member.Fingerprint]);
    }

    [TestMethod]
    public async Task Removing_a_key_needs_no_passphrase()
    {
        var js = new FakeJs();
        var store = new BrowserKeyStore(js);
        using var key = SigningKey.Generate(SignatureAlgorithm.EcdsaP256);
        await store.SaveAsync(key.Member.Fingerprint, KeyFiles.Format(key), Passphrase);

        await store.RemoveAsync(key.Member.Fingerprint);

        CollectionAssert.DoesNotContain((await store.ListAsync()).ToList(), key.Member.Fingerprint);
        Assert.IsNull(await store.LoadAsync(key.Member.Fingerprint, Passphrase));
    }

    /// <summary>Stands in for keystore.js. A box is the text in base64, tagged with a hash of the passphrase and fingerprint.</summary>
    private sealed class FakeJs : IJSRuntime
    {
        public Dictionary<string, string> Store { get; } = new(StringComparer.Ordinal);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            Dispatch<TValue>(identifier, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            Dispatch<TValue>(identifier, args);

        private ValueTask<TValue> Dispatch<TValue>(string identifier, object?[]? args)
        {
            object? result = identifier switch
            {
                "signchainKeysList" => Store.Keys.Order(StringComparer.Ordinal).ToArray(),
                "signchainKeyGet" => Store.TryGetValue((string)args![0]!, out var stored) ? stored : null,
                "signchainKeySet" => Set((string)args![0]!, (string)args[1]!),
                "signchainKeyRemove" => Remove((string)args![0]!),
                "signchainKeyEncrypt" => Encrypt((string)args![0]!, (string)args[1]!, (string)args[2]!),
                "signchainKeyDecrypt" => Decrypt((string)args![0]!, (string)args[1]!, (string)args[2]!),
                _ => throw new InvalidOperationException("Unexpected script function " + identifier),
            };
            return ValueTask.FromResult((TValue)result!);
        }

        private object? Set(string fingerprint, string stored)
        {
            Store[fingerprint] = stored;
            return null;
        }

        private object? Remove(string fingerprint)
        {
            Store.Remove(fingerprint);
            return null;
        }

        private static string Tag(string passphrase, string fingerprint) =>
            Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(passphrase + "\n" + fingerprint)));

        private static string Encrypt(string passphrase, string fingerprint, string text) =>
            "fake:" + Tag(passphrase, fingerprint) + ":" + Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

        private static string? Decrypt(string passphrase, string fingerprint, string box)
        {
            var parts = box.Split(':');
            if (parts.Length != 3 || parts[0] != "fake" || parts[1] != Tag(passphrase, fingerprint))
            {
                return null;
            }
            return Encoding.UTF8.GetString(Convert.FromBase64String(parts[2]));
        }
    }
}
