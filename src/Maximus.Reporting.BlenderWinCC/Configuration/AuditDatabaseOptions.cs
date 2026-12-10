using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

namespace Maximus.Reporting.BlenderWinCC.Configuration
{
    /// <summary>
    /// Connection + query settings for the separate WinCC audit database (cl_traildata).
    /// Same shape as Maximus.Reporting.Desktop.Configuration.AuditDatabaseOptions.
    /// </summary>
    public sealed class AuditDatabaseOptions
    {
        public bool Enabled { get; set; } = true;

        public string Provider { get; set; } = "SqlServer";

        /// <summary>Audit-DB connection string. Set from WinCC.</summary>
        public string ConnectionString { get; set; } = string.Empty;

        public int CommandTimeoutSeconds { get; set; } = 60;

        /// <summary>-330 for IST (UTC+05:30). Applied inside the query.</summary>
        public int UtcOffsetMinutes { get; set; } = -330;

        public string AuditQuery { get; set; } =
            "SELECT Id AS ID, UserName AS ApplicationUser, Action AS TargetName, " +
            "OldValue, NewValue, Reason, TimestampUtc AS DateTime, " +
            "CONVERT(varchar(10), DATEADD(MINUTE, -@OffsetMinutes, CAST(TimestampUtc AS datetime2)), 105) AS [Date], " +
            "CONVERT(varchar(8), DATEADD(MINUTE, -@OffsetMinutes, CAST(TimestampUtc AS datetime2)), 108) AS [Time] " +
            "FROM dbo.AuditHistory " +
            "WHERE CAST(TimestampUtc AS datetime2) >= DATEADD(MINUTE, @OffsetMinutes, @BatchStart) " +
            "AND CAST(TimestampUtc AS datetime2) <= DATEADD(MINUTE, @OffsetMinutes, @BatchStop) " +
            "ORDER BY TimestampUtc";

        public string AlarmsQuery { get; set; } = string.Empty;
        public string TrendsQuery { get; set; } = string.Empty;
        public int MaxTrendRows { get; set; } = 500;

        public bool HasAlarms => !string.IsNullOrWhiteSpace(AlarmsQuery);
        public bool HasTrends => !string.IsNullOrWhiteSpace(TrendsQuery);
    }
}
