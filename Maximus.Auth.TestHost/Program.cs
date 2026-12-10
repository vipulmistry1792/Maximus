using System;
using System.Windows.Forms;

namespace Maximus.Auth.TestHost;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Crucial for WinForms + WPF interop: prevent WPF from terminating the WinForms message loop when a WPF window closes
        try
        {
            if (System.Windows.Application.Current == null)
            {
                new System.Windows.Application
                {
                    ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown
                };
            }
            else
            {
                System.Windows.Application.Current.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;
            }
        }
        catch { }

        try
        {
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Fatal Error starting Test Host:\n\n{ex.Message}\n\nStack:\n{ex.StackTrace}",
                "WinCC Auth Test Host - Startup Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}

