using System;
using System.Drawing;
using System.Windows.Forms;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace Maximus.Reporting.BlenderWinCC.UI
{
    /// <summary>
    /// Single-signature dialog for Checked-By / Approved-By sign-off on a loaded
    /// batch. Captures username + password + reason. Password is not validated
    /// against any store in this release (the WinCC picture is already behind the
    /// WinCC user login) but the field is captured so a site with a policy can
    /// enable server-side validation later without a UI change.
    ///
    /// <para>The dialog returns the captured values via <see cref="UserName"/>,
    /// <see cref="Password"/>, <see cref="Reason"/> when
    /// <see cref="Form.DialogResult"/> is <see cref="DialogResult.OK"/>.</para>
    /// </summary>
    public sealed class SignOffForm : XtraForm
    {
        private readonly TextEdit _user = new TextEdit();
        private readonly TextEdit _pass = new TextEdit();
        private readonly MemoEdit _reason = new MemoEdit();

        public string UserName { get; private set; } = string.Empty;
        public string Password { get; private set; } = string.Empty;
        public string Reason   { get; private set; } = string.Empty;

        public enum SignOffKind { Check, Approve }

        public SignOffForm(SignOffKind kind, string batchNo, string userName)
        {
            InitializeLayout(kind, batchNo);
            //_user.Text = Environment.UserName;
            _user.Text = userName ?? string.Empty;
        }

        private void InitializeLayout(SignOffKind kind, string batchNo)
        {
            var verb = kind == SignOffKind.Check ? "Check" : "Approve";
            Text = $"{verb} Batch \u2014 {batchNo}";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(440, 260);
            ShowInTaskbar = false;

            var intro = new LabelControl
            {
                Text = kind == SignOffKind.Check
                    ? "You are about to mark this batch as CHECKED. Enter your credentials and a reason."
                    : "You are about to APPROVE this batch. Enter your credentials and a reason.",
                AutoSizeMode = LabelAutoSizeMode.None,
                Location = new Point(16, 12),
                Size = new Size(408, 32),
            };
            intro.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            intro.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");
            Controls.Add(intro);

            AddRow("User",     _user, 56);
            _pass.Properties.PasswordChar = '\u2022';
            AddRow("Password", _pass, 88);

            var lblReason = new LabelControl { Text = "Reason", Location = new Point(16, 120), AutoSizeMode = LabelAutoSizeMode.None, Size = new Size(60, 18) };
            _reason.Location = new Point(80, 120);
            _reason.Size = new Size(344, 80);
            Controls.Add(lblReason);
            Controls.Add(_reason);

            var ok = new SimpleButton
            {
                Text = verb,
                Width = 110,
                Height = 30,
                Location = new Point(ClientSize.Width - 16 - 110 - 8 - 96, ClientSize.Height - 44),
            };
            ok.Appearance.BackColor = kind == SignOffKind.Check
                ? Color.FromArgb(37, 99, 235)
                : Color.FromArgb(22, 163, 74);
            ok.Appearance.ForeColor = Color.White;
            ok.Appearance.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            ok.Appearance.Options.UseBackColor = true;
            ok.Appearance.Options.UseForeColor = true;
            ok.Appearance.Options.UseFont = true;

            var cancel = new SimpleButton
            {
                Text = "Cancel",
                Width = 96,
                Height = 30,
                Location = new Point(ClientSize.Width - 16 - 96, ClientSize.Height - 44),
            };

            ok.Click += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(_user.Text))
                {
                    XtraMessageBox.Show("User is required.", "Sign-off",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (string.IsNullOrWhiteSpace(_pass.Text))
                {
                    XtraMessageBox.Show("Password is required.", "Sign-off",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (string.IsNullOrWhiteSpace(_reason.Text))
                {
                    XtraMessageBox.Show("Reason is required.", "Sign-off",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                UserName = _user.Text.Trim();
                Password = _pass.Text;
                Reason   = _reason.Text.Trim();
                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void AddRow(string caption, TextEdit edit, int y)
        {
            var lbl = new LabelControl { Text = caption, Location = new Point(16, y + 4), AutoSizeMode = LabelAutoSizeMode.None, Size = new Size(60, 18) };
            edit.Location = new Point(80, y);
            edit.Size = new Size(344, 24);
            Controls.Add(lbl);
            Controls.Add(edit);
        }
    }
}
