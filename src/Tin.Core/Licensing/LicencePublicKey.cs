namespace Tin.Core.Licensing;

/// <summary>
/// The public half of the licence signing key (ECDSA P-256, SubjectPublicKeyInfo, base64).
/// Replace it with the output of <c>tin-keygen new-keypair</c> if you create a new signing key.
/// </summary>
public static class LicencePublicKey
{
    public const string Base64 = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEqNSDZEzMk4IJPruvgY6sm4ojpm8FiuyZ/Sexju5CGZ4DQe8+95G02Vl1i44vgbKWd7FASvuTGtAGxrXTO3hmuQ==";
}
