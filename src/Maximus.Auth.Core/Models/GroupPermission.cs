using System;

namespace Maximus.Auth.Core.Models;

/// <summary>
/// Domain model representing dbo.GroupPermissions in CCS_720.
/// Maps role definitions, session timeouts, and Level 1..6 security permission flags for WinCC SCADA.
/// </summary>
public sealed class GroupPermission
{
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string? Purpose { get; set; }
    public int LoginTimeout { get; set; } = 15;
    public int LoginType { get; set; } = 1;

    public bool Permission1 { get; set; }
    public bool Permission2 { get; set; }
    public bool Permission3 { get; set; }
    public bool Permission4 { get; set; }
    public bool Permission5 { get; set; }
    public bool Permission6 { get; set; }

    /// <summary>0 = Active, 1 = Inactive.</summary>
    public int Is_Active { get; set; }
    public bool IsActive => Is_Active == 0;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

