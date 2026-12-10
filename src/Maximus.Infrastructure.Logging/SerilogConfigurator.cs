////using System.Runtime.Versioning;
////using Microsoft.Extensions.Configuration;
////using Serilog;
////using Serilog.Events;
////using Serilog.Formatting.Compact;

////namespace Maximus.Infrastructure.Logging;

/////// <summary>
/////// Centralised Serilog configuration applied onto the host's LoggerConfiguration. Sinks:
///////   - Console (human-readable) for interactive runs,
///////   - Rolling file (text) daily under the log directory,
///////   - Rolling file (compact JSON) daily for machine ingestion,
///////   - Windows Event Log (service diagnostics),
///////   - MSSqlServer (ServiceLog table) when a SQL Server log connection is provided.
/////// Levels/sinks can be overridden from the "Serilog" configuration section.
/////// </summary>
////public static class SerilogConfigurator
////{
////    [SupportedOSPlatform("windows")]
////    public static void Configure(LoggerConfiguration cfg, IConfiguration config,
////        string serviceName, string? sqlLogConnection)
////    {
////        var logDir = config["Serilog:LogDirectory"] ?? @"C:\CCS\Logs";
////        Directory.CreateDirectory(logDir);

////        cfg.MinimumLevel.Information()
////            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
////            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
////            .Enrich.FromLogContext()
////            .Enrich.With<SecretRedactingEnricher>()
////            .Enrich.WithProperty("Service", serviceName)
////            .Enrich.WithProperty("Machine", Environment.MachineName)
////            .WriteTo.Console(outputTemplate:
////                "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
////            .WriteTo.File(Path.Combine(logDir, "ccs-.log"),
////                rollingInterval: RollingInterval.Day, retainedFileCountLimit: 31,
////                outputTemplate: "{Timestamp:o} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
////            .WriteTo.File(new CompactJsonFormatter(), Path.Combine(logDir, "ccs-.json"),
////                rollingInterval: RollingInterval.Day, retainedFileCountLimit: 31);

////        try
////        {
////            cfg.WriteTo.EventLog(source: serviceName, logName: "Application",
////                manageEventSource: false, restrictedToMinimumLevel: LogEventLevel.Warning);
////        }
////        catch { /* creating an event source may require admin; non-fatal */ }

////        if (!string.IsNullOrWhiteSpace(sqlLogConnection))
////        {
////            cfg.WriteTo.MSSqlServer(
////                connectionString: sqlLogConnection,
////                sinkOptions: new Serilog.Sinks.MSSqlServer.MSSqlServerSinkOptions
////                { TableName = "ServiceLog", AutoCreateSqlTable = false, BatchPostingLimit = 200 },
////                restrictedToMinimumLevel: LogEventLevel.Information);
////        }

////        cfg.ReadFrom.Configuration(config);   // config-file overrides last
////    }
////}
//using System.Data;
//using System.Runtime.Versioning;
//using Microsoft.Extensions.Configuration;
//using Serilog;
//using Serilog.Debugging;
//using Serilog.Events;
//using Serilog.Formatting.Compact;
//using Serilog.Sinks.MSSqlServer;

//namespace Maximus.Infrastructure.Logging;

///// <summary>
///// Centralised Serilog configuration applied onto the host's LoggerConfiguration. Sinks:
/////   - Console (human-readable) for interactive runs,
/////   - Rolling file (text) daily under the log directory,
/////   - Rolling file (compact JSON) daily for machine ingestion,
/////   - Windows Event Log (service diagnostics),
/////   - MSSqlServer (ServiceLog table) when a SQL Server log connection is provided.
///// Levels/sinks can be overridden from the "Serilog" configuration section.
/////
///// <para><b>Durability.</b> Both file sinks specify <c>flushToDiskInterval</c>. Without it
///// Serilog only flushes the managed StreamWriter into the OS write cache; an unclean stop
///// (power loss, BSOD, SCM force-kill, VM reset) leaves NTFS with a file whose size was
///// extended but whose valid-data-length was not, and every unflushed byte reads back as
///// 0x00. That is what produces a log file that is the right size and entirely NUL.</para>
/////
///// <para><b>ServiceLog mapping.</b> <c>dbo.ServiceLog</c> is an EF-shaped table
///// (Id/Level/Category/Message/Exception/MachineName/OccurredUtc/CreatedAtUtc/CreatedBy).
///// The MSSqlServer sink's default column set is a completely different shape
///// (Id/Message/MessageTemplate/Level/TimeStamp/Exception/Properties), so with
///// <c>AutoCreateSqlTable = false</c> and no ColumnOptions every batch insert fails and is
///// swallowed by the periodic batching sink. The explicit ColumnOptions below map the sink
///// onto the real table; run db/08_servicelog_serilog_fix.sql for the NOT NULL defaults.</para>
///// </summary>
//public static class SerilogConfigurator
//{
//    [SupportedOSPlatform("windows")]
//    public static void Configure(LoggerConfiguration cfg, IConfiguration config,
//        string serviceName, string? sqlLogConnection)
//    {
//        var logDir = config["Serilog:LogDirectory"] ?? @"C:\CCS\Logs";
//        Directory.CreateDirectory(logDir);

