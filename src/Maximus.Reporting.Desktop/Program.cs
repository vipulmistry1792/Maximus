using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Maximus.Reporting.Desktop.Composition;
using Maximus.Reporting.Desktop.Configuration;
using Maximus.Reporting.Desktop.UI;
using System.Windows.Forms;
namespace Maximus.Reporting.Desktop;

using WinFormsApplication = System.Windows.Forms.Application;
internal static class Program
{

    [STAThread]
    private static void Main()
    {
        // Configure per-monitor DPI awareness and auto scaling for varied screen resolutions
        WinFormsApplication.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        WindowsFormsSettings.SetDPIAware();
        WindowsFormsSettings.LoadApplicationSettings();
        WinFormsApplication.EnableVisualStyles();
        WinFormsApplication.SetCompatibleTextRenderingDefault(false);
        WindowsFormsSettings.EnableFormSkins();

        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        var services = new ServiceCollection();
        services.AddCcsReporting(config);
        using var provider = services.BuildServiceProvider();

        // Apply the configured skin so the shell, preview and designer share one look.
        var opts = provider.GetRequiredService<ReportingOptions>();
        DevExpress.Skins.SkinManager.EnableFormSkins();
        try { UserLookAndFeel.Default.SetSkinStyle(opts.Skin); }
        catch { UserLookAndFeel.Default.SetSkinStyle("The Bezier"); }

        try
        {
            var lic = provider.GetService<Maximus.Licensing.ILicenseService>();
            var licOpts = provider.GetService<Maximus.Licensing.LicensingOptions>();
            if (lic != null && licOpts != null)
            {
#if !DEBUG
                licOpts.Enforce = true;
#endif
                var licResult = lic.Refresh();
                if (!licResult.IsValid && licOpts.Enforce)
                {
                    XtraMessageBox.Show(
                        $"License Validation Failed: {licResult.Reason}\n\nPlease install a valid license file for machine '{licOpts.Machine}'.",
                        "CCS Batch Reporting — License Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            var mainForm = provider.GetRequiredService<MainForm>();
            WinFormsApplication.Run(mainForm);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                $"The application failed to start:\n\n{ex.Message}\n\n" +
                "Check the connection string in appsettings.json (\"Ccs:Database\").",
                "CCS Batch Reporting", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
