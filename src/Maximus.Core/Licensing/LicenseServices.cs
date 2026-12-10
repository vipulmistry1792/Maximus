using System.Security.Cryptography;
using System.Text;

namespace Maximus.Core.Licensing;

/// <summary>Derives a stable per-host fingerprint used to lock a license to one PC.</summary>
public static class MachineIdentity
{
    /// <summary>
    /// A stable, non-reversible host id. On Windows it hashes the registry MachineGuid; elsewhere it
    /// falls back to the machine name + OS. Empty-host licenses skip host binding entirely.
    /// </summary>
    public static string HostId()
    {
        var seed = ReadWindowsMachineGuid() ?? (Environment.MachineName + "|" + Environment.OSVersion.Platform);
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes("CCS|" + seed));
        // 20 hex chars is plenty to be unique and readable in the generator UI.
        return Convert.ToHexString(hash)[..20];
    }

    private static string? ReadWindowsMachineGuid()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine
                .OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            return key?.GetValue("MachineGuid") as string;
        }
        catch { return null; }
    }
}

/// <summary>The RSA public key embedded in the app. Replace with your own from the generator's keygen.</summary>
public static class LicensePublicKey
{
    public const string Pem =
        "-----BEGIN PUBLIC KEY-----" +
        "MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAq8uKw6ucRq+1kVbfHeVA" +
        "PZOBo1gfOn64vn4wYYs7XbJQ98udrcI7H/DB1T6Dcp2FpFoxkvg7VqXJMQzd8eDi" +
        "5JVnNm9qbMYIQqw6LJUVZi+HPIEj3VS45eSWePpfARCeSbKI3cXJjKnOrNfzcP5V" +
        "b5sAxFT9zBzo0NEMOZwQQBv7noP2iMhACA+nmC4E2Uc/0TeVKt6zSK8+kwsRbC6y" +
        "m9eDUluuEO/1VouF/B3bblcQTRZAkJsCTvzVJbMhuxH3fCUdjgJB0EEyu0RxF3y4" +
        "S8qDuAgqgIDo3YbYsmpEuHm0e/98hnIczRrt3P/2L7Tnf2WiNMGdXjt9AeoMKIxd" +
        "PwIDAQAB" +
        "-----END PUBLIC KEY-----";
}

/// <summary>Verifies a license token's signature and its machine / host / expiry constraints.</summary>
public sealed class LicenseValidator
{
    private readonly string _publicKeyPem;
    public LicenseValidator(string? publicKeyPem = null) => _publicKeyPem = publicKeyPem ?? LicensePublicKey.Pem;

    /// <summary>Validate a token for the expected CCS machine, optionally host-locked.</summary>
    public LicenseValidationResult Validate(string? token, string expectedMachine, bool enforceHost = true)
    {
        if (string.IsNullOrWhiteSpace(token))
            return LicenseValidationResult.Fail(LicenseStatus.Missing, "No license found.");

        if (!LicenseCodec.TryDecode(token!, out var lic, out var body, out var sig))
            return LicenseValidationResult.Fail(LicenseStatus.Malformed, "License is not a valid .ccslic token.");

        if (!VerifySignature(body, sig))
            return LicenseValidationResult.Fail(LicenseStatus.InvalidSignature,
                "License signature does not verify — it is forged or has been tampered with.", lic);

        if (!string.Equals(lic.MachineName, expectedMachine, StringComparison.OrdinalIgnoreCase))
            return LicenseValidationResult.Fail(LicenseStatus.MachineMismatch,
                $"License is for {lic.MachineName}, not {expectedMachine}.", lic);

        if (enforceHost && !string.IsNullOrEmpty(lic.HostId) &&
            !string.Equals(lic.HostId, MachineIdentity.HostId(), StringComparison.OrdinalIgnoreCase))
            return LicenseValidationResult.Fail(LicenseStatus.HostMismatch,
                "License is locked to a different host machine.", lic);

        var now = DateTimeOffset.UtcNow;
        if (lic.IssuedUtc > now.AddHours(24))
            return LicenseValidationResult.Fail(LicenseStatus.NotYetValid,
                "License issue date is in the future — check the system clock.", lic);

        if (lic.ExpiresUtc is { } exp && exp < now)
            return LicenseValidationResult.Fail(LicenseStatus.Expired,
                $"License for {lic.MachineName} expired on {exp:yyyy-MM-dd}.", lic);

        return LicenseValidationResult.Ok(lic);
    }

    private bool VerifySignature(byte[] body, byte[] sig)
    {
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(_publicKeyPem);
            return rsa.VerifyData(body, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch { return false; }
    }
}

/// <summary>Signs licenses with the RSA private key. Used only by the License Generator, never shipped.</summary>
public sealed class LicenseSigner
{
    private readonly string _privateKeyPem;
    public LicenseSigner(string privateKeyPem) => _privateKeyPem = privateKeyPem;

    public string Issue(License license)
    {
        var body = LicenseCodec.BuildPayloadBytes(license);
        using var rsa = RSA.Create();
        rsa.ImportFromPem(_privateKeyPem);
        var sig = rsa.SignData(body, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return LicenseCodec.Encode(body, sig);
    }

    public static License Build(string machine, LicenseEdition edition, string hostId = "",
        string issuedTo = "Granules India Ltd.", IEnumerable<string>? features = null)
    {
        var issued = DateTimeOffset.UtcNow;
        DateTimeOffset? expires = edition switch
        {
            LicenseEdition.Trial => issued.AddDays(30),
            LicenseEdition.OneYear => issued.AddDays(365),
            _ => null
        };
        return new License
        {
            LicenseId = Guid.NewGuid().ToString(),
            MachineName = machine,
            HostId = hostId,
            Edition = edition,
            IssuedUtc = issued,
            ExpiresUtc = expires,
            IssuedTo = issuedTo,
            Features = (features ?? new[] { "collect", "report" }).ToList()
        };
    }
}
