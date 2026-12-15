using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tin.Core.Licensing;

public sealed record Licence(
    [property: JsonPropertyName("n")] string Name,
    [property: JsonPropertyName("e")] string Email,
    [property: JsonPropertyName("d")] DateOnly Issued);

/// <summary>
/// Licence keys are checked entirely offline. A key is
/// <c>TIN-&lt;base64url(JSON payload)&gt;.&lt;base64url(ECDSA P-256 signature)&gt;</c>.
/// The app holds only the public key; keys are issued with the private key by tools/Tin.KeyGen.
/// </summary>
public static class LicenceKey
{
    private const string Prefix = "TIN-";

    public static string Create(Licence licence, ECDsa privateKey)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(licence);
        var signature = privateKey.SignData(payload, HashAlgorithmName.SHA256);
        return $"{Prefix}{Base64Url.EncodeToString(payload)}.{Base64Url.EncodeToString(signature)}";
    }

    /// <summary>Returns the licence if <paramref name="key"/> carries a valid signature, otherwise null.</summary>
    public static Licence? Verify(string? key, string publicKeyBase64 = LicencePublicKey.Base64)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var compact = string.Concat(key.Where(c => !char.IsWhiteSpace(c)));
        if (!compact.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return null;
        var parts = compact[Prefix.Length..].Split('.');
        if (parts.Length != 2) return null;

        try
        {
            var payload = Base64Url.DecodeFromChars(parts[0]);
            var signature = Base64Url.DecodeFromChars(parts[1]);
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKeyBase64), out _);
            if (!ecdsa.VerifyData(payload, signature, HashAlgorithmName.SHA256)) return null;
            var licence = JsonSerializer.Deserialize<Licence>(Encoding.UTF8.GetString(payload));
            return licence is { Name: not null, Email: not null } ? licence : null;
        }
        catch (Exception e) when (e is FormatException or CryptographicException or JsonException) { return null; }
    }
}
