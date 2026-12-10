using System;
using System.Drawing;
using System.Windows.Forms;
using Maximus.Reporting.Desktop.Configuration;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Maximus.Reporting.Desktop.Configuration
{
    public partial class ReportOptionsForm : XtraForm
    {
        private CheckedListBoxControl clbSections = null!;
        private RadioGroup rgOutput = null!;
        private SimpleButton btnOK = null!;
        private SimpleButton btnCancel = null!;
        private GroupControl grpSections = null!;
        private GroupControl grpOutput = null!;
        private LabelControl lblTitle = null!;
        private LabelControl lblDescription = null!;
        public ReportOptions Options { get; } = new();
        public ReportOptionsForm()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            SuspendLayout();

            Text = "Report Options";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            var workArea = Screen.PrimaryScreen?.WorkingArea ?? SystemInformation.WorkingArea;
            Width = Math.Min(760, Math.Max(500, (int)(workArea.Width * 0.95)));
            Height = Math.Min(560, Math.Max(400, (int)(workArea.Height * 0.95)));
            AutoScaleMode = AutoScaleMode.Dpi;
            IconOptions.ShowIcon = false;

            //-------------------------------------------------------
            // Title
            //-------------------------------------------------------

            lblTitle = new LabelControl();
            lblTitle.Text = "Report Options";
            lblTitle.Appearance.Font = new Font("Segoe UI", 18, FontStyle.Bold);
            lblTitle.Location = new Point(20, 20);

            lblDescription = new LabelControl();
            lblDescription.Text = "Select report sections and output type.";
            lblDescription.Appearance.Font = new Font("Segoe UI", 10);
            lblDescription.Location = new Point(22, 58);

            //-------------------------------------------------------
            // Sections
            //-------------------------------------------------------

            grpSections = new GroupControl();
            grpSections.Text = "Report Sections";
            grpSections.Location = new Point(20, 95);
            grpSections.Size = new Size(380, 360);

            clbSections = new CheckedListBoxControl();
            clbSections.Dock = DockStyle.Fill;
            clbSections.CheckOnClick = true;

            grpSections.Controls.Add(clbSections);

            //-------------------------------------------------------
            // Output
            //-------------------------------------------------------

            grpOutput = new GroupControl();
            grpOutput.Text = "Output";
            grpOutput.Location = new Point(420, 95);
            grpOutput.Size = new Size(300, 360);

            rgOutput = new RadioGroup();
            rgOutput.Dock = DockStyle.Fill;
            rgOutput.Properties.BorderStyle = BorderStyles.NoBorder;

            rgOutput.Properties.Items.Add(new RadioGroupItem(0, "Preview"));
            rgOutput.Properties.Items.Add(new RadioGroupItem(1, "Print"));
            rgOutput.Properties.Items.Add(new RadioGroupItem(2, "Export PDF"));
            rgOutput.Properties.Items.Add(new RadioGroupItem(3, "Export Excel"));

            rgOutput.SelectedIndex = 0;

            grpOutput.Controls.Add(rgOutput);

            //-------------------------------------------------------
            // Buttons
            //-------------------------------------------------------

            btnOK = new SimpleButton();
            btnOK.Text = "OK";
            btnOK.Size = new Size(110, 36);
            btnOK.Location = new Point(480, 475);
            btnOK.Click += btnOK_Click;

            btnCancel = new SimpleButton();
            btnCancel.Text = "Cancel";
            btnCancel.Size = new Size(110, 36);
            btnCancel.Location = new Point(610, 475);
            btnCancel.Click += btnCancel_Click;

            //-------------------------------------------------------

            Controls.Add(lblTitle);
            Controls.Add(lblDescription);
            Controls.Add(grpSections);
            Controls.Add(grpOutput);
            Controls.Add(btnOK);
            Controls.Add(btnCancel);

            Load += ReportOptionsForm_Load;

            ResumeLayout(false);
        }

        private void ReportOptionsForm_Load(object sender, EventArgs e)
        {
            clbSections.Items.Add("Cover Page", true);
            clbSections.Items.Add("Batch Summary", true);
            clbSections.Items.Add("Recipe Parameters", true);
            clbSections.Items.Add("Batch Data Log", true);
            clbSections.Items.Add("Batch Alarms", true);
            clbSections.Items.Add("Reason For Change", true);
            clbSections.Items.Add("Audit Trail", true);
            clbSections.Items.Add("Trend Charts", true);
            clbSections.Items.Add("Electronic Signatures", true);
        }

        private void btnOK_Click(object sender, EventArgs e)
        {
            Options.IncludeCoverPage =
                clbSections.GetItemChecked(0);

            Options.IncludeBatchSummary =
                clbSections.GetItemChecked(1);

            Options.IncludeRecipeParameters =
                clbSections.GetItemChecked(2);

            Options.IncludeDataLog =
                clbSections.GetItemChecked(3);

            Options.IncludeAlarms =
                clbSections.GetItemChecked(4);

            Options.IncludeReasonForChange =
                clbSections.GetItemChecked(5);

            Options.IncludeAuditTrail =
                clbSections.GetItemChecked(6);

            Options.IncludeTrendCharts =
                clbSections.GetItemChecked(7);

            Options.IncludeElectronicSignatures =
                clbSections.GetItemChecked(8);

            Options.OutputType =
                (ReportOutputType)rgOutput.EditValue;

            DialogResult = DialogResult.OK;
            Close();
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}