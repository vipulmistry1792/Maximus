using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors.Controls;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace Maximus.Reporting.BlenderWinCC.UI
{
/// <summary>
/// Prompts for the audit report window in LOCAL wall-clock time. The chosen values are
/// forwarded to the audit reader as-is; the reader shifts them onto the stored UTC basis
/// inside the query using the configured offset (e.g. -330 for IST). Defaults to
/// "today 00:00 → now" so a same-day trail is one click away.
/// </summary>
public sealed class AuditRangeForm : XtraForm
{
    private readonly DateEdit _from = new();
    private readonly DateEdit _to = new();
    private readonly string _dateTimeFormat;
    private LabelControl _intro = null!;

    public DateTime FromLocal { get; private set; }
    public DateTime ToLocal { get; private set; }

    public AuditRangeForm(string? dateTimeFormat = null)
    {
        _dateTimeFormat = !string.IsNullOrWhiteSpace(dateTimeFormat) ? dateTimeFormat : "dd.MM.yyyy HH:mm:ss";
        InitializeLayout();
        var now = DateTime.Now;
        _from.DateTime = now.Date;                 // today 00:00 local
        _to.DateTime = now;                        // now
    }

    private void InitializeLayout()
    {
        Text = "Audit Report — Select Window";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 176);
        ShowInTaskbar = false;

        var intro = _intro = new LabelControl
        {
            Text = "Choose the window in LOCAL time. Records are filtered by timestamp.",
            Location = new Point(16, 12),
            AutoSizeMode = LabelAutoSizeMode.None,
            Size = new Size(388, 28)
        };
        Controls.Add(intro);

        ConfigureDateTime(_from);
        ConfigureDateTime(_to);

        AddRow("From", _from, 48);
        AddRow("To",   _to,   82);

        var ok = new SimpleButton { Text = "Generate", Location = new Point(220, 130), Size = new Size(90, 26) };
        var cancel = new SimpleButton { Text = "Cancel", Location = new Point(318, 130), Size = new Size(86, 26) };

        ok.Click += (_, _) =>
        {
            if (_from.DateTime >= _to.DateTime)
            {
                XtraMessageBox.Show(this, "The Start time must precede the End time.",
                    "Invalid Window", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            FromLocal = _from.DateTime;
            ToLocal = _to.DateTime;
            DialogResult = DialogResult.OK;
            Close();
        };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void ConfigureDateTime(DateEdit edit)
    {
        edit.Properties.DisplayFormat.FormatType = FormatType.DateTime;
        edit.Properties.DisplayFormat.FormatString = _dateTimeFormat;

        edit.Properties.EditFormat.FormatType = FormatType.DateTime;
        edit.Properties.EditFormat.FormatString = _dateTimeFormat;

        edit.Properties.EditMask = _dateTimeFormat;
        edit.Properties.UseMaskAsDisplayFormat = true;

        edit.Properties.CalendarTimeEditing = DevExpress.Utils.DefaultBoolean.True;
        edit.Properties.CalendarView = DevExpress.XtraEditors.Repository.CalendarView.Classic;
    }
    private void AddRow(string caption, DateEdit editor, int y)
    {
        var lbl = new LabelControl { Text = caption, Location = new Point(16, y + 3), Size = new Size(60, 18) };
        Controls.Add(lbl);
        editor.Location = new Point(90, y);
        editor.Width = 220;
        Controls.Add(editor);
    }

    /// <summary>
    /// Retitles the dialog so the same picker can serve the audit report, the alarm
    /// report and anything else that needs a local wall-clock window. Call before
    /// ShowDialog; the defaults (today 00:00 -> now) are unchanged.
    /// </summary>
    public void Configure(string title, string hint)
    {
        Text = title;
        _intro.Text = hint;
    }

    /// <summary>Preloads the picker with a known window, e.g. a selected batch's start/end.</summary>
    public void Preset(DateTime fromLocal, DateTime toLocal)
    {
        _from.DateTime = fromLocal;
        _to.DateTime = toLocal > fromLocal ? toLocal : fromLocal.AddMinutes(1);
    }

    private void OnOk(object? sender, EventArgs e)
    {
        var from = _from.DateTime;
        var to = _to.DateTime;
        if (to <= from)
        {
            XtraMessageBox.Show(this, "The 'To' time must be later than the 'From' time.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        FromLocal = from;
        ToLocal = to;
        DialogResult = DialogResult.OK;
        Close();
    }
}
}
