using System;
using System.Drawing;
using System.Windows.Forms;
using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.UserSkins;
using DevExpress.XtraEditors;

namespace Maximus.Auth.WinCC.Forms;

/// <summary>
/// Configures unified modern DevExpress LookAndFeel for all Auth forms
/// matching the WinCC industrial SCADA theme and Maximus.Reporting.WinCC.
/// </summary>
public static class DevExpressThemeHelper
{
    private static bool _initialized;

    public static void InitializeTheme()
    {
        if (_initialized) return;
        try
        {
            SkinManager.EnableFormSkins();

            // Set modern industrial dark skin
            var lf = UserLookAndFeel.Default;
            try
            {
                lf.SetSkinStyle("Office 2019 Black");
            }
            catch
            {
                try
                {
                    lf.SetSkinStyle("DevExpress Dark Style");
                }
                catch
                {
                    try
                    {
                        lf.SetSkinStyle(SkinStyle.DarkSide);
                    }
                    catch { }
                }
            }

            // High DPI support
            WindowsFormsSettings.SetDPIAware();
            WindowsFormsSettings.DefaultFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            WindowsFormsSettings.DefaultMenuFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            _initialized = true;
        }
        catch { }
    }

    public static void ApplyFormStyle(XtraForm form, string title, int width, int height)
    {
        InitializeTheme();
        form.Text = title;
        form.ClientSize = new Size(width, height);
        form.StartPosition = FormStartPosition.CenterScreen;
        form.FormBorderStyle = FormBorderStyle.FixedDialog;
        form.MaximizeBox = false;
        form.MinimizeBox = false;
        form.ShowInTaskbar = false;
        form.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        form.KeyPreview = true;
        form.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                form.Close();
            }
        };
    }
}
