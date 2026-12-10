using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Maximus.Licensing;

/// <summary>
/// Vendor-side RSA-SHA256 license issuer compatible 1:1 with <see cref="LicenseValidator"/>.
/// Private keys must never be embedded in this library; callers supply the issuer's PEM key.
/// </summary>
public static class LicenseIssuer
{
    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    /// <summary>Generates a fresh RSA-2048 PKCS#8 private key + SubjectPublicKeyInfo public key PEM pair.</summary>
    public static (string PrivateKeyPem, string PublicKeyPem) GenerateKeyPair()
    {
        using var rsa = RSA.Create(2048);
        return (rsa.ExportPkcs8PrivateKeyPem(), rsa.ExportSubjectPublicKeyInfoPem());
    }

    /// <summary>Generates a readable random license key string.</summary>
    public static string GenerateLicenseKey(string machineName)
    {
        var prefix = new string((machineName ?? "MAX")
            .ToUpperInvariant()
            .Where(char.IsLetterOrDigit)
            .Take(4)
            .ToArray());
        if (string.IsNullOrEmpty(prefix)) prefix = "MAX";

        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var bytes = RandomNumberGenerator.GetBytes(16);
        var chars = new char[16];
        for (int i = 0; i < 16; i++)
            chars[i] = alphabet[bytes[i] % alphabet.Length];

        return $"{prefix}-{new string(chars, 0, 4)}-{new string(chars, 4, 4)}-{new string(chars, 8, 4)}-{new string(chars, 12, 4)}";
    }

    /// <summary>Signs <paramref name="info"/> using RSA-SHA256 PKCS#1 and emits the `.lic` JSON document.</summary>
    public static string IssueSignedLicenseJson(LicenseInfo info, string privateKeyPem)
    {
        ArgumentNullException.ThrowIfNull(info);
        if (string.IsNullOrWhiteSpace(privateKeyPem))
            throw new ArgumentException("Private key PEM is required.", nameof(privateKeyPem));

        if (string.IsNullOrWhiteSpace(info.LicenseKey))
            info.LicenseKey = GenerateLicenseKey(info.MachineName);
        if (string.IsNullOrWhiteSpace(info.KeyId))
            info.KeyId = PublicKey.KeyId;
        if (info.IssuedUtc == default)
            info.IssuedUtc = DateTimeOffset.UtcNow;

        var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(info);
        using var rsa = RSA.Create();
        rsa.ImportFromPem(privateKeyPem);
        var signatureBytes = rsa.SignData(payloadBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        var envelope = new
        {
            payloadB64 = Convert.ToBase64String(payloadBytes),
            signature = Convert.ToBase64String(signatureBytes),
            algorithm = "RSA-SHA256",
            keyId = info.KeyId,
            payload = info
        };

        return JsonSerializer.Serialize(envelope, IndentedJson);
    }

    /// <summary>Parses a signed `.lic` JSON file to inspect its payload metadata.</summary>
    public static bool TryParsePayload(string licenseJson, out LicenseInfo? info, out string? error)
    {
        info = null;
        error = null;
        try
        {
            using var doc = JsonDocument.Parse(licenseJson);
            var b64 = doc.RootElement.GetProperty("payloadB64").GetString();
            if (string.IsNullOrWhiteSpace(b64))
            {
                error = "Missing payloadB64 property.";
                return false;
            }
            var bytes = Convert.FromBase64String(b64);
            info = JsonSerializer.Deserialize<LicenseInfo>(bytes, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (info == null)
            {
                error = "Empty license payload.";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
