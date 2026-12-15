using System.Security.Cryptography;
using Tin.Core.Licensing;

namespace Tin.Tests;

public class LicenceTests
{
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly Licence _licence = new("Ada Lovelace", "ada@example.com", new DateOnly(2026, 1, 2));

    private string PublicKey => Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo());

    [Fact]
    public void A_key_signed_with_the_private_key_verifies()
    {
        var key = LicenceKey.Create(_licence, _key);
        Assert.StartsWith("TIN-", key);
        Assert.Equal(_licence, LicenceKey.Verify(key, PublicKey));
    }

    [Fact]
    public void Whitespace_and_line_breaks_from_pasting_are_ignored()
    {
        var key = LicenceKey.Create(_licence, _key);
        var pasted = "  " + key[..20] + "\r\n" + key[20..40] + " " + key[40..] + "\n";
        Assert.Equal(_licence, LicenceKey.Verify(pasted, PublicKey));
    }

    [Fact]
    public void A_key_from_a_different_signer_is_rejected()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.Null(LicenceKey.Verify(LicenceKey.Create(_licence, other), PublicKey));
    }

    [Fact]
    public void A_key_is_rejected_by_the_built_in_public_key_unless_signed_for_it()
    {
        Assert.Null(LicenceKey.Verify(LicenceKey.Create(_licence, _key)));
    }

    [Fact]
    public void A_tampered_payload_is_rejected()
    {
        var key = LicenceKey.Create(_licence, _key);
        var signature = key[key.IndexOf('.')..];
        var forged = LicenceKey.Create(_licence with { Name = "Someone Else" }, _key);
        Assert.Null(LicenceKey.Verify(forged[..forged.IndexOf('.')] + signature, PublicKey));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("TIN-")]
    [InlineData("TIN-abc")]
    [InlineData("TIN-abc.def")]
    [InlineData("TIN-!!!.???")]
    [InlineData("NOT-a-key")]
    [InlineData("TIN-a.b.c")]
    public void Malformed_keys_are_rejected(string? key)
    {
        Assert.Null(LicenceKey.Verify(key, PublicKey));
    }

    [Fact]
    public void The_built_in_public_key_is_a_valid_p256_key()
    {
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(LicencePublicKey.Base64), out _);
        Assert.Equal(256, ecdsa.KeySize);
    }
}
