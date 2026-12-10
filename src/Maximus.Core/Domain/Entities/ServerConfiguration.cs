namespace Maximus.Core.Domain.Entities;

/// <summary>
/// A configured OPC/PLC server — the database-backed equivalent of an OpcServers[] entry
/// in appsettings.json. This is what the Configuration MVC app edits: which protocol to
/// use (Simulation / Da / Ua / S7), where the endpoint is, and the connection timing.
/// The service loads these at startup and on hot reload, so a protocol change is a UI
/// action, not a redeploy.
/// </summary>
public class ServerConfiguration : EntityBase
{
    /// <summary>Business key, e.g. "CCS-LINE-1".</summary>
    public string ServerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>Simulation | Da | Ua | S7 (stored as string; parsed to OpcProtocol).</summary>
    public string Protocol { get; set; } = "Simulation";

    /// <summary>UA: opc.tcp://host:4840 · DA: ProgID · S7: s7://ip?rack=0&amp;slot=1 · Sim: null.</summary>
    public string? EndpointUrl { get; set; }

    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool UseSecurity { get; set; }

    public int ReconnectDelayMs { get; set; } = 5000;
    public int PollIntervalMs { get; set; } = 1000;

    public bool Enabled { get; set; } = true;

    public string? ModifiedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
}
