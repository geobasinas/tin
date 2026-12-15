using System.Security.Cryptography;
using Tin.Core.Licensing;

// Issues and checks Tin licence keys. See README, "Licence keys".
//
//   tin-keygen new-keypair [private.pem]            create a signing key; prints the public key for LicencePublicKey.cs
//   tin-keygen issue <private.pem> <name> <email>   print a licence key
//   tin-keygen verify <key> [public-key-base64]     check a key

return args switch
{
    ["new-keypair", .. var rest] => NewKeyPair(rest.FirstOrDefault() ?? "tin-private.pem"),
    ["issue", var keyFile, var name, var email] => Issue(keyFile, name, email),
    ["verify", var key, .. var rest] => Verify(key, rest.FirstOrDefault()),
    _ => Usage(),
};

static int NewKeyPair(string file)
{
    if (File.Exists(file))
    {
        Console.Error.WriteLine($"{file} already exists. Refusing to overwrite a signing key.");
        return 1;
    }
    using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    File.WriteAllText(file, key.ExportPkcs8PrivateKeyPem());
    Console.WriteLine($"Private key written to {file}. Keep it secret and out of the repository.");
    Console.WriteLine("Public key (paste into src/Tin.Core/Licensing/LicencePublicKey.cs):");
    Console.WriteLine(Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
    return 0;
}

static int Issue(string keyFile, string name, string email)
{
    using var key = ECDsa.Create();
    key.ImportFromPem(File.ReadAllText(keyFile));
    var licence = new Licence(name, email, DateOnly.FromDateTime(DateTime.UtcNow));
    var text = LicenceKey.Create(licence, key);
    var publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
    if (publicKey != LicencePublicKey.Base64)
        Console.Error.WriteLine("Warning: this private key does not match the public key built into Tin, so the app will reject the licence.");
    Console.WriteLine(text);
    return 0;
}

static int Verify(string key, string? publicKey)
{
    var licence = publicKey is null ? LicenceKey.Verify(key) : LicenceKey.Verify(key, publicKey);
    if (licence is null)
    {
        Console.Error.WriteLine("Invalid licence key.");
        return 1;
    }
    Console.WriteLine($"Valid. Licensed to {licence.Name} <{licence.Email}>, issued {licence.Issued:yyyy-MM-dd}.");
    return 0;
}

static int Usage()
{
    Console.Error.WriteLine("""
        Usage:
          tin-keygen new-keypair [private.pem]
          tin-keygen issue <private.pem> <name> <email>
          tin-keygen verify <key> [public-key-base64]
        """);
    return 2;
}