//        // Sink failures are silent by design in Serilog. Route them to a plain file so a
//        // broken sink (bad table, denied permission, unreachable server) is visible.
//        EnableSelfLog(logDir);

//        cfg.MinimumLevel.Information()
//            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
//            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
//            .Enrich.FromLogContext()
//            .Enrich.With<SecretRedactingEnricher>()
//            .Enrich.WithProperty("Service", serviceName)
//            .Enrich.WithProperty("Machine", Environment.MachineName)
//            .WriteTo.Console(outputTemplate:
//                "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
//            .WriteTo.File(Path.Combine(logDir, "ccs-.log"),
//                rollingInterval: RollingInterval.Day,
//                retainedFileCountLimit: 31,
//                flushToDiskInterval: TimeSpan.FromSeconds(1),   // real FlushToDisk, survives power loss
//                buffered: false,
//                shared: false,
//                outputTemplate: "{Timestamp:o} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
//            .WriteTo.File(new CompactJsonFormatter(), Path.Combine(logDir, "ccs-.json"),
//                rollingInterval: RollingInterval.Day,
//                retainedFileCountLimit: 31,
//                flushToDiskInterval: TimeSpan.FromSeconds(1),
//                buffered: false,
//                shared: false);

//        try
//        {
//            cfg.WriteTo.EventLog(source: serviceName, logName: "Application",
//                manageEventSource: false, restrictedToMinimumLevel: LogEventLevel.Warning);
//        }
//        catch (Exception ex)
//        {
//            SelfLog.WriteLine("EventLog sink not configured: {0}", ex.Message);
//        }

//        if (!string.IsNullOrWhiteSpace(sqlLogConnection))
//        {
//            cfg.WriteTo.MSSqlServer(
//                connectionString: sqlLogConnection,
//                sinkOptions: new MSSqlServerSinkOptions
//                {
//                    TableName = "ServiceLog",
//                    SchemaName = "dbo",
//                    AutoCreateSqlTable = false,
//                    BatchPostingLimit = 200,
//                    BatchPeriod = TimeSpan.FromSeconds(5),
//                    // INSERT rather than SqlBulkCopy so the DEFAULT on CreatedAtUtc applies
//                    // and a schema mismatch surfaces as a real, reportable error.
//                    UseSqlBulkCopy = false,
//                    EagerlyEmitFirstEvent = true,
//                },
//                columnOptions: BuildServiceLogColumns(),
//                restrictedToMinimumLevel: LogEventLevel.Information);
//        }

//        cfg.ReadFrom.Configuration(config);   // config-file overrides last
//    }

//    /// <summary>
//    /// Maps the MSSqlServer sink onto the existing <c>dbo.ServiceLog</c> shape.
//    ///
//    /// Removed standard columns: <c>Id</c> (BIGINT IDENTITY � must not be written),
//    /// <c>MessageTemplate</c> and <c>Properties</c> (no such columns on this table).
//    /// <c>TimeStamp</c> is retained but renamed to <c>OccurredUtc</c> and typed as
//    /// DATETIMEOFFSET to match. <c>Category</c> and <c>MachineName</c> come from the
//    /// SourceContext and the Machine enrichment added above.
//    /// </summary>
//    private static ColumnOptions BuildServiceLogColumns()
//    {
//        var c = new ColumnOptions();

//        c.Store.Remove(StandardColumn.Id);
//        c.Store.Remove(StandardColumn.MessageTemplate);
//        c.Store.Remove(StandardColumn.Properties);

//        c.Level.ColumnName = "Level";
//        c.Level.StoreAsEnum = false;
//        c.Level.DataLength = 16;

//        c.Message.ColumnName = "Message";
//        c.Message.DataLength = -1;

//        c.Exception.ColumnName = "Exception";
//        c.Exception.DataLength = -1;

//        c.TimeStamp.ColumnName = "OccurredUtc";
//        c.TimeStamp.DataType = SqlDbType.DateTimeOffset;
//        c.TimeStamp.ConvertToUtc = true;

