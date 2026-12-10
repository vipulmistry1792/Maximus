-- ============================================================================
-- WinCC User Authentication & Audit System - Default Seeding & Legacy Migration
-- Database: WinCC_UserAuth
-- ============================================================================

USE [WinCC_UserAuth]
GO

-- 1. SEED DEFAULT SECURITY POLICY IF EMPTY
IF NOT EXISTS (SELECT 1 FROM dbo.SecuritySettings)
BEGIN
    INSERT INTO dbo.SecuritySettings (
        MinPasswordLength, MaxPasswordLength, MinSymbolChars, MinNumericChars, 
        MinAlphaChars, PasswordExpiryDays, ExpiryNotificationDays, 
        FailedLoginAttempts, AutoLogoutMinutes, PasswordHistoryCount, 
        RequireUppercase, RequireLowercase, LockoutDurationMinutes, LastUpdated
    )
    VALUES (
        8,   -- MinPasswordLength
        32,  -- MaxPasswordLength
        1,   -- MinSymbolChars
        1,   -- MinNumericChars
        1,   -- MinAlphaChars
        90,  -- PasswordExpiryDays (90 days)
        10,  -- ExpiryNotificationDays (warn 10 days before)
        3,   -- FailedLoginAttempts (lockout after 3 failures; 0=disabled)
        15,  -- AutoLogoutMinutes (15 min inactivity timeout)
        5,   -- PasswordHistoryCount (remember last 5 passwords)
        1,   -- RequireUppercase (enforced)
        1,   -- RequireLowercase (enforced)
        15,  -- LockoutDurationMinutes (auto-unlock after 15 min; 0=manual only)
        GETDATE()
    );
    PRINT 'Default SecuritySettings inserted successfully.';
END
ELSE
BEGIN
    PRINT 'SecuritySettings already exist. Skipped seeding.';
END
GO

-- 2. SEED DEFAULT USER GROUPS IF EMPTY
IF NOT EXISTS (SELECT 1 FROM dbo.GroupPermissions)
BEGIN
    SET IDENTITY_INSERT dbo.GroupPermissions ON;

    INSERT INTO dbo.GroupPermissions (GroupId, GroupName, Permission1, Permission2, Permission3, Permission4, Permission5, Permission6, Is_Active, CreatedAt, UpdatedAt)
    VALUES 
        (1, 'Administrator', 1, 1, 1, 1, 1, 1, 0, SYSDATETIME(), SYSDATETIME()),
        (2, 'Supervisor',    1, 1, 1, 1, 0, 0, 0, SYSDATETIME(), SYSDATETIME()),
        (3, 'Engineer',      1, 1, 1, 0, 0, 0, 0, SYSDATETIME(), SYSDATETIME()),
        (4, 'Operator',      1, 1, 0, 0, 0, 0, 0, SYSDATETIME(), SYSDATETIME()),
        (5, 'Viewer',        1, 0, 0, 0, 0, 0, 0, SYSDATETIME(), SYSDATETIME());

    SET IDENTITY_INSERT dbo.GroupPermissions OFF;
    PRINT 'Default GroupPermissions inserted successfully.';
END
GO

-- 3. SEED DEFAULT ADMINISTRATOR ACCOUNT IF USER TABLE IS EMPTY
-- Default Password is 'Admin@123'
-- SHA-1 Hash of 'Admin@123' = f865b53623b121fd34ee5426c792e5c33af8c227
IF NOT EXISTS (SELECT 1 FROM dbo.UserAccounts)
BEGIN
    INSERT INTO dbo.UserAccounts (
        Username, DisplayName, PasswordHash, GroupId, Is_Active, IsNew, IsBlocked, 
        IsDeleted, FailedLoginCount, LockoutUntil, LastLoginDate, PasswordChangedDate, 
        PasswordExpiryDate, CreatedBy, CreatedDate, ModifiedBy, ModifiedDate
    )
    VALUES (
        'admin',
        'System Administrator',
        'f865b53623b121fd34ee5426c792e5c33af8c227', -- 'Admin@123'
        1,                                          -- Administrator Group
        0,                                          -- Active (0=Active in this system)
        1,                                          -- IsNew=1 (must change password upon first login)
        0,                                          -- Not blocked
        0,                                          -- Not deleted
        0,                                          -- 0 failed attempts
        NULL,
        NULL,
        GETDATE(),
        DATEADD(DAY, 90, GETDATE()),
        'SYSTEM_SETUP',
        GETDATE(),
        'SYSTEM_SETUP',
        GETDATE()
    );
    
    DECLARE @NewAdminId INT = SCOPE_IDENTITY();
    
    -- Record in PasswordHistory
    INSERT INTO dbo.PasswordHistory (UserId, PasswordHash, ChangedDate, ChangedBy)
    VALUES (@NewAdminId, 'f865b53623b121fd34ee5426c792e5c33af8c227', GETDATE(), 'SYSTEM_SETUP');

    PRINT 'Default [admin] user account created with temporary password [Admin@123].';
END
GO

-- 4. OPTIONAL MIGRATION FROM LEGACY CCS_720 DATABASE (IF PRESENT)
IF EXISTS (SELECT name FROM sys.databases WHERE name = N'CCS_720')
BEGIN
    PRINT 'Detected legacy [CCS_720] database. Checking for migration data...';
    
    -- Migrate Groups if not existing
    INSERT INTO dbo.GroupPermissions (GroupName, Permission1, Permission2, Permission3, Permission4, Permission5, Permission6, Is_Active, CreatedAt, UpdatedAt)
    SELECT g.GroupName, g.Permission1, g.Permission2, g.Permission3, g.Permission4, g.Permission5, g.Permission6, g.Is_Active, SYSDATETIME(), SYSDATETIME()
    FROM [CCS_720].[dbo].[GroupPermissions] g
    WHERE NOT EXISTS (SELECT 1 FROM dbo.GroupPermissions tgt WHERE tgt.GroupName = g.GroupName);
    
    PRINT 'Groups from [CCS_720] synchronized.';
END
GO
