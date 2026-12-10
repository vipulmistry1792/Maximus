
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

namespace Maximus.Reporting.BlenderWinCC.Configuration
{
    /// <summary>
    /// The single root of configuration for the WinCC-embedded control. Populated by
    /// <see cref="CcsReportControl"/> from its WinCC property page (or by VBScript at
    /// runtime); handed to <see cref="Services.WinCcReportServices"/> which builds the
    /// readers and report factory over it.
    /// </summary>
    public sealed class WinCcConfig
    {
        public BatchDataOptions Batch { get; } = new BatchDataOptions();
        public AuditDatabaseOptions Audit { get; } = new AuditDatabaseOptions();
        public AlarmDatabaseOptions Alarm { get; } = new AlarmDatabaseOptions();
        public ReportingOptions Report { get; } = new ReportingOptions();
    }
}
