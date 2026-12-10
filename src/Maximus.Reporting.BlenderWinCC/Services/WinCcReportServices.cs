using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

using Maximus.Reporting.BlenderWinCC.Configuration;
using Maximus.Reporting.BlenderWinCC.Data;
using Maximus.Reporting.BlenderWinCC.Reports;

namespace Maximus.Reporting.BlenderWinCC.Services
{
    /// <summary>
    /// Constructs the reader + factory graph from a single <see cref="WinCcConfig"/>.
    /// This replaces the DI container the Maximus.Reporting.Desktop app uses — WinCC hosts
    /// third-party controls in-process without a container, so composition is by hand.
    /// </summary>
    public sealed class WinCcReportServices
    {
        public WinCcConfig          Config      { get; }
        public IAuditTrailReader    AuditReader { get; }
        public IAlarmReader         AlarmReader { get; }
        public IBatchReportReader   BatchReader { get; }
        public ReportFactory        Factory     { get; }

        public WinCcReportServices(WinCcConfig config)
        {
            Config      = config;
            AuditReader = new AuditTrailReader(config.Audit, config.Report);
            AlarmReader = new AlarmReader(config.Batch, config.Alarm, config.Report);
            BatchReader = new BatchReportReader(config.Batch, AuditReader, AlarmReader, config.Report);
            Factory     = new ReportFactory(config.Report);
        }
    }
}
