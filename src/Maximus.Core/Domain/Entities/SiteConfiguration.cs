namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Site and plant hierarchy settings for multi-site global pharma deployment.
/// Replaces hardcoded plant identities and timezone offsets with configurable
/// 21 CFR Part 11 compliant site profiles.
/// </summary>
public class SiteConfiguration : EntityBase
{
    /// <summary>Unique stable identifier, e.g. "GAGILLAPUR" or "HYD-PLANT-1".</summary>
    public string SiteCode { get; set; } = string.Empty;

    /// <summary>Company or Corporation name, e.g. "Granules India Limited".</summary>
    public string CompanyName { get; set; } = string.Empty;

    /// <summary>Site / Facility display name, e.g. "Granules India Ltd. Gagillapur".</summary>
    public string SiteName { get; set; } = string.Empty;

    /// <summary>Plant asset or facility regulatory code, e.g. "FD-01".</summary>
    public string? FacilityCode { get; set; }

    /// <summary>
    /// Standard IANA or Windows TimeZone identifier, e.g. "Asia/Kolkata", "UTC", "America/New_York".
    /// Stored data is UTC; this timezone is used dynamically for localized report timestamps and audit clocks.
    /// </summary>
    public string TimeZoneId { get; set; } = "UTC";

    /// <summary>Local date display format, e.g. "dd-MMM-yyyy".</summary>
    public string DateFormat { get; set; } = "dd-MMM-yyyy";

    /// <summary>Local time display format, e.g. "HH:mm:ss".</summary>
    public string TimeFormat { get; set; } = "HH:mm:ss";

    /// <summary>Path or URI to company/site logo image.</summary>
    public string? LogoPath { get; set; }

    /// <summary>Controlled document footer text, e.g. "A Unit of IDEX Corporation".</summary>
    public string? FooterText { get; set; }

    public bool IsActive { get; set; } = true;

    public List<EquipmentProfile> EquipmentProfiles { get; set; } = new();
}
