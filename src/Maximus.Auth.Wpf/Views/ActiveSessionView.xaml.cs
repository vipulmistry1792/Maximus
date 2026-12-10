using System;
using System.Windows;
using System.Windows.Controls;

namespace Maximus.Auth.Wpf.Views;

public partial class ActiveSessionView : UserControl
{
    public event Action? LogoutRequested;
    public event Action? ChangePasswordRequested;

    public ActiveSessionView()
    {
        InitializeComponent();
        BtnLogout.Click += (_, _) => LogoutRequested?.Invoke();
        BtnChangePassword.Click += (_, _) => ChangePasswordRequested?.Invoke();
    }

    public void SetSession(string username, string? displayName, string? groupName, DateTime loginTime)
    {
        TxtUsername.Text = string.IsNullOrWhiteSpace(username) ? "<none>" : username;
        TxtDisplayName.Text = string.IsNullOrWhiteSpace(displayName) ? "<not specified>" : displayName;
        TxtGroup.Text = string.IsNullOrWhiteSpace(groupName) ? "Default User" : groupName;
        TxtLoginTime.Text = loginTime.ToString("yyyy-MM-dd HH:mm:ss");
    }
}

