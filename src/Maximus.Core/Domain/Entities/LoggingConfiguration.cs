namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Data-logging configuration, editable in the Configuration UI: which sinks are active
/// (CSV / SQL history / rolling file / Windows Event Log), where they write, at what level,
/// and how long they are retained. A single active row (IsActive) drives the service; the
/// service re-reads it on hot reload.
/// </summary>
public class LoggingConfiguration : EntityBase
{
    public string Name { get; set; } = "Default";
    public bool IsActive { get; set; } = true;

    // --- CSV tag logging (daily YYYYMMDD.csv) ---
    public bool CsvEnabled { get; set; } = true;
    public string CsvDirectory { get; set; } = @"C:\CCS\Csv";
    public string CsvFilePattern { get; set; } = "yyyyMMdd";
    public bool CsvWriteHeader { get; set; } = true;
    public int CsvRetentionDays { get; set; } = 90;

    // --- SQL history (TagHistory) ---
    public bool SqlHistoryEnabled { get; set; } = true;
    /// <summary>Only historise readings whose change exceeds the tag deadband.</summary>
    public bool SqlDeadbandOnly { get; set; } = true;
    public int SqlRetentionDays { get; set; } = 365;

    // --- Service logging (Serilog) ---
    public bool FileLogEnabled { get; set; } = true;
    public string LogDirectory { get; set; } = @"C:\CCS\Logs";
    /// <summary>Verbose | Debug | Information | Warning | Error | Fatal.</summary>
    public string MinimumLevel { get; set; } = "Information";
    public bool JsonLogEnabled { get; set; } = true;
    public bool EventLogEnabled { get; set; } = true;
    public bool SqlServiceLogEnabled { get; set; }
    public int LogRetentionDays { get; set; } = 31;

    // --- Pipeline tuning exposed to the UI ---
    public int BatchSize { get; set; } = 500;
    public int BatchFlushIntervalMs { get; set; } = 2000;
    public int WriterParallelism { get; set; } = 2;
    public bool StoreAndForward { get; set; } = true;

    public string? ModifiedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
}
