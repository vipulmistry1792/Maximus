using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Maximus.Licensing;

/// <summary>Outcome of validating a license.</summary>
public enum LicenseStatus
{
    Valid,
    Missing,
    Malformed,
    Tampered,      // signature does not verify
    WrongMachine,  // bound to a different machine
    Expired,
    NotYetValid
}

/// <summary>The signed license payload (deserialised from the verified bytes).</summary>
public sealed class LicenseInfo
{
    [JsonPropertyName("machineName")] public string MachineName { get; set; } = "";
    [JsonPropertyName("machineId")] public string MachineId { get; set; } = "";
    [JsonPropertyName("licenseKey")] public string LicenseKey { get; set; } = "";
    [JsonPropertyName("edition")] public string Edition { get; set; } = "";
    [JsonPropertyName("issuedUtc")] public DateTimeOffset IssuedUtc { get; set; }
    [JsonPropertyName("expiresUtc")] public DateTimeOffset? ExpiresUtc { get; set; }
    [JsonPropertyName("issuedTo")] public string IssuedTo { get; set; } = "";
    [JsonPropertyName("features")] public List<string> Features { get; set; } = new();
    [JsonPropertyName("keyId")] public string KeyId { get; set; } = "";

    public bool IsLifetime => ExpiresUtc is null;
    public int? DaysRemaining(DateTimeOffset now) =>
        ExpiresUtc is { } e ? (int)Math.Floor((e - now).TotalDays) : null;
}

/// <summary>Result of a validation, including the parsed license (when readable) and a reason.</summary>
public sealed class LicenseValidationResult
{
    public bool IsValid => Status == LicenseStatus.Valid;
    public LicenseStatus Status { get; init; }
    public LicenseInfo? License { get; init; }
    public string? Reason { get; init; }

    public static LicenseValidationResult Fail(LicenseStatus s, string reason, LicenseInfo? info = null)
        => new() { Status = s, Reason = reason, License = info };
    public static LicenseValidationResult Ok(LicenseInfo info)
        => new() { Status = LicenseStatus.Valid, License = info };
}

/// <summary>Thrown when a critical operation is attempted without a valid license.</summary>
public sealed class LicenseException : Exception
{
    public LicenseStatus Status { get; }
    public LicenseException(LicenseStatus status, string message) : base(message) => Status = status;
}

/// <summary>
/// Derives a stable identifier for the current machine (machine name + primary MAC, hashed).
/// The target machine prints this with <c>--machine-id</c>; the issuer binds a license to it.
/// Swap in a stronger source (TPM / WMI Win32_ComputerSystemProduct.UUID) if required.
/// </summary>
public static class MachineIdentity
{
    private static string? _cached;
    public static string Current => _cached ??= Compute();

    private static string Compute()
    {
        string mac = "";
        try
        {
            mac = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Select(n => n.GetPhysicalAddress().ToString())
                .Where(s => !string.IsNullOrEmpty(s))
                .OrderBy(s => s, StringComparer.Ordinal)
                .FirstOrDefault() ?? "";
        }
        catch { /* headless / restricted host — fall back to machine name only */ }

        var raw = $"{Environment.MachineName}|{mac}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return "CID-" + Convert.ToHexString(hash)[..16];
    }
}
