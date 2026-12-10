using Maximus.Core.Enums;

namespace Maximus.Configuration;

/// <summary>
/// Root options object bound from appsettings.json "Ccs" section. Everything the
/// service does at runtime is expressed here — adding a server, PLC, device or tag
/// requires only a JSON edit and a hot reload; no code change.
/// </summary>
public sealed class CcsOptions
{
    public const string SectionName = "Ccs";

    public ServiceOptions Service { get; set; } = new();
    public DatabaseOptions Database { get; set; } = new();
    public PipelineOptions Pipeline { get; set; } = new();
    public CsvOptions Csv { get; set; } = new();
    public List<OpcServerOptions> OpcServers { get; set; } = new();
}

public sealed class ServiceOptions
{
    public string ServiceName { get; set; } = "Maximus.DataService";
    public string MachineName { get; set; } = Environment.MachineName;
    public bool SimulationMode { get; set; }               // global override -> all servers simulate
    public int HealthPort { get; set; } = 8080;
    public int HeartbeatIntervalMs { get; set; } = 5000;
    public int WatchdogTimeoutMs { get; set; } = 30000;

    // Active / Standby High Availability (opt-in)
    public bool EnableLeaderElection { get; set; } = false;
    public string NodeId { get; set; } = Environment.MachineName;
    public int LeaseDurationSeconds { get; set; } = 15;
    public int LeaseRenewSeconds { get; set; } = 5;

    // Energy Management System Module (disabled by default; set true for EMS deployments)
    public bool EnableEnergyManagement { get; set; } = false;
    public bool EnableEnergyAlerts { get; set; } = true;
    public bool EnableScheduledEnergyReports { get; set; } = false;
    public string DailyEnergyReportTime { get; set; } = "00:05";
    public string EnergyReportDirectory { get; set; } = "Reports/Energy";
}

public sealed class DatabaseOptions
{
    /// <summary>SqlServer | PostgreSql | Sqlite | MySql</summary>
    public string Provider { get; set; } = "Sqlite";
    public string ConnectionString { get; set; } = "Data Source=ccs.db";
    public bool AutoMigrate { get; set; } = true;
    public int CommandTimeoutSeconds { get; set; } = 60;
    public string BatchListQuery { get; set; } = string.Empty;

    public string BatchHeaderQuery { get; set; } = string.Empty;

    public string DataLogQuery { get; set; } = string.Empty;

    public string RecipeParametersQuery { get; set; } = string.Empty;

    public string SummaryQuery { get; set; } = string.Empty;

    public int MaxRecipeParameterId { get; set; } = 100;
}

public sealed class PipelineOptions
{
    public int QueueCapacity { get; set; } = 100_000;      // bounded channel
    public int BatchSize { get; set; } = 500;              // rows per bulk insert
    public int BatchFlushIntervalMs { get; set; } = 2000;  // max time a partial batch waits
    public int WriterParallelism { get; set; } = 2;        // parallel batch writers
    public int RetryCount { get; set; } = 5;               // Polly retries
    public int RetryBaseDelayMs { get; set; } = 200;       // exponential backoff base
    public int CircuitBreakerFailures { get; set; } = 8;
    public int CircuitBreakerDurationMs { get; set; } = 15_000;
    public bool StoreAndForward { get; set; } = true;
    public string StoreForwardConnectionString { get; set; } = "Data Source=storeforward.db";
    public int StoreForwardMaxAttempts { get; set; } = 20;
    public int MemoryCacheMinutes { get; set; } = 30;
    public bool StoreForwardEnabled { get; set; } = false;
}

public sealed class CsvOptions
{
    public bool Enabled { get; set; } = true;
    public string Directory { get; set; } = @"C:\CCS\Csv";
    public string FilePattern { get; set; } = "yyyyMMdd";  // -> 20260708.csv
    public bool WriteHeader { get; set; } = true;
}

/// <summary>An OPC server endpoint (may host many PLCs/devices).</summary>
public sealed class OpcServerOptions
{
    public string ServerId { get; set; } = string.Empty;
    public OpcProtocol Protocol { get; set; } = OpcProtocol.Simulation;
    public string? EndpointUrl { get; set; }               // UA opc.tcp://… or DA progId
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool UseSecurity { get; set; }
    public bool Enabled { get; set; } = true;
    public int ReconnectDelayMs { get; set; } = 5000;
    public int PollIntervalMs { get; set; } = 1000;
    public List<DeviceOptions> Devices { get; set; } = new();
}

/// <summary>A PLC / device under a server.</summary>
public sealed class DeviceOptions
{
    public string DeviceId { get; set; } = string.Empty;
    public string Machine { get; set; } = string.Empty;    // logical machine name for records
    public bool Enabled { get; set; } = true;
    public int HeartbeatIntervalMs { get; set; } = 5000;
    public int WatchdogTimeoutMs { get; set; } = 30000;
    public List<TagOptions> Tags { get; set; } = new();
}

/// <summary>A single tag under a device.</summary>
public sealed class TagOptions
{
    public string TagName { get; set; } = string.Empty;
    public string NodeId { get; set; } = string.Empty;     // UA NodeId / DA ItemId / sim expr
    public TagDataType DataType { get; set; } = TagDataType.Double;
    public AcquisitionMode Mode { get; set; } = AcquisitionMode.Subscription;
    public int SamplingIntervalMs { get; set; } = 1000;
    public int PublishingIntervalMs { get; set; } = 1000;
    public double Deadband { get; set; }
    public double? DeadbandPercent { get; set; }
    public int QueueSize { get; set; } = 10;
    public string? Units { get; set; }
    public bool Enabled { get; set; } = true;
    /// <summary>Simulation only: Sine|Random|Ramp|Constant with params in NodeId.</summary>
    public string? SimSignal { get; set; }
}
public sealed class BatchSnapshotOptions
{
    public string StartType { get; set; } = "Start_Value.";
    public string EndType { get; set; } = "End_Value.";
    public string StartBit { get; set; } = "EX_SV_Service";
    public string EndBit { get; set; } = "EX_EV_Service";
    public string BatchIdTag { get; set; } = "PLC_BATCH_NAME";
    public string LotNoTag { get; set; } = "Lot_No";
}
