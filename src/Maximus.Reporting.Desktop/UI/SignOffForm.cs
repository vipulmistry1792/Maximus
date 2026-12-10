using System.Drawing;
using DevExpress.XtraEditors;
using Maximus.Reporting.Desktop.Services;

namespace Maximus.Reporting.Desktop.UI;

/// <summary>
/// 21 CFR Part 11 electronic signature dialog. Captures the signer's declared identity,
/// the meaning of the signature and a reason, and returns an <see cref="ESignature"/>.
///
/// NOTE ON IDENTITY: this project has no user/credential store, so the password field is
/// an attestation gesture only — it is never stored or transmitted, and the identity is
/// not verified here. In a validated deployment, wire the OK handler to your directory
/// (AD) or the platform user table before accepting the signature. The audit record
/// stores identity, meaning, reason and timestamp — never the password.
/// </summary>
public sealed class SignOffForm : XtraForm
{
    private readonly TextEdit _user = new();
    private readonly TextEdit _password = new();
    private readonly ComboBoxEdit _meaning = new();
    private readonly ComboBoxEdit _reason = new();
    private readonly MemoEdit _comment = new();
    private readonly LabelControl _context = new();

    public ESignature? Signature { get; private set; }

    public SignOffForm()
    {
        InitializeLayout();
    }

    public void Initialize(SignatureMeaning defaultMeaning, string contextText)
    {
        _meaning.EditValue = defaultMeaning.ToString();
        _context.Text = contextText;
        //_user.Text = _host.UserName;
        ActiveControl = _password;
    }

    private void InitializeLayout()
    {
        Text = "Electronic Signature — 21 CFR Part 11";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, 330);
        ShowInTaskbar = false;

        _context.AutoSizeMode = LabelAutoSizeMode.None;
        _context.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _context.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");
        Add(_context, 16, 12, 428, 34);

        int y = 56;
        AddRow("User name", _user, ref y);
        _password.Properties.PasswordChar = '\u25CF';
        AddRow("Password (attestation)", _password, ref y);

        _meaning.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        _meaning.Properties.Items.AddRange(Enum.GetNames(typeof(SignatureMeaning)));
        AddRow("Meaning", _meaning, ref y);

        _reason.Properties.Items.AddRange(new object[]
        {
            "Routine batch review",
            "Batch release",
            "Deviation review",
            "Reprint of controlled copy",
            "QA verification",
        });
        AddRow("Reason", _reason, ref y);

        AddRow("Comment (optional)", _comment, ref y, height: 56);

        var ok = new SimpleButton { Text = "Sign", Width = 96, Height = 28 };
        var cancel = new SimpleButton { Text = "Cancel", Width = 96, Height = 28 };
        ok.Location = new Point(ClientSize.Width - 16 - 96 - 8 - 96, ClientSize.Height - 40);
        cancel.Location = new Point(ClientSize.Width - 16 - 96, ClientSize.Height - 40);
        ok.Click += OnSign;
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void AddRow(string caption, BaseEdit editor, ref int y, int height = 22)
    {
        var lbl = new LabelControl { Text = caption };
        Add(lbl, 16, y + 3, 150, 18);
        editor.Location = new Point(170, y);
        editor.Width = 274;
        editor.Height = height;
        if (editor is MemoEdit memo)
        {
            memo.Properties.MaxLength = 512;
        }
        Controls.Add(editor);
        y += height + 12;
    }

    private void Add(Control c, int x, int y, int w, int h)
    {
        c.Location = new Point(x, y);
        c.Size = new Size(w, h);
        Controls.Add(c);
    }

    private void OnSign(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_user.Text))
        {
            XtraMessageBox.Show(this, "User name is required.", "Signature", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(_password.Text))
        {
            XtraMessageBox.Show(this, "Password attestation is required.", "Signature", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (_meaning.EditValue is null || string.IsNullOrWhiteSpace(_meaning.Text))
        {
            XtraMessageBox.Show(this, "Select the meaning of the signature.", "Signature", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(_reason.Text))
        {
            XtraMessageBox.Show(this, "A reason for signing is required.", "Signature", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var meaning = Enum.TryParse<SignatureMeaning>(_meaning.Text, out var m) ? m : SignatureMeaning.Reviewed;
        Signature = new ESignature(
            UserName: _user.Text.Trim(),
            Meaning: meaning,
            Reason: _reason.Text.Trim(),
            Comment: string.IsNullOrWhiteSpace(_comment.Text) ? null : _comment.Text.Trim(),
            SignedAtLocal: DateTime.Now);

        // Password is deliberately not stored or included in the signature manifest.
        DialogResult = DialogResult.OK;
        Close();
    }
}
