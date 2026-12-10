namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Per-tag alarm definition, evaluated by the AlarmEvaluator against every reading.
/// Mirrors the WinCC limit model recovered from the CCS scripts (HH / H / L / LL plus
/// a setpoint), but is now editable in the Configuration UI instead of buried in user
/// archives. A breach raises an AlarmHistory row; return-to-normal clears it.
/// </summary>
public class AlarmConfiguration : EntityBase
{
    /// <summary>FK -> TagMaster.TagKey.</summary>
    public string TagKey { get; set; } = string.Empty;

    /// <summary>
    /// Limit = analog HH/H/L/LL + deviation (the classic limit model).
    /// Bit   = discrete alarm on ONE BIT of a word tag. This is how the WinCC CCS project
    ///         actually alarms: 178 alarms packed as bits into DWORDs in DB21
    ///         (Machine, Production, CIP, CIP_1, CIP_2, SIP, SIP_Additional_Alarms).
    /// </summary>
    public string AlarmType { get; set; } = "Limit";

    /// <summary>Bit alarms: which bit of the word tag (0-31). Ignored when AlarmType = Limit.</summary>
    public int BitNumber { get; set; }

    /// <summary>Bit alarms: the original WinCC message number, kept for traceability.</summary>
    public int? AlarmNumber { get; set; }

    /// <summary>Bit alarms: the literal message text (WinCC "Message text (ENU)").</summary>
    public string? MessageText { get; set; }

    public bool Enabled { get; set; } = true;

    /// <summary>Grouping shown to operators, e.g. Process / Interlock / Communication.</summary>
    public string AlarmClass { get; set; } = "Process";

    /// <summary>1 (lowest) .. 16 (highest); drives operator prioritisation.</summary>
    public int Priority { get; set; } = 8;

    // --- limits (null = that limit is not configured) ---
    /// <summary>Critical high (HH).</summary>
    public double? HighHigh { get; set; }
    /// <summary>Warning high (H).</summary>
    public double? High { get; set; }
    /// <summary>Warning low (L).</summary>
    public double? Low { get; set; }
    /// <summary>Critical low (LL).</summary>
    public double? LowLow { get; set; }
    /// <summary>Target setpoint (reference only, or for deviation alarms).</summary>
    public double? Setpoint { get; set; }

    /// <summary>Deviation band around Setpoint; breach if |value - SP| &gt; this. Null = off.</summary>
    public double? DeviationLimit { get; set; }

    /// <summary>Hysteresis applied on return-to-normal, so a noisy value doesn't chatter.</summary>
    public double Hysteresis { get; set; }

    /// <summary>Value must stay out of limits this long before the alarm is raised (debounce).</summary>
    public int DelayMs { get; set; }

    /// <summary>Raise an alarm when the reading quality is not Good.</summary>
    public bool AlarmOnBadQuality { get; set; } = true;

    /// <summary>Message template; {tag} {value} {limit} {type} are substituted at raise time.</summary>
    public string MessageTemplate { get; set; } = "{tag} {type} limit breached: {value} (limit {limit})";

    /// <summary>Operator acknowledgement required before the alarm clears from the active list.</summary>
    public bool RequiresAck { get; set; } = true;

    public string? ModifiedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
}