//        c.AdditionalColumns = new List<SqlColumn>
//        {
//            new()
//            {
//                ColumnName = "Category",
//                PropertyName = "SourceContext",
//                DataType = SqlDbType.NVarChar,
//                DataLength = 128,
//                AllowNull = true,
//            },
//            new()
//            {
//                ColumnName = "MachineName",
//                PropertyName = "Machine",
//                DataType = SqlDbType.NVarChar,
//                DataLength = 128,
//                AllowNull = true,
//            },
//            new()
//            {
//                ColumnName = "CreatedBy",
//                PropertyName = "Service",
//                DataType = SqlDbType.NVarChar,
//                DataLength = 128,
//                AllowNull = true,
//            },
//        };

//        return c;
//    }

//    private static void EnableSelfLog(string logDir)
//    {
//        var path = Path.Combine(logDir, "serilog-selflog.txt");
//        var gate = new object();
//        SelfLog.Enable(msg =>
//        {
//            try
//            {
//                lock (gate)
//                {
//                    File.AppendAllText(path,
//                        $"{DateTimeOffset.Now:o} {msg}{Environment.NewLine}");
//                }
//            }
//            catch { /* diagnostics must never take the service down */ }
//        });
//    }
//}
using System.Data;
using System.Runtime.Versioning;
using Maximus.Application.Diagnostics;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Core;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Formatting.Compact;
using Serilog.Sinks.MSSqlServer;

namespace Maximus.Infrastructure.Logging;

