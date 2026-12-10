using System.Windows;
using System.Windows.Controls;
using Maximus.Auth.Wpf.ViewModels;

namespace Maximus.Auth.Wpf.Views;

public partial class LoginView : UserControl
{
    private bool _isSyncing;

    public LoginView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            TxtUsername.Focus();
            if (DataContext is LoginViewModel vm)
            {
                vm.PropertyChanged -= OnViewModelPropertyChanged;
                vm.PropertyChanged += OnViewModelPropertyChanged;
                SyncPasswordToBox(vm.Password);
            }
        };
        DataContextChanged += OnDataContextChanged;

        // Reset inactivity timer on user activity and handle Escape key to close
        PreviewMouseMove += (_, _) =>
        {
            if (DataContext is LoginViewModel vm) vm.ResetAutoCloseTimer();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (DataContext is LoginViewModel vm)
            {
                vm.ResetAutoCloseTimer();
                if (e.Key == System.Windows.Input.Key.Escape)
                {
                    vm.CloseCommand.Execute(null);
                    e.Handled = true;
                }
            }
        };
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is LoginViewModel oldVm)
        {
            oldVm.PropertyChanged -= OnViewModelPropertyChanged;
        }
        if (e.NewValue is LoginViewModel newVm)
        {
            newVm.PropertyChanged += OnViewModelPropertyChanged;
            SyncPasswordToBox(newVm.Password);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not LoginViewModel vm) return;

        if (e.PropertyName == nameof(LoginViewModel.Password))
        {
            SyncPasswordToBox(vm.Password);
        }
        else if (e.PropertyName == nameof(LoginViewModel.IsPasswordVisible))
        {
            if (vm.IsPasswordVisible)
            {
                TxtPassword.Focus();
                TxtPassword.CaretIndex = TxtPassword.Text.Length;
            }
            else
            {
                SyncPasswordToBox(vm.Password);
                PwdBox.Focus();
            }
        }
    }

    private void SyncPasswordToBox(string? password)
    {
        if (_isSyncing) return;
        _isSyncing = true;
        try
        {
            var target = password ?? string.Empty;
            if (PwdBox.Password != target)
            {
                PwdBox.Password = target;
            }
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void PwdBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        if (DataContext is LoginViewModel vm && sender is PasswordBox pb)
        {
            if (vm.Password != pb.Password)
            {
                _isSyncing = true;
                try
                {
                    vm.Password = pb.Password;
                }
                finally
                {
                    _isSyncing = false;
                }
            }
        }
    }
}
