using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using Maximus.Reporting.BlenderWinCC.Configuration;

namespace Maximus.Reporting.BlenderWinCC.UI
{
    /// <summary>
    /// Popup dialog shown before Batch Report Preview / Print / Export when
    /// <c>[BatchReport] AskPopupPreview / AskPopupPrint / AskPopupExport = true</c>
    /// in the INI file.
    ///
    /// <para>Presents a labelled checkbox list of every report section. The operator
    /// checks the bands they want and clicks the action button. The resulting
    /// <see cref="ReportOptions"/> is available on <see cref="SelectedOptions"/>.</para>
    ///
    /// <para>Default tick-state for each checkbox comes from the INI
    /// <c>[BatchReport]</c> section so common site choices are pre-selected
    /// and the operator only needs to override, not configure from scratch.</para>
    /// </summary>
    public sealed class BatchBandSelectorForm : XtraForm
    {
        // ── checkboxes ─────────────────────────────────────────────────────────
        private readonly CheckEdit _chkCover = new CheckEdit();
        private readonly CheckEdit _chkBatchSummary = new CheckEdit();
        private readonly CheckEdit _chkRecipeParams = new CheckEdit();
        private readonly CheckEdit _chkDataLog = new CheckEdit();
        private readonly CheckEdit _chkAlarms = new CheckEdit();
        private readonly CheckEdit _chkReasonForChange = new CheckEdit();
        private readonly CheckEdit _chkAuditTrail = new CheckEdit();
        private readonly CheckEdit _chkTrendCharts = new CheckEdit();
        private readonly CheckEdit _chkElecSig = new CheckEdit();

        // ── buttons ────────────────────────────────────────────────────────────
        private readonly SimpleButton _btnOk = new SimpleButton();
        private readonly SimpleButton _btnCancel = new SimpleButton();

        private readonly string _actionLabel;

        /// <summary>Filled with the user's selection on <see cref="DialogResult.OK"/>.</summary>
        public ReportOptions SelectedOptions { get; } = new ReportOptions();

        // ======================================================================
        //  Construction
        // ======================================================================

        /// <param name="defaults">
        /// Pre-populated from INI <c>[BatchReport]</c> defaults so the
        /// typical site configuration is already checked in.
        /// </param>
        /// <param name="actionLabel">
        /// Label on the OK button, e.g. "Preview", "Print", or "Export PDF".
        /// </param>
        public BatchBandSelectorForm(ReportOptions defaults, string actionLabel)
        {
            _actionLabel = actionLabel;
            InitializeLayout(defaults);
        }

        // ======================================================================
        //  Layout
        // ======================================================================

