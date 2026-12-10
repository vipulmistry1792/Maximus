namespace Maximus.Core.Domain.Entities;

/// <summary>DeviceMaster table entity.</summary>
public class DeviceMaster : EntityBase
{
    /// <summary>business key, unique</summary>
    public string DeviceKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    /// <summary>owning OPC server id</summary>
    public string ServerId { get; set; } = string.Empty;
    public bool Enabled { get; set; }
    public string? Location { get; set; }
    /// <summary>last known status</summary>
    public Maximus.Core.Enums.DeviceStatus Status { get; set; }
    public DateTimeOffset? LastSeenUtc { get; set; }
}
