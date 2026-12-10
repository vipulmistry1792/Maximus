using System.Drawing;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace Maximus.Reporting.Desktop.UI;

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
    private LabelControl _intro = null!;

    public DateTime FromLocal { get; private set; }
    public DateTime ToLocal { get; private set; }

    public AuditRangeForm()
    {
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
            Text = "Times are in local site time. SYSTEM entries are excluded automatically.",
            AutoSizeMode = LabelAutoSizeMode.None,
        };
        intro.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        intro.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");
        intro.Location = new Point(16, 12);
        intro.Size = new Size(388, 32);
        Controls.Add(intro);

        ConfigureDateTime(_from);
        ConfigureDateTime(_to);

        AddRow("From", _from, 56);
        AddRow("To", _to, 90);

        var ok = new SimpleButton { Text = "Show Report", Width = 110, Height = 28 };
        var cancel = new SimpleButton { Text = "Cancel", Width = 96, Height = 28 };
        ok.Location = new Point(ClientSize.Width - 16 - 110 - 8 - 96, ClientSize.Height - 40);
        cancel.Location = new Point(ClientSize.Width - 16 - 96, ClientSize.Height - 40);
        ok.Click += OnOk;
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    //private static void ConfigureDateTime(DateEdit edit)
    //{
    //    edit.Properties.DisplayFormat.FormatType = FormatType.DateTime;
    //    edit.Properties.DisplayFormat.FormatString = "dd-MMM-yyyy HH:mm";
    //    edit.Properties.EditFormat.FormatType = FormatType.DateTime;
    //    edit.Properties.EditFormat.FormatString = "dd-MMM-yyyy HH:mm";
    //    edit.Properties.Mask.MaskType = DevExpress.XtraEditors.Mask.MaskType.DateTime;
    //    edit.Properties.Mask.EditMask = "dd-MMM-yyyy HH:mm";
    //    edit.Properties.Mask.UseMaskAsDisplayFormat = true;
    //    edit.Properties.VistaTimeProperties.Visible = DefaultBoolean.True;
    //    edit.Properties.VistaTimeProperties.VisibleInVista = DefaultBoolean.True;
    //}
    private static void ConfigureDateTime(DateEdit edit)
    {
        edit.Properties.DisplayFormat.FormatType = FormatType.DateTime;
        edit.Properties.DisplayFormat.FormatString = "dd-MMM-yyyy HH:mm:ss";

        edit.Properties.EditFormat.FormatType = FormatType.DateTime;
        edit.Properties.EditFormat.FormatString = "dd-MMM-yyyy HH:mm:ss";

        edit.Properties.EditMask = "dd-MMM-yyyy HH:mm:ss";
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
