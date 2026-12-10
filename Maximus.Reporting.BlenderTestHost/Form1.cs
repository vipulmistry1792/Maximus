using System;
using System.IO;
using System.Windows.Forms;
using Maximus.Reporting.BlenderWinCC;

namespace Maximus.Reporting.BlenderTestHost
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
            Text = "Maximus.Reporting.BlenderWinCC — Test Host";

            var reportControl = new CcsReportControl
            {
                Dock = DockStyle.Fill,
                IniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Maximus.Reporting.BlenderWinCC.ini"),
                CurrentUser = "admin",
                CurrentUserGroupId = 1,

                ESignatureEnabled = true,

                CheckedByGroupId = 1,
                ApprovedByGroupId = 2,

                BatchEnabled = true,
                BatchPreviewRight = true,
                BatchPrintRight = true,

                AlarmEnabled = true,
                AlarmPreviewRight = true,
                AlarmPrintRight = true,

                AuditEnabled = true,
                AuditPreviewRight = true,
                AuditPrintRight = true
            };

            Controls.Add(reportControl);
        }
    }
}
