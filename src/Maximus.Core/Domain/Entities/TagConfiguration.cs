namespace Maximus.Core.Domain.Entities;

/// <summary>TagConfiguration table entity.</summary>
public class TagConfiguration : EntityBase
{
    /// <summary>FK -> TagMaster.TagKey</summary>
    public string TagKey { get; set; } = string.Empty;
    public Maximus.Core.Enums.AcquisitionMode Mode { get; set; }
    public int SamplingIntervalMs { get; set; } = 1000;
    public int PublishingIntervalMs { get; set; } = 1000;
    /// <summary>absolute deadband</summary>
    public double Deadband { get; set; }
    /// <summary>percent-of-range deadband</summary>
    public double? DeadbandPercent { get; set; }
    /// <summary>monitored-item queue size</summary>
    public int QueueSize { get; set; } = 10;
    /// <summary>
    /// True when this tag has an alarm defined (an AlarmConfiguration row exists and is enabled).
    /// Denormalised onto the tag so the ConfigUI and the pipeline can answer "does this tag
    /// alarm?" without joining AlarmConfiguration on every reading. Maintained by the service
    /// (AlarmSync) — do not set it by hand.
    /// </summary>
    public bool? HasAlarm { get; set; }

    /// <summary>Limit | Bit | None — mirrors AlarmConfiguration.AlarmType for quick filtering.</summary>
    public string? AlarmType { get; set; }

    public bool? Enabled { get; set; } = true;

    /// <summary>When true, this tag's readings are written to TagHistory (the WinCC 'archive' set).</summary>
    public bool? Historize { get; set; } = false;
}
