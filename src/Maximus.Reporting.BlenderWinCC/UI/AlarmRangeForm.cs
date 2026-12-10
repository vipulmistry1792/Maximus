using System;
using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors.Controls;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Repository;

namespace Maximus.Reporting.BlenderWinCC.UI
{
    /// <summary>
    /// Standalone alarm-report window picker. Same shape as AuditRangeForm — chosen
    /// values are forwarded to the alarm reader in local wall-clock time; the reader
    /// applies the WinCC alarm archive's UTC offset internally.
    /// </summary>
    public sealed class AlarmRangeForm : XtraForm
    {
        private readonly DateEdit _from = new DateEdit();
        private readonly DateEdit _to = new DateEdit();

        private readonly string _dateTimeFormat;

        public DateTime FromLocal { get; private set; }
        public DateTime ToLocal { get; private set; }

        public AlarmRangeForm(string? dateTimeFormat = null)
        {
            _dateTimeFormat = !string.IsNullOrWhiteSpace(dateTimeFormat) ? dateTimeFormat : "dd.MM.yyyy HH:mm:ss";
            InitializeLayout();
            var now = DateTime.Now;
            _from.DateTime = now.Date;
            _to.DateTime = now;
        }

        private void InitializeLayout()
        {
            Text = "Alarm Report — Select Window";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 176);
            ShowInTaskbar = false;

            var intro = new LabelControl
            {
                Text = "Times are in local site time. The archive's UTC offset is applied by the query.",
                AutoSizeMode = LabelAutoSizeMode.None
            };
            intro.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            intro.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");
            intro.Location = new Point(16, 12);
            intro.Size = new Size(388, 32);
            Controls.Add(intro);

            ConfigureDateTime(_from);
            ConfigureDateTime(_to);
            AddRow("From", _from, 56);
            AddRow("To",   _to,   90);

            var ok = new SimpleButton { Text = "Show Report", Width = 110, Height = 28 };
            var cancel = new SimpleButton { Text = "Cancel", Width = 96, Height = 28 };
            ok.Location     = new Point(ClientSize.Width - 16 - 110 - 8 - 96, ClientSize.Height - 40);
            cancel.Location = new Point(ClientSize.Width - 16 - 96,           ClientSize.Height - 40);

            ok.Click += (_, _) =>
            {
                if (_to.DateTime <= _from.DateTime)
                {
                    XtraMessageBox.Show("End time must be after start time.",
                        "Alarm Report", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                FromLocal = _from.DateTime;
                ToLocal   = _to.DateTime;
                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void ConfigureDateTime(DateEdit e)
        {
            e.Properties.Mask.EditMask = _dateTimeFormat;
            e.Properties.Mask.UseMaskAsDisplayFormat = true;
            e.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            e.Properties.DisplayFormat.FormatString = _dateTimeFormat;
            e.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
            e.Properties.EditFormat.FormatString = _dateTimeFormat;
            e.Properties.CalendarView = CalendarView.TouchUI;
        }

        /// <summary>Preloads the picker with a known window, e.g. a previously selected range.</summary>
        public void Preset(DateTime fromLocal, DateTime toLocal)
        {
            _from.DateTime = fromLocal;
            _to.DateTime = toLocal > fromLocal ? toLocal : fromLocal.AddMinutes(1);
        }

        private void AddRow(string caption, DateEdit edit, int y)
        {
            var lbl = new LabelControl { Text = caption, Location = new Point(16, y + 4), AutoSizeMode = LabelAutoSizeMode.None, Size = new Size(50, 18) };
            edit.Location = new Point(74, y);
            edit.Size = new Size(320, 24);
            Controls.Add(lbl);
            Controls.Add(edit);
        }
    }
}
