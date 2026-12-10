
using Maximus.Reporting.WinCC;
using System;
using System.IO;
using System.Windows.Forms;

namespace Maximus.Reporting.TestHost
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();

            var reportControl = new CcsReportControl
            {
                Dock = DockStyle.Fill,
                //iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Maximus.Reporting.WinCC.ini");
                IniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Maximus.Reporting.WinCC.ini"),
                CurrentUser = "Vipul",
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