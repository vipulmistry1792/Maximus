using System.Windows.Controls;
using Maximus.Auth.Wpf.ViewModels;

namespace Maximus.Auth.Wpf.Views;

public partial class SecuritySettingsView : UserControl
{
    private bool _isLoaded;

    public SecuritySettingsView()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (!_isLoaded && DataContext is SecuritySettingsViewModel vm)
            {
                _isLoaded = true;
                await vm.LoadSettingsAsync();
            }
        };
    }
}

