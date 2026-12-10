using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Auth.Core.Models;

#if NET48
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif
using System.Data.Odbc;

namespace Maximus.Auth.Infrastructure;

/// <summary>
/// Writes 21 CFR Part 11 compliant audit trail records into the Siemens WinCC Audit table ([dbo].[CL_TRAILDATA]).
/// Supports both Microsoft SQL Server and ODBC (e.g. Fitz_Audit DSN) connections configured via INI.
/// </summary>
public sealed class WinCcAuditTrailRepository : IWinCcAuditTrailRepository
{
    private readonly WinCcAuditOptions _options;
    private static string? s_cachedIpAddress;

    public WinCcAuditTrailRepository(WinCcAuditOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task WriteAuditTrailEntryAsync(
        string username,
        string action,
        string? details = null,
        string? oldValue = null,
        string? newValue = null,
        string? reason = null,
        string? result = null,
        string? screen = null,
        string? station = null,
        CancellationToken ct = default)
    {
        if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.ConnectionString))
            return;

        try
        {
            // Siemens WinCC Audit standard stores DateTime in UTC (Local time shifted by -330 minutes for IST sites)
            var now = DateTime.UtcNow;
            var dateTimeStr = now.ToString("MM/dd/yyyy HH:mm:ss.fff", CultureInfo.InvariantCulture);

            var localIp = GetLocalIpAddress();
            var computerName = !string.IsNullOrWhiteSpace(station) 
                ? station 
                : (!string.IsNullOrWhiteSpace(_options.StationName) ? _options.StationName : Environment.MachineName);
            var appUser = !string.IsNullOrWhiteSpace(username) ? username : "SYSTEM";
            var winUser = Environment.UserName;

            var safeAction = action ?? string.Empty;
            var targetName = !string.IsNullOrWhiteSpace(details) ? details! : safeAction;
            var reasonText = !string.IsNullOrWhiteSpace(reason) ? reason! : (!string.IsNullOrWhiteSpace(details) ? details! : safeAction);

            var tableName = string.IsNullOrWhiteSpace(_options.TableName) ? "CL_TRAILDATA" : _options.TableName.Trim();

            // WinCC Audit stores TimeZoneOffset in hours as a float (e.g. 5.5 for IST UTC+5:30)
            float tzOffsetHours = _options.TimeZoneOffset;
            if (Math.Abs(tzOffsetHours) > 24f)
            {
                tzOffsetHours = Math.Abs(tzOffsetHours) / 60.0f;
            }
            else if (tzOffsetHours == 0f && _options.TimeZoneOffsetMinutes != 0)
            {
                tzOffsetHours = Math.Abs(_options.TimeZoneOffsetMinutes) > 24 
                    ? (Math.Abs(_options.TimeZoneOffsetMinutes) / 60.0f) 
                    : Math.Abs(_options.TimeZoneOffsetMinutes);
            }

            object projectIdParam = Guid.TryParse(_options.ProjectId, out var projectGuid) 
                ? (object)projectGuid 
                : new Guid("CF88CFB9-B13F-47E7-84AE-79BA0ACA02C1");

            var sql = $@"
INSERT INTO [dbo].[{tableName}] (
    [ProjectID], [ProjectName], [DateTime], [TimeZoneOffset], [WindowsUser], [ApplicationUser], [ComputerName],
    [CategoryID], [SubCategoryID], [TargetID], [TargetName], [SpecificChangeID], [ModificationID], [OldValue], [NewValue],
    [OperatorMsgID], [Reason], [AuditType], [Legacy_ProjectGUID],
    [LocalIPAddress], [RemoteIPAddress], [ProductName], [ApplicationName], [TrackingCheckSum]
) VALUES (
    @ProjectID, @ProjectName, @DateTime, @TimeZoneOffset, @WindowsUser, @ApplicationUser, @ComputerName,
    @CategoryID, @SubCategoryID, @TargetID, @TargetName, @SpecificChangeID, @ModificationID, @OldValue, @NewValue,
    @OperatorMsgID, @Reason, @AuditType, @Legacy_ProjectGUID,
    @LocalIPAddress, @RemoteIPAddress, @ProductName, @ApplicationName, @TrackingCheckSum
)";

            using var conn = CreateConnection();
            await conn.OpenAsync(ct).ConfigureAwait(false);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            cmd.CommandType = CommandType.Text;

            AddParam(cmd, "@ProjectID", projectIdParam);
            AddParam(cmd, "@ProjectName", _options.ProjectName ?? "CCS720");
            AddParam(cmd, "@DateTime", now);
            AddParam(cmd, "@TimeZoneOffset", tzOffsetHours);
            AddParam(cmd, "@WindowsUser", winUser);
            AddParam(cmd, "@ApplicationUser", appUser);
            AddParam(cmd, "@ComputerName", computerName);
            AddParam(cmd, "@CategoryID", 17);
            AddParam(cmd, "@SubCategoryID", 0);
            AddParam(cmd, "@TargetID", 0);
            AddParam(cmd, "@TargetName", targetName.Length > 255 ? targetName.Substring(0, 255) : targetName);
            AddParam(cmd, "@SpecificChangeID", safeAction.Length > 255 ? safeAction.Substring(0, 255) : safeAction);
            AddParam(cmd, "@ModificationID", 5);
            AddParam(cmd, "@OldValue", oldValue ?? string.Empty);
            AddParam(cmd, "@NewValue", newValue ?? string.Empty);
            AddParam(cmd, "@OperatorMsgID", 0);
            AddParam(cmd, "@Reason", reasonText.Length > 500 ? reasonText.Substring(0, 500) : reasonText);
            AddParam(cmd, "@AuditType", "OA");
            AddParam(cmd, "@Legacy_ProjectGUID", "00000000-0000-0000-0000-000000000000");
            AddParam(cmd, "@LocalIPAddress", localIp);
            AddParam(cmd, "@RemoteIPAddress", localIp);
            AddParam(cmd, "@ProductName", "WinCC");
            AddParam(cmd, "@ApplicationName", "CCS720");
            AddParam(cmd, "@TrackingCheckSum", dateTimeStr);

            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[WinCcAuditTrailRepository] Failed to write audit record to WinCC Audit DB: {ex.Message}");
        }
    }

    private DbConnection CreateConnection()
    {
        var connStr = _options.ConnectionString.Trim();
        var isOdbc = string.Equals(_options.Provider, "Odbc", StringComparison.OrdinalIgnoreCase) ||
                     connStr.StartsWith("DSN=", StringComparison.OrdinalIgnoreCase) ||
                     connStr.StartsWith("Driver=", StringComparison.OrdinalIgnoreCase);

        if (isOdbc)
        {
            return new OdbcConnection(connStr);
        }
        else
        {
            return new SqlConnection(connStr);
        }
    }

    private static void AddParam(DbCommand cmd, string name, object? value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }

    private static string GetLocalIpAddress()
    {
        if (s_cachedIpAddress != null)
            return s_cachedIpAddress;

        try
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                {
                    s_cachedIpAddress = ip.ToString();
                    return s_cachedIpAddress;
                }
            }
        }
        catch
        {
            // Ignore DNS lookup error and fallback
        }

        s_cachedIpAddress = "127.0.0.1";
        return s_cachedIpAddress;
    }
}