        private void InitializeLayout(ReportOptions defaults)
        {
            Text = $"Batch Report — Select Sections to {_actionLabel}";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            ClientSize = new Size(420, 400);

            // ── intro label ───────────────────────────────────────────────────
            var intro = new LabelControl
            {
                Text = "Select the sections to include in the report. Un-tick sections\r\n" +
                       "that are not needed to reduce the page count.",
                AutoSizeMode = LabelAutoSizeMode.None,
                Location = new Point(16, 12),
                Size = new Size(388, 34),
            };
            intro.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");
            intro.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            Controls.Add(intro);

            // ── section dividers ──────────────────────────────────────────────
            var sections = new (string heading, CheckEdit[] items)[]
            {
                ("Cover",
                    new[] { _chkCover }),
                ("Batch Data",
                    new[] { _chkBatchSummary, _chkRecipeParams, _chkDataLog }),
                ("Events",
                    new[] { _chkAlarms, _chkReasonForChange, _chkAuditTrail }),
                ("Visuals",
                    new[] { _chkTrendCharts }),
                ("Compliance",
                    new[] { _chkElecSig }),
            };

            Configure(_chkCover, "Cover Page", defaults.IncludeCoverPage);
            Configure(_chkBatchSummary, "Batch Summary", defaults.IncludeBatchSummary);
            Configure(_chkRecipeParams, "Recipe Parameters", defaults.IncludeRecipeParameters);
            Configure(_chkDataLog, "DataLog (process data)", defaults.IncludeDataLog);
            Configure(_chkAlarms, "Batch Alarms", defaults.IncludeAlarms);
            Configure(_chkReasonForChange, "Reason for Change", defaults.IncludeReasonForChange);
            Configure(_chkAuditTrail, "Audit Trail", defaults.IncludeAuditTrail);
            Configure(_chkTrendCharts, "Trend Charts", defaults.IncludeTrendCharts);
            Configure(_chkElecSig, "Electronic Signatures", defaults.IncludeElectronicSignatures);

            // ── layout checkboxes under section group labels ──────────────────
            int y = 56;
            const int groupLabelH = 20;
            const int itemH = 26;
            const int groupGap = 6;
            const int itemIndent = 20;

            foreach (var (heading, items) in sections)
            {
                // group separator line + heading
                var sep = new LabelControl
                {
                    Text = heading.ToUpperInvariant(),
                    AutoSizeMode = LabelAutoSizeMode.None,
                    Location = new Point(16, y),
                    Size = new Size(388, groupLabelH),
                };
                sep.Appearance.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                sep.Appearance.ForeColor = ColorTranslator.FromHtml("#1e3a5f");
                sep.Appearance.Options.UseFont = true;
                Controls.Add(sep);
                y += groupLabelH;

                foreach (var chk in items)
                {
                    chk.Location = new Point(16 + itemIndent, y);
                    chk.Size = new Size(360, itemH);
                    Controls.Add(chk);
                    y += itemH;
                }
                y += groupGap;
            }

            // ── buttons ───────────────────────────────────────────────────────
            // Resize form to fit content + buttons
            ClientSize = new Size(420, y + 52);

            _btnOk.Text = _actionLabel;
            _btnOk.Width = 110;
            _btnOk.Height = 30;
            _btnOk.Location = new Point(ClientSize.Width - 16 - 110 - 8 - 90, ClientSize.Height - 44);

            _btnCancel.Text = "Cancel";
            _btnCancel.Width = 90;
            _btnCancel.Height = 30;
            _btnCancel.Location = new Point(ClientSize.Width - 16 - 90, ClientSize.Height - 44);

            _btnOk.Click += OnOkClick;
            _btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(_btnOk);
            Controls.Add(_btnCancel);
            AcceptButton = _btnOk;
            CancelButton = _btnCancel;
        }

        private static void Configure(CheckEdit chk, string caption, bool defaultValue)
        {
            chk.Text = caption;
            chk.Checked = defaultValue;
            chk.Properties.GlyphAlignment = DevExpress.Utils.HorzAlignment.Near;
            //chk.Appearance.Font = new Font("Segoe UI", 10f);
            //chk.Appearance.Options.UseFont = true;
        }

        // ======================================================================
        //  OK — collect selections
        // ======================================================================

        private void OnOkClick(object sender, EventArgs e)
        {
            // At least one section must be selected
            if (!_chkCover.Checked &&
                !_chkBatchSummary.Checked &&
                !_chkRecipeParams.Checked &&
                !_chkDataLog.Checked &&
                !_chkAlarms.Checked &&
                !_chkReasonForChange.Checked &&
                !_chkAuditTrail.Checked &&
                !_chkTrendCharts.Checked &&
                !_chkElecSig.Checked)
            {
                XtraMessageBox.Show(this,
                    "Select at least one section before continuing.",
                    "Batch Report", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SelectedOptions.IncludeCoverPage = _chkCover.Checked;
            SelectedOptions.IncludeBatchSummary = _chkBatchSummary.Checked;
            SelectedOptions.IncludeRecipeParameters = _chkRecipeParams.Checked;
            SelectedOptions.IncludeDataLog = _chkDataLog.Checked;
            SelectedOptions.IncludeAlarms = _chkAlarms.Checked;
            SelectedOptions.IncludeReasonForChange = _chkReasonForChange.Checked;
            SelectedOptions.IncludeAuditTrail = _chkAuditTrail.Checked;
            SelectedOptions.IncludeTrendCharts = _chkTrendCharts.Checked;
            SelectedOptions.IncludeElectronicSignatures = _chkElecSig.Checked;

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
