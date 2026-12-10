using System.Windows.Controls;
using Maximus.Auth.Wpf.ViewModels;

namespace Maximus.Auth.Wpf.Views;

public partial class AuditLogView : UserControl
{
    public AuditLogView()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is AuditLogViewModel vm)
            {
                await vm.LoadLogsAsync();
            }
        };
    }
}

