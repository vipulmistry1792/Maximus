using System;
using System.Drawing;
using System.Windows.Forms;
using Maximus.Auth.Core.Models;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Maximus.Auth.WinCC.Forms;

/// <summary>
/// Modern DevExpress Active Session Panel displayed when an operator is logged in.
/// Provides DevExpress buttons for operator logout, password change, and administrative tasks.
/// </summary>
public sealed class DevExpressActiveSessionPanel : XtraUserControl
{
    private LabelControl _lblOperator = null!;
    private LabelControl _lblRole = null!;
    private LabelControl _lblSessionTime = null!;

    public event Action? LogoutRequested;
    public event Action? ChangePasswordRequested;
    public event Action? UserManagementRequested;
    public event Action? GroupManagementRequested;
    public event Action? SecuritySettingsRequested;
    public event Action? AuditLogRequested;

    public DevExpressActiveSessionPanel()
    {
        DevExpressThemeHelper.InitializeTheme();
        InitializeUi();
    }

    private void InitializeUi()
    {
        SuspendLayout();
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(15, 23, 42); // #0F172A

        var pnlCard = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(20)
        };
        Controls.Add(pnlCard);

        int curY = 15;

        // Active Session Badge
        var lblStatusBadge = new LabelControl
        {
            Text = "● ACTIVE SCADA OPERATOR SESSION",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = Color.LimeGreen,
            Location = new Point(20, curY),
            Parent = pnlCard
        };
        curY += 32;

        // Operator Details Group
        var grpInfo = new GroupControl
        {
            Text = "Session Information",
            Location = new Point(20, curY),
            Size = new Size(390, 115),
            Parent = pnlCard
        };
        grpInfo.AppearanceCaption.Font = new Font("Segoe UI", 9f, FontStyle.Bold);

        _lblOperator = new LabelControl
        {
            Text = "Operator: -",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Location = new Point(15, 30),
            Parent = grpInfo
        };

        _lblRole = new LabelControl
        {
            Text = "Role / Group: -",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            Location = new Point(15, 56),
            Parent = grpInfo
        };

        _lblSessionTime = new LabelControl
        {
            Text = "Login Time: -",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            Location = new Point(15, 80),
            Parent = grpInfo
        };
        curY += 130;

        // Operator Actions
        var btnChangePwd = new SimpleButton
        {
            Text = "Change Password",
            Location = new Point(20, curY),
            Size = new Size(185, 38),
            Parent = pnlCard,
            Cursor = Cursors.Hand
        };
        btnChangePwd.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        btnChangePwd.Click += (s, e) => ChangePasswordRequested?.Invoke();

        var btnLogout = new SimpleButton
        {
            Text = "Logout Session",
            Location = new Point(215, curY),
            Size = new Size(195, 38),
            Parent = pnlCard,
            Cursor = Cursors.Hand
        };
        btnLogout.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        btnLogout.Click += (s, e) => LogoutRequested?.Invoke();
        curY += 50;

        // Admin Management Actions
        var btnUsers = new SimpleButton
        {
            Text = "User Administration",
            Location = new Point(20, curY),
            Size = new Size(185, 36),
            Parent = pnlCard,
            Cursor = Cursors.Hand
        };
        btnUsers.Click += (s, e) => UserManagementRequested?.Invoke();

        var btnGroups = new SimpleButton
        {
            Text = "Group Permissions",
            Location = new Point(215, curY),
            Size = new Size(195, 36),
            Parent = pnlCard,
            Cursor = Cursors.Hand
        };
        btnGroups.Click += (s, e) => GroupManagementRequested?.Invoke();
        curY += 46;

        var btnPolicy = new SimpleButton
        {
            Text = "Security Policy",
            Location = new Point(20, curY),
            Size = new Size(185, 36),
            Parent = pnlCard,
            Cursor = Cursors.Hand
        };
        btnPolicy.Click += (s, e) => SecuritySettingsRequested?.Invoke();

        var btnAudit = new SimpleButton
        {
            Text = "21 CFR Part 11 Audit",
            Location = new Point(215, curY),
            Size = new Size(195, 36),
            Parent = pnlCard,
            Cursor = Cursors.Hand
        };
        btnAudit.Click += (s, e) => AuditLogRequested?.Invoke();

        ResumeLayout(false);
    }

    public void SetSession(string username, string displayName, string groupName, DateTime loginTime)
    {
        _lblOperator.Text = $"Operator: {username} ({displayName})";
        _lblRole.Text = $"Role / Group: {groupName}";
        _lblSessionTime.Text = $"Login Time: {loginTime:yyyy-MM-dd HH:mm:ss}";
    }
}

