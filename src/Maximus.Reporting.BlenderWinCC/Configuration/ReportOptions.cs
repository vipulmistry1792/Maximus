using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Text;


namespace Maximus.Reporting.BlenderWinCC.Configuration
{
    public sealed class ReportOptions
    {
        public static ReportOptions Default => new ReportOptions();
        public bool IncludeCoverPage { get; set; } = true;

        public bool IncludeBatchSummary { get; set; } = true;

        public bool IncludeRecipeParameters { get; set; } = true;

        public bool IncludeDataLog { get; set; } = true;

        public bool IncludeAlarms { get; set; } = true;

        public bool IncludeReasonForChange { get; set; } = true;

        public bool IncludeAuditTrail { get; set; } = true;

        public bool IncludeTrendCharts { get; set; } = true;

        public bool IncludeElectronicSignatures { get; set; } = true;

        public ReportOutputType OutputType { get; set; }
    }

    public enum ReportOutputType
    {
        Preview,
        Print,
        Pdf,
        Excel
    }
}
