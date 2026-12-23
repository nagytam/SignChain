using System.Globalization;
using Yubico.YubiKey.Piv;

namespace SignChain.Yubico;

/// <summary>
/// How a key on a YubiKey is named on the command line: <c>yubikey:9c</c> is the PIV slot 9c (digital signature).
/// </summary>
public static class YubiKeySlot
{
    /// <summary>The prefix that marks a YubiKey key reference, such as <c>yubikey:9c</c>.</summary>
    public const string Prefix = "yubikey:";

    /// <summary>True when the text names a key on a YubiKey (<c>yubikey:&lt;slot&gt;</c>), not a key file.</summary>
    public static bool IsReference(string text) =>
        text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Reads the slot from a reference such as <c>yubikey:9c</c>. The slot is two hex digits: 9a, 9c, 9d, 9e,
    /// or a retired slot from 82 to 95.
    /// </summary>
    public static byte ParseReference(string reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        if (!IsReference(reference))
        {
            throw new SignChainException($"'{reference}' is not a YubiKey reference; expected yubikey:<slot>.");
        }
        return Parse(reference[Prefix.Length..]);
    }

    /// <summary>Parses a PIV slot given as two hex digits, such as <c>9c</c>.</summary>
    public static byte Parse(string slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (slot.Length == 2
            && byte.TryParse(slot, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var number)
            && PivSlot.IsValidSlotNumberForSigning(number))
        {
            return number;
        }
        throw new SignChainException($"'{slot}' is not a PIV slot that can sign. Use 9a, 9c, 9d, 9e or 82 to 95.");
    }
}