/// <summary>
/// Centralised Serilog configuration.
///
/// <para><b>2026-08-14 � level-split log folders.</b> In addition to the historical
/// <c>ccs-.log</c> / <c>ccs-.json</c> combined files (unchanged for compatibility), the
/// configurator now emits four separate rolling folders under <c>LogDirectory</c>:</para>
/// <list type="bullet">
///   <item><description><c>Info/info-yyyy-MM-dd.log</c> � Information level.</description></item>
///   <item><description><c>Warning/warning-yyyy-MM-dd.log</c> � Warning level.</description></item>
///   <item><description><c>Error/error-yyyy-MM-dd.log</c> � Error and Fatal.</description></item>
///   <item><description><c>SQL/sql-yyyy-MM-dd.log</c> � everything with SourceContext
///     <see cref="DiagnosticEvents.SqlCategory"/> (Maximus.SQL), routed through the
///     <see cref="SqlLogger"/> helper.</description></item>
/// </list>
/// <para>Existing sinks (console, ccs-.log, ccs-.json, EventLog, MSSqlServer/ServiceLog)
/// are preserved. This is additive.</para>
/// </summary>
public static class SerilogConfigurator
{
    [SupportedOSPlatform("windows")]
    public static void Configure(LoggerConfiguration cfg, IConfiguration config,
        string serviceName, string? sqlLogConnection)
    {
        var logDir = config["Serilog:LogDirectory"] ?? @"C:\CCS\Logs";
        Directory.CreateDirectory(logDir);
        Directory.CreateDirectory(Path.Combine(logDir, "Info"));
        Directory.CreateDirectory(Path.Combine(logDir, "Warning"));
        Directory.CreateDirectory(Path.Combine(logDir, "Error"));
        Directory.CreateDirectory(Path.Combine(logDir, "SQL"));

        EnableSelfLog(logDir);

        cfg.MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.With<SecretRedactingEnricher>()
            .Enrich.WithProperty("Service", serviceName)
            .Enrich.WithProperty("Machine", Environment.MachineName)

            // --------------- console ---------------
            .WriteTo.Console(outputTemplate:
                "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")

            // --------------- legacy combined text log (unchanged) ---------------
            .WriteTo.File(Path.Combine(logDir, "ccs-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 31,
                flushToDiskInterval: TimeSpan.FromSeconds(1),
                buffered: false,
                shared: false,
                outputTemplate: "{Timestamp:o} [{Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")

            // --------------- legacy combined JSON log (unchanged) ---------------
            .WriteTo.File(new CompactJsonFormatter(), Path.Combine(logDir, "ccs-.json"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 31,
                flushToDiskInterval: TimeSpan.FromSeconds(1),
                buffered: false,
                shared: false)

            // --------------- Info/ folder ---------------
            .WriteTo.Logger(sub => sub
                .Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Information
                                             && !IsSqlCategory(e))
                .WriteTo.File(
                    path: Path.Combine(logDir, "Info", "info-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 31,
                    flushToDiskInterval: TimeSpan.FromSeconds(1),
                    buffered: false,
                    shared: false,
                    outputTemplate: "{Timestamp:o} [{Level:u3}] {SourceContext} " +
                                    "{Message:lj} {Properties:j}{NewLine}{Exception}"))

            // --------------- Warning/ folder ---------------
            .WriteTo.Logger(sub => sub
                .Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Warning
                                             && !IsSqlCategory(e))
                .WriteTo.File(
                    path: Path.Combine(logDir, "Warning", "warning-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 31,
                    flushToDiskInterval: TimeSpan.FromSeconds(1),
                    buffered: false,
                    shared: false,
                    outputTemplate: "{Timestamp:o} [{Level:u3}] {SourceContext} " +
                                    "{Message:lj} {Properties:j}{NewLine}{Exception}"))

            // --------------- Error/ folder ---------------
            .WriteTo.Logger(sub => sub
                .Filter.ByIncludingOnly(e => e.Level >= LogEventLevel.Error
                                             && !IsSqlCategory(e))
                .WriteTo.File(
                    path: Path.Combine(logDir, "Error", "error-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 31,
                    flushToDiskInterval: TimeSpan.FromSeconds(1),
                    buffered: false,
                    shared: false,
                    outputTemplate: "{Timestamp:o} [{Level:u3}] {SourceContext} " +
                                    "{Message:lj} {Properties:j}{NewLine}{Exception}"))

            // --------------- SQL/ folder (isolated by SourceContext) ---------------
            .WriteTo.Logger(sub => sub
                .Filter.ByIncludingOnly(IsSqlCategory)
                .WriteTo.File(
                    path: Path.Combine(logDir, "SQL", "sql-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 31,
                    flushToDiskInterval: TimeSpan.FromSeconds(1),
                    buffered: false,
                    shared: false,
                    outputTemplate: "{Timestamp:o} [{Level:u3}] " +
                                    "{Message:lj} {Properties:j}{NewLine}{Exception}"));

        try
        {
            cfg.WriteTo.EventLog(source: serviceName, logName: "Application",
                manageEventSource: false, restrictedToMinimumLevel: LogEventLevel.Warning);
        }
        catch (Exception ex)
        {
            SelfLog.WriteLine("EventLog sink not configured: {0}", ex.Message);
        }

        if (!string.IsNullOrWhiteSpace(sqlLogConnection))
        {
            cfg.WriteTo.MSSqlServer(
                connectionString: sqlLogConnection,
                sinkOptions: new MSSqlServerSinkOptions
                {
                    TableName = "ServiceLog",
                    SchemaName = "dbo",
                    AutoCreateSqlTable = false,
                    BatchPostingLimit = 200,
                    BatchPeriod = TimeSpan.FromSeconds(5),
                    UseSqlBulkCopy = false,
                    EagerlyEmitFirstEvent = true,
                },
                columnOptions: BuildServiceLogColumns(),
                restrictedToMinimumLevel: LogEventLevel.Information);
        }

        cfg.ReadFrom.Configuration(config); // config-file overrides last
    }

    /// <summary>True when the event's SourceContext is the SQL category.</summary>
    private static bool IsSqlCategory(LogEvent e)
    {
        if (!e.Properties.TryGetValue("SourceContext", out var sc)) return false;
        if (sc is not ScalarValue sv || sv.Value is not string s) return false;
        return string.Equals(s, DiagnosticEvents.SqlCategory, StringComparison.Ordinal)
            || s.StartsWith(DiagnosticEvents.SqlCategory + ".", StringComparison.Ordinal);
    }

    private static ColumnOptions BuildServiceLogColumns()
    {
        var c = new ColumnOptions();

        c.Store.Remove(StandardColumn.Id);
        c.Store.Remove(StandardColumn.MessageTemplate);
        c.Store.Remove(StandardColumn.Properties);

        c.Level.ColumnName = "Level";
        c.Level.StoreAsEnum = false;
        c.Level.DataLength = 16;

        c.Message.ColumnName = "Message";
        c.Message.DataLength = -1;

        c.Exception.ColumnName = "Exception";
        c.Exception.DataLength = -1;

        c.TimeStamp.ColumnName = "OccurredUtc";
        c.TimeStamp.DataType = SqlDbType.DateTimeOffset;
        c.TimeStamp.ConvertToUtc = true;

        c.AdditionalColumns = new List<SqlColumn>
        {
            new() { ColumnName = "Category",    PropertyName = "SourceContext",
                    DataType = SqlDbType.NVarChar, DataLength = 128, AllowNull = true },
            new() { ColumnName = "MachineName", PropertyName = "Machine",
                    DataType = SqlDbType.NVarChar, DataLength = 128, AllowNull = true },
            new() { ColumnName = "CreatedBy",   PropertyName = "Service",
                    DataType = SqlDbType.NVarChar, DataLength = 128, AllowNull = true },
        };
        return c;
    }

    private static void EnableSelfLog(string logDir)
    {
        var path = Path.Combine(logDir, "serilog-selflog.txt");
        var gate = new object();
        SelfLog.Enable(msg =>
        {
            try
            {
                lock (gate)
                    File.AppendAllText(path, $"{DateTimeOffset.Now:o} {SecretRedactingEnricher.Redact(msg)}{Environment.NewLine}");
            }
            catch { /* diagnostics must never take the service down */ }
        });
    }
}