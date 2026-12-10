using System.Security.Cryptography;
using System.Text.Json;

namespace Maximus.Licensing;

/// <summary>
/// Verifies a license file against the embedded issuer public key. The generator signs the exact
/// payload byte string and stores it base64 (<c>payloadB64</c>); we verify those bytes as-is, so
/// no JSON canonicalisation mismatch is possible, then parse them for the authoritative fields.
/// The human-readable <c>payload</c> copy in the file is ignored for security.
/// </summary>
public static class LicenseValidator
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Validate raw license-file JSON for a given machine at a given time.</summary>
    public static LicenseValidationResult Validate(string licenseJson, string currentMachineId, DateTimeOffset now)
    {
        byte[] payloadBytes, signature;
        try
        {
            using var doc = JsonDocument.Parse(licenseJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("algorithm", out var algProp) &&
                !string.Equals(algProp.GetString(), "RSA-SHA256", StringComparison.OrdinalIgnoreCase))
            {
                return LicenseValidationResult.Fail(LicenseStatus.Tampered, "unsupported signature algorithm");
            }
            payloadBytes = Convert.FromBase64String(root.GetProperty("payloadB64").GetString()!);
            signature = Convert.FromBase64String(root.GetProperty("signature").GetString()!);
        }
        catch (Exception ex)
        {
            return LicenseValidationResult.Fail(LicenseStatus.Malformed, $"unreadable license file: {ex.Message}");
        }

        // 1) signature — proves the payload is issuer-signed and untampered (RSA-2048 => 256-byte signature).
        if (signature.Length != 256)
            return LicenseValidationResult.Fail(LicenseStatus.Tampered, "invalid RSA-2048 signature length");

        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(PublicKey.Pem);
            if (!rsa.VerifyData(payloadBytes, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                return LicenseValidationResult.Fail(LicenseStatus.Tampered, "signature does not verify");
        }
        catch (Exception ex)
        {
            return LicenseValidationResult.Fail(LicenseStatus.Tampered, $"signature check failed: {ex.Message}");
        }

        // 2) parse the verified bytes.
        LicenseInfo? info;
        try
        {
            info = JsonSerializer.Deserialize<LicenseInfo>(payloadBytes, JsonOpts);
        }
        catch (Exception ex)
        {
            return LicenseValidationResult.Fail(LicenseStatus.Malformed, $"bad payload: {ex.Message}");
        }
        if (info is null || string.IsNullOrWhiteSpace(info.MachineId) || info.IssuedUtc == default)
            return LicenseValidationResult.Fail(LicenseStatus.Malformed, "empty or incomplete payload");

        if (!string.Equals(info.KeyId, PublicKey.KeyId, StringComparison.Ordinal))
            return LicenseValidationResult.Fail(LicenseStatus.Tampered, $"unknown signing keyId '{info.KeyId}'", info);

        // 3) machine binding.
        if (!string.Equals(info.MachineId, currentMachineId, StringComparison.OrdinalIgnoreCase))
            return LicenseValidationResult.Fail(LicenseStatus.WrongMachine,
                $"license is bound to '{info.MachineId}', this machine is '{currentMachineId}'", info);

        // 4) validity window.
        if (info.IssuedUtc > now.AddMinutes(5))
            return LicenseValidationResult.Fail(LicenseStatus.NotYetValid, "license issue date is in the future", info);
        if (info.ExpiresUtc is { } exp && exp < now)
            return LicenseValidationResult.Fail(LicenseStatus.Expired, $"license expired on {exp:yyyy-MM-dd}", info);

        return LicenseValidationResult.Ok(info);
    }
}
