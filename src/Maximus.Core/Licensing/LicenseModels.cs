namespace Maximus.Core.Licensing;

/// <summary>License duration tiers.</summary>
public enum LicenseEdition
{
    /// <summary>Time-limited evaluation (30 days by convention).</summary>
    Trial,
    /// <summary>365-day term.</summary>
    OneYear,
    /// <summary>No expiry.</summary>
    Lifetime
}

/// <summary>Outcome of validating a license.</summary>
public enum LicenseStatus
{
    Valid,
    Missing,            // no license file found
    Malformed,          // not a parseable .ccslic token
    InvalidSignature,   // forged or tampered
    Expired,
    NotYetValid,        // issued in the future (clock problem)
    MachineMismatch,    // license is for a different CCS machine
    HostMismatch        // license is host-locked to a different PC
}

/// <summary>The signed license payload. Immutable once issued; the signature covers these fields.</summary>
public sealed class License
{
    public string LicenseId { get; init; } = "";
    /// <summary>The CCS machine this license authorizes, e.g. "CCS720".</summary>
    public string MachineName { get; init; } = "";
    /// <summary>Optional host fingerprint the license is locked to. Empty = any host.</summary>
    public string HostId { get; init; } = "";
    public LicenseEdition Edition { get; init; }
    public DateTimeOffset IssuedUtc { get; init; }
    /// <summary>Null for Lifetime.</summary>
    public DateTimeOffset? ExpiresUtc { get; init; }
    public string IssuedTo { get; init; } = "";
    public IReadOnlyList<string> Features { get; init; } = new List<string>();
    public int Schema { get; init; } = 1;

    public int? DaysRemaining =>
        ExpiresUtc is null ? null : (int)Math.Floor((ExpiresUtc.Value - DateTimeOffset.UtcNow).TotalDays);
}

/// <summary>Result of a validation attempt, safe to surface directly to the notification layer.</summary>
public sealed class LicenseValidationResult
{
    public LicenseStatus Status { get; init; }
    public License? License { get; init; }
    public string Message { get; init; } = "";
    public string MachineName => License?.MachineName ?? "(unknown)";

    public bool IsValid => Status == LicenseStatus.Valid;

    /// <summary>True while valid but within the warning window before expiry.</summary>
    public bool IsExpiringSoon(int withinDays = 30) =>
        IsValid && License?.DaysRemaining is int d && d <= withinDays;

    public static LicenseValidationResult Ok(License l) =>
        new() { Status = LicenseStatus.Valid, License = l, Message = $"License valid for {l.MachineName}." };

    public static LicenseValidationResult Fail(LicenseStatus status, string message, License? l = null) =>
        new() { Status = status, License = l, Message = message };
}
