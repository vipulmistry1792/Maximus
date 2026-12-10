using DevExpress.XtraEditors;
using System;
using System.Drawing;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace Maximus.Reporting.BlenderWinCC.UI
{
    /// <summary>
    /// Prompts for administrator password to unlock the Report Designer tab and configuration tools.
    /// </summary>
    public sealed class PasswordPromptForm : XtraForm
    {
        private readonly TextEdit _passwordBox = new TextEdit();
        private readonly SimpleButton _okButton = new SimpleButton();
        private readonly SimpleButton _cancelButton = new SimpleButton();
        private readonly LabelControl _intro = new LabelControl();
        private readonly LabelControl _errorLabel = new LabelControl();
        private readonly string _expectedPassword;
        private int _failedAttempts;
        private DateTime _lockedUntilUtc = DateTime.MinValue;

        public bool IsAuthenticated { get; private set; }

        public PasswordPromptForm(string expectedPassword)
        {
            _expectedPassword = expectedPassword ?? string.Empty;
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Text = "Unlock Report Designer";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(380, 160);
            ShowInTaskbar = false;

            _intro.Text = "Enter administrator password to enable Report Designer:";
            _intro.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");
            _intro.Location = new Point(20, 16);
            _intro.Size = new Size(340, 20);
            Controls.Add(_intro);

            _passwordBox.Properties.PasswordChar = '●';
            _passwordBox.Location = new Point(20, 42);
            _passwordBox.Size = new Size(340, 24);
            _passwordBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    VerifyAndSubmit();
                }
            };
            Controls.Add(_passwordBox);

            _errorLabel.Text = string.Empty;
            _errorLabel.Appearance.ForeColor = Color.Red;
            _errorLabel.Location = new Point(20, 72);
            _errorLabel.Size = new Size(340, 18);
            Controls.Add(_errorLabel);

            _okButton.Text = "Unlock";
            _okButton.Location = new Point(190, 105);
            _okButton.Size = new Size(80, 28);
            _okButton.Click += (_, _) => VerifyAndSubmit();
            Controls.Add(_okButton);

            _cancelButton.Text = "Cancel";
            _cancelButton.DialogResult = DialogResult.Cancel;
            _cancelButton.Location = new Point(280, 105);
            _cancelButton.Size = new Size(80, 28);
            Controls.Add(_cancelButton);

            AcceptButton = _okButton;
            CancelButton = _cancelButton;
        }

        private void VerifyAndSubmit()
        {
            if (DateTime.UtcNow < _lockedUntilUtc)
            {
                var secs = Math.Max(1, (int)(_lockedUntilUtc - DateTime.UtcNow).TotalSeconds);
                _errorLabel.Text = $"Too many failed attempts. Wait {secs}s.";
                return;
            }

            if (string.IsNullOrWhiteSpace(_expectedPassword))
            {
                _errorLabel.Text = "Designer password not configured in INI [Security].";
                return;
            }

            var entered = _passwordBox.Text ?? string.Empty;
            if (VerifySecret(entered, _expectedPassword))
            {
                IsAuthenticated = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _failedAttempts++;
                if (_failedAttempts >= 5)
                {
                    _lockedUntilUtc = DateTime.UtcNow.AddSeconds(30);
                    _failedAttempts = 0;
                    _errorLabel.Text = "Locked for 30s due to repeated invalid passwords.";
                }
                else
                {
                    _errorLabel.Text = "Invalid password. Access denied.";
                }
                _passwordBox.SelectAll();
                _passwordBox.Focus();
            }
        }

        private static bool VerifySecret(string entered, string stored)
        {
            // Supports hashed format: PBKDF2:<iterations>:<saltHex>:<hashHex>
            if (stored.StartsWith("PBKDF2:", StringComparison.Ordinal))
            {
                var parts = stored.Split(':');
                if (parts.Length == 4 && int.TryParse(parts[1], out int iterations) && iterations >= 10000)
                {
                    try
                    {
                        var salt = HexToBytes(parts[2]);
                        var expected = HexToBytes(parts[3]);
                        using var kdf = new Rfc2898DeriveBytes(entered, salt, iterations, HashAlgorithmName.SHA256);
                        var actual = kdf.GetBytes(expected.Length);
                        return FixedTimeEqualsBytes(actual, expected);
                    }
                    catch
                    {
                        return false;
                    }
                }
                return false;
            }

            // Constant-time UTF-8 SHA-256 comparison to avoid timing leaks on configured password
            using var sha = SHA256.Create();
            var h1 = sha.ComputeHash(Encoding.UTF8.GetBytes(entered));
            var h2 = sha.ComputeHash(Encoding.UTF8.GetBytes(stored));
            return FixedTimeEqualsBytes(h1, h2);
        }

        private static bool FixedTimeEqualsBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        private static byte[] HexToBytes(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return bytes;
        }
    }
}
