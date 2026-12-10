using System.Windows.Controls;
using Maximus.Auth.Wpf.ViewModels;

namespace Maximus.Auth.Wpf.Views;

public partial class UserManagementView : UserControl
{
    public UserManagementView()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is UserManagementViewModel vm)
            {
                await vm.LoadDataAsync();
            }
        };
    }
}

