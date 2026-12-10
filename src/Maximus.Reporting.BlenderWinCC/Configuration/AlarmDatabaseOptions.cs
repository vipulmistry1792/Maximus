using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

namespace Maximus.Reporting.BlenderWinCC.Configuration
{
    /// <summary>
    /// Connection + query settings for the WinCC alarm archive database (MsArcLong /
    /// AlgRtTexts / AlgCSData). This archive rolls over — a new database appears each
    /// time WinCC rotates its alarm log — so the reader connects to <c>master</c> with
    /// <see cref="ConnectionString"/>, finds all online databases matching
    /// <see cref="DatabasePattern"/> whose UTC window overlaps the requested range, and
    /// queries each overlapping catalog in chronological order.
    /// </summary>
    public sealed class AlarmDatabaseOptions
    {
        public bool Enabled { get; set; } = true;

        public string Provider { get; set; } = "SqlServer";

        /// <summary>Connection string pointing at the SQL Server instance's <c>master</c>.</summary>
        public string ConnectionString { get; set; } = string.Empty;

        /// <summary>Naming pattern of the rotating WinCC alarm archive
        /// (e.g. <c>%_ALG_%</c> or <c>SCADA_SERVER_HMI#SSWV_ALG_%</c>).</summary>
        public string DatabasePattern { get; set; } = "%_ALG_%";

        public string AlarmTable { get; set; } = "MsArcLong";

        public int UtcOffsetMinutes { get; set; } = -330;
        public int CommandTimeoutSeconds { get; set; } = 60;

        public string AlarmQuery { get; set; } =
            "SELECT REPLACE(CONVERT(varchar(10),DATEADD(MINUTE,-@OffsetMinutes,M.DateTime),104),'-','.') AS [Date]," +
            " CONVERT(varchar(8),DATEADD(MINUTE,-@OffsetMinutes,M.DateTime),108) AS [Time]," +
            " ISNULL(T.TypeName, C.TypeName) AS [Type]," +
            " CASE WHEN T.StateText IS NOT NULL THEN T.StateText " +
            "      WHEN M.State=1 THEN 'Incoming' " +
            "      WHEN M.State=2 THEN 'Outgoing' " +
            "      WHEN M.State=4 THEN 'Acknowledged' " +
            "      WHEN M.State=5 THEN 'Incoming Ack' " +
            "      WHEN M.State=6 THEN 'Outgoing Ack' " +
            "      ELSE CAST(M.State AS varchar(10)) END AS [Status]," +
            " COALESCE(NULLIF(T.Text1,''),NULLIF(M.InfoText,''),NULLIF(C.Text1,''),'Alarm') AS [MessageText]," +
            " COALESCE(NULLIF(M.AP_Name,''),NULLIF(M.Instance,''),'') AS [Source]," +
            " CAST(M.Priority AS varchar(10)) AS [Priority]," +
            " ISNULL(M.Username,'') AS [User] " +
            "FROM dbo.MsArcLong M " +
            "LEFT JOIN dbo.AlgRtTextsENU T ON M.ServerID=T.ServerID AND M.Counter=T.Counter " +
            "LEFT JOIN dbo.AlgCSDataENU C ON M.ServerID=C.ServerID AND M.MsgNr=C.NR " +
            "WHERE M.DateTime BETWEEN @BatchStart AND @BatchStop " +
            "AND M.State NOT IN (3,16,17,18) " +
            "AND NOT (M.Class = 18 AND M.Type = 274) " +
            "ORDER BY M.DateTime";

        public string ReasonForChangeQuery { get; set; } =
            "SELECT REPLACE(CONVERT(varchar(10),DATEADD(MINUTE,-@OffsetMinutes,DateTime),104),'-','.') AS [Date]," +
            " CONVERT(varchar(8),DATEADD(MINUTE,-@OffsetMinutes,DateTime),108) AS [Time]," +
            " Instance AS [Parameter]," +
            " CASE WHEN CHARINDEX('===',Comment,5)>0 " +
            "      THEN LTRIM(SUBSTRING(Comment,CHARINDEX('===',Comment,5)+3,LEN(Comment))) " +
            "      ELSE Comment END AS [Reason]," +
            " PValue2 AS [OldValue], PValue3 AS [NewValue], Username AS [User] " +
            "FROM dbo.MsArcLong " +
            "WHERE DateTime BETWEEN @BatchStart AND @BatchStop " +
            "AND Class=18 AND Type=274 " +
            "AND ISNULL(LTRIM(RTRIM(Instance)),'')<>'' " +
            "ORDER BY DateTime";
    }
}
