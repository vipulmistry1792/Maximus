namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Defines a pharmaceutical machine profile and archetype (Roller Compactor, Tablet Press,
/// Fluid Bed Dryer, Bin Blender, etc.). Decouples the platform from being solely locked
/// into the Fitzpatrick CCS Series while preserving full support for CCS equipment.
/// </summary>
public class EquipmentProfile : EntityBase
{
    /// <summary>Equipment unique code, matching DeviceMaster.DeviceName, e.g. "CCS720", "CCS1025", "TP-2000".</summary>
    public string EquipmentCode { get; set; } = string.Empty;

    /// <summary>Human-readable name, e.g. "CCS720 Roller Compactor", "Cadmach 45-Station Tablet Press".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Category: RollerCompactor | TabletPress | FluidBedDryer | BinBlender | Autoclave | Custom.</summary>
    public string Category { get; set; } = "RollerCompactor";

    /// <summary>Physical machine model name, e.g. "CCS720", "Legacy MP350", "CP-45".</summary>
    public string? Model { get; set; }

    /// <summary>Machine serial number for regulatory identification, e.g. "CCS720-0101".</summary>
    public string? SerialNumber { get; set; }

    /// <summary>Plant asset equipment identifier, e.g. "GMB/MF/320", "TP-LINE-02".</summary>
    public string? AssetId { get; set; }

    /// <summary>Optional site foreign key for site-level scoping.</summary>
    public long? SiteConfigurationId { get; set; }
    public SiteConfiguration? SiteConfiguration { get; set; }

    /// <summary>Default report template key to use when generating batch reports, e.g. "CCS-STANDARD".</summary>
    public string? DefaultTemplateKey { get; set; }

    /// <summary>Database table storing periodic process telemetry rows, e.g. "DataLog", "DataLog_TabletPress".</summary>
    public string ProcessLogTableName { get; set; } = "DataLog";

    /// <summary>Database table storing batch summary header records, e.g. "Batch_Summary".</summary>
    public string BatchSummaryTableName { get; set; } = "Batch_Summary";

    public bool IsActive { get; set; } = true;

    /// <summary>List of report templates associated with this equipment profile.</summary>
    public List<ReportTemplate> ReportTemplates { get; set; } = new();
}
