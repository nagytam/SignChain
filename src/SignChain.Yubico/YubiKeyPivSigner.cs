using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Yubico.YubiKey;
using Yubico.YubiKey.Piv;

namespace SignChain.Yubico;

/// <summary>
/// An ECDSA P-256 signing key held in a YubiKey PIV slot. The private key is generated on the device and never
/// leaves it. Signing needs the PIV PIN, which is asked for once per session. Dispose the signer to end the session.
/// </summary>
public sealed class YubiKeyPivSigner : ISigningDevice, IDisposable
{
    private readonly PivSession _session;
    private readonly byte _slot;

    private YubiKeyPivSigner(PivSession session, byte slot, byte[] publicKeyInfo)
    {
        _session = session;
        _slot = slot;
        PublicKeyInfo = publicKeyInfo;
    }

    /// <summary>The public key of the slot, as SubjectPublicKeyInfo DER.</summary>
    public byte[] PublicKeyInfo { get; }

    /// <summary>The PIV slot that holds the key.</summary>
    public byte Slot => _slot;

    /// <summary>
    /// Opens the slot on the only attached YubiKey. The slot must hold an ECDSA P-256 key with a certificate,
    /// because the public key is read from that certificate. <paramref name="requestPin"/> is called when the
    /// device needs the PIV PIN; it returns null to cancel.
    /// </summary>
    public static YubiKeyPivSigner Open(string slotName, Func<string?> requestPin)
    {
        ArgumentNullException.ThrowIfNull(requestPin);
        var slot = YubiKeySlot.Parse(slotName);

        var devices = YubiKeyDevice.FindByTransport(Transport.All).ToList();
        if (devices.Count == 0)
        {
            throw new SignChainException("No YubiKey was found. Plug it in and try again.");
        }
        if (devices.Count > 1)
        {
            throw new SignChainException("More than one YubiKey is attached. Leave only the one you want to sign with.");
        }

        var session = new PivSession(devices[0]);
        try
        {
            session.KeyCollector = data => SubmitPin(data, requestPin);
            var publicKeyInfo = ReadPublicKeyInfo(session, slot);
            return new YubiKeyPivSigner(session, slot, publicKeyInfo);
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    /// <summary>Signs a 32-byte SHA-256 digest with the slot's key and returns the DER-encoded ECDSA signature.</summary>
    public byte[] SignDigest(ReadOnlySpan<byte> digest)
    {
        if (digest.Length != SHA256.HashSizeInBytes)
        {
            throw new SignChainException("A YubiKey signs a SHA-256 digest of 32 bytes.");
        }

        try
        {
            return _session.Sign(_slot, digest.ToArray());
        }
        catch (Exception ex) when (ex is not SignChainException)
        {
            throw new SignChainException($"The YubiKey could not sign: {ex.Message}", ex);
        }
    }

    public void Dispose() => _session.Dispose();

    private static byte[] ReadPublicKeyInfo(PivSession session, byte slot)
    {
        try
        {
            using var certificate = session.GetCertificate(slot);
            using var ecdsa = certificate.GetECDsaPublicKey()
                ?? throw new SignChainException($"The key in slot {slot:x2} is not an ECDSA key.");
            return ecdsa.ExportSubjectPublicKeyInfo();
        }
        catch (SignChainException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new SignChainException(
                $"Slot {slot:x2} has no certificate to read the public key from. Import one with ykman, then try again.", ex);
        }
    }

    private static bool SubmitPin(KeyEntryData data, Func<string?> requestPin)
    {
        if (data.Request != KeyEntryRequest.VerifyPivPin)
        {
            return false;
        }

        var pin = requestPin();
        if (string.IsNullOrEmpty(pin))
        {
            return false;
        }

        var bytes = Encoding.UTF8.GetBytes(pin);
        try
        {
            data.SubmitValue(bytes);
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}
