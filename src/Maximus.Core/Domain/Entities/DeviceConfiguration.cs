namespace Maximus.Core.Domain.Entities;

/// <summary>DeviceConfiguration table entity.</summary>
public class DeviceConfiguration : EntityBase
{
    /// <summary>FK -> DeviceMaster.DeviceKey</summary>
    public string DeviceKey { get; set; } = string.Empty;
    public Maximus.Core.Enums.OpcProtocol Protocol { get; set; }
    /// <summary>UA endpoint or DA progId</summary>
    public string? EndpointUrl { get; set; }
    public int PollIntervalMs { get; set; }
    public int ReconnectDelayMs { get; set; }
    public int HeartbeatIntervalMs { get; set; }
    public int WatchdogTimeoutMs { get; set; }
    public bool Enabled { get; set; }
}
