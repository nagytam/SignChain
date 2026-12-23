using SignChain;
using SignChain.Yubico;

namespace SignChain.Yubico.Tests;

/// <summary>The command-line names of YubiKey keys. Signing itself needs a device and is not run here.</summary>
[TestClass]
public sealed class YubiKeySlotTests
{
    [TestMethod]
    public void Signing_slots_parse_from_hex_names()
    {
        Assert.AreEqual(0x9C, YubiKeySlot.Parse("9c"));
        Assert.AreEqual(0x9C, YubiKeySlot.Parse("9C"));
        Assert.AreEqual(0x9A, YubiKeySlot.Parse("9a"));
        Assert.AreEqual(0x82, YubiKeySlot.Parse("82"));
    }

    [TestMethod]
    public void Slots_that_cannot_sign_or_are_malformed_are_refused()
    {
        foreach (var slot in new[] { "", "9", "9cc", "zz", "0x", "80", "96", "f9" })
        {
            Assert.Throws<SignChainException>(() => YubiKeySlot.Parse(slot), slot);
        }
    }

    [TestMethod]
    public void References_are_recognised_by_prefix()
    {
        Assert.IsTrue(YubiKeySlot.IsReference("yubikey:9c"));
        Assert.IsTrue(YubiKeySlot.IsReference("YubiKey:9c"));
        Assert.IsFalse(YubiKeySlot.IsReference("alice.signkey"));
        Assert.AreEqual(0x9C, YubiKeySlot.ParseReference("yubikey:9c"));
    }

    [TestMethod]
    public void Reference_with_a_bad_slot_fails_before_any_device_is_used()
    {
        Assert.Throws<SignChainException>(() => YubiKeySlot.ParseReference("yubikey:99"));
    }
}
