namespace Maximus.Core.Domain.Entities;

/// <summary>
/// A user-designed report layout: which sections, tables, fields, and trend charts appear,
/// in what order, and how they are formatted — the "Dynamic Report Designer" config.
/// Replaces hand-coded fixed reports with a database-driven layout engine
/// that renders against any equipment data (CCS, Tablet Press, Fluid Bed Dryer, Blender, etc.).
/// </summary>
public class ReportTemplate : EntityBase
{
    /// <summary>Stable key referenced by the UI / API, e.g. "CCS-STANDARD", "TP-STANDARD", "PROD-STANDARD".</summary>
    public string TemplateKey { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Production | CIP | SIP | Drain | Cleaning — matches BatchReportType or custom.</summary>
    public string RecipeType { get; set; } = "Production";

    /// <summary>Optional equipment archetype/profile key, e.g. "CCS720", "TabletPress", "FluidBedDryer".</summary>
    public long? EquipmentProfileId { get; set; }
    public EquipmentProfile? EquipmentProfile { get; set; }

    /// <summary>Optional site scope for multi-site deployments.</summary>
    public long? SiteConfigurationId { get; set; }
    public SiteConfiguration? SiteConfiguration { get; set; }

    /// <summary>GAMP 5 lifecycle state: Draft | UnderReview | Approved | Retired.</summary>
    public string Status { get; set; } = "Approved";

    /// <summary>Increment on every published change; old audit trails keep the revision they used.</summary>
    public int Revision { get; set; } = 1;

    public bool IsActive { get; set; } = true;

    public bool IsDefault { get; set; }

    /// <summary>Page/paper hint for the renderer: A4 | Letter, Portrait | Landscape.</summary>
    public string PageSize { get; set; } = "A4";

    public string Orientation { get; set; } = "Portrait";

    /// <summary>Whether this template requires electronic sign-off before un-watermarked release.</summary>
    public bool RequireSignOff { get; set; } = true;

    /// <summary>Whether to show placeholder rows for empty sections.</summary>
    public bool ShowEmptySections { get; set; } = true;

    public string? ModifiedBy { get; set; }

    public DateTimeOffset? ModifiedAtUtc { get; set; }

    /// <summary>Dynamic sections configured for this template.</summary>
    public List<ReportTemplateSection> Sections { get; set; } = new();

    /// <summary>Flat field definitions retained for backward compatibility with ReportTemplateService.</summary>
    public List<ReportTemplateField> Fields { get; set; } = new();

    /// <summary>Dynamic charts configured for this template.</summary>
    public List<ReportTemplateChart> Charts { get; set; } = new();

    /// <summary>Configurable electronic sign-off stages for this template.</summary>
    public List<ReportSignatureWorkflow> SignatureWorkflows { get; set; } = new();
}
