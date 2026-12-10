-- ============================================================================
-- IN-PLACE UPGRADE SCRIPT FOR EXISTING [CCS_720] DATABASE
-- Safe, Non-Destructive Migration: Preserves all existing users, passwords & logs
-- ============================================================================

USE [CCS_720]
GO

SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

PRINT '>>> Beginning in-place upgrade on database [CCS_720]...'
GO

-- ============================================================================
-- STEP 1: UPGRADE EXISTING TABLE SCHEMAS (ADD MISSING COLUMNS SAFELY)
-- ============================================================================

-- 1.1 Upgrade [SecuritySettings]
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.SecuritySettings') AND name = 'RequireUppercase')
BEGIN
    ALTER TABLE dbo.SecuritySettings ADD [RequireUppercase] BIT NOT NULL CONSTRAINT DF_Sec_RequireUpper DEFAULT (1);
    PRINT 'Added [RequireUppercase] to dbo.SecuritySettings';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.SecuritySettings') AND name = 'RequireLowercase')
BEGIN
    ALTER TABLE dbo.SecuritySettings ADD [RequireLowercase] BIT NOT NULL CONSTRAINT DF_Sec_RequireLower DEFAULT (1);
    PRINT 'Added [RequireLowercase] to dbo.SecuritySettings';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.SecuritySettings') AND name = 'LockoutDurationMinutes')
BEGIN
    ALTER TABLE dbo.SecuritySettings ADD [LockoutDurationMinutes] INT NOT NULL CONSTRAINT DF_Sec_LockoutDuration DEFAULT (15);
    PRINT 'Added [LockoutDurationMinutes] to dbo.SecuritySettings';
END
GO

-- 1.2 Upgrade [UserAccounts]
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'DisplayName')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [DisplayName] NVARCHAR(100) NULL;
    PRINT 'Added [DisplayName] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'FailedLoginCount')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [FailedLoginCount] INT NOT NULL CONSTRAINT DF_User_FailedLoginCount DEFAULT (0);
    PRINT 'Added [FailedLoginCount] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'LockoutUntil')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [LockoutUntil] DATETIME NULL;
    PRINT 'Added [LockoutUntil] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'LastLoginDate')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [LastLoginDate] DATETIME NULL;
    PRINT 'Added [LastLoginDate] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'PasswordChangedDate')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [PasswordChangedDate] DATETIME NULL CONSTRAINT DF_User_PwdChangedDate DEFAULT (GETDATE());
    PRINT 'Added [PasswordChangedDate] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'PasswordExpiryDate')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [PasswordExpiryDate] DATETIME NULL CONSTRAINT DF_User_PwdExpiryDate DEFAULT (DATEADD(DAY, 90, GETDATE()));
    PRINT 'Added [PasswordExpiryDate] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'PasswordSalt')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [PasswordSalt] NVARCHAR(64) NULL;
    PRINT 'Added [PasswordSalt] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'IsDeleted')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [IsDeleted] BIT NOT NULL CONSTRAINT DF_User_IsDeleted DEFAULT (0);
    PRINT 'Added [IsDeleted] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'CreatedBy')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [CreatedBy] NVARCHAR(50) NULL CONSTRAINT DF_User_CreatedBy DEFAULT ('MIGRATION');
    PRINT 'Added [CreatedBy] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'CreatedDate')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [CreatedDate] DATETIME NULL CONSTRAINT DF_User_CreatedDate DEFAULT (GETDATE());
    PRINT 'Added [CreatedDate] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'ModifiedBy')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [ModifiedBy] NVARCHAR(50) NULL;
    PRINT 'Added [ModifiedBy] to dbo.UserAccounts';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.UserAccounts') AND name = 'ModifiedDate')
BEGIN
    ALTER TABLE dbo.UserAccounts ADD [ModifiedDate] DATETIME NULL;
    PRINT 'Added [ModifiedDate] to dbo.UserAccounts';
END
GO

-- ============================================================================
-- STEP 2: CREATE NEW TABLES IF NOT EXISTING
-- ============================================================================

-- 2.1 [PasswordHistory]
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'PasswordHistory')
BEGIN
    CREATE TABLE dbo.PasswordHistory(
        [HistoryId] INT IDENTITY(1,1) NOT NULL,
        [UserId] INT NOT NULL,
        [PasswordHash] NVARCHAR(255) NOT NULL,
        [ChangedDate] DATETIME NOT NULL DEFAULT (GETDATE()),
        [ChangedBy] NVARCHAR(50) NULL,
        CONSTRAINT [PK_PasswordHistory] PRIMARY KEY CLUSTERED ([HistoryId] ASC)
    );

    ALTER TABLE dbo.PasswordHistory WITH CHECK ADD CONSTRAINT [FK_PasswordHistory_User] FOREIGN KEY([UserId])
    REFERENCES dbo.UserAccounts ([UserId])
    ON DELETE CASCADE;

    ALTER TABLE dbo.PasswordHistory CHECK CONSTRAINT [FK_PasswordHistory_User];
    PRINT 'Created table dbo.PasswordHistory with Foreign Key';
END
GO

-- 2.2 [AuditLog]
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'AuditLog')
BEGIN
    CREATE TABLE dbo.AuditLog(
        [AuditId] BIGINT IDENTITY(1,1) NOT NULL,
        [Timestamp] DATETIME NOT NULL DEFAULT (GETDATE()),
        [Username] NVARCHAR(50) NOT NULL DEFAULT (''),
        [EventType] NVARCHAR(50) NOT NULL,
        [Result] NVARCHAR(10) NOT NULL DEFAULT ('SUCCESS'),
        [Screen] NVARCHAR(100) NULL,
        [Station] NVARCHAR(100) NULL,
        [Details] NVARCHAR(500) NULL,
        [OldValue] NVARCHAR(255) NULL,
        [NewValue] NVARCHAR(255) NULL,
        [Reason] NVARCHAR(255) NULL,
        CONSTRAINT [PK_AuditLog] PRIMARY KEY CLUSTERED ([AuditId] ASC)
    );
    PRINT 'Created table dbo.AuditLog';
END
GO

-- 2.3 [AuditTrail]
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'AuditTrail')
BEGIN
    CREATE TABLE dbo.AuditTrail(
        [AuditId] BIGINT IDENTITY(1,1) NOT NULL,
        [EventTime] DATETIME2(7) NOT NULL DEFAULT (SYSDATETIME()),
        [Username] NVARCHAR(250) NOT NULL,
        [Action] NVARCHAR(MAX) NOT NULL,
        [Details] NVARCHAR(MAX) NULL,
        [IpAddress] NVARCHAR(MAX) NULL,
        [HostName] NVARCHAR(MAX) NULL,
        [OldValue] NVARCHAR(MAX) NULL,
        [NewValue] NVARCHAR(MAX) NULL,
        [Reason] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_AuditTrail] PRIMARY KEY CLUSTERED ([AuditId] ASC)
    );
    PRINT 'Created table dbo.AuditTrail';
END
GO



-- ============================================================================
-- STEP 3: BACKFILL DATA FOR EXISTING USERS
-- ============================================================================

-- Backfill DisplayName with Username if NULL
UPDATE dbo.UserAccounts
SET DisplayName = Username
WHERE DisplayName IS NULL OR DisplayName = '';

-- Backfill PasswordExpiryDate for existing active users so accounts don't expire immediately
UPDATE dbo.UserAccounts
SET PasswordExpiryDate = DATEADD(DAY, 90, GETDATE())
WHERE PasswordExpiryDate IS NULL;

-- Backfill PasswordHistory with each user's current password hash (if not already recorded)
INSERT INTO dbo.PasswordHistory (UserId, PasswordHash, ChangedDate, ChangedBy)
SELECT u.UserId, u.PasswordHash, GETDATE(), 'MIGRATION_INITIAL'
FROM dbo.UserAccounts u
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.PasswordHistory ph 
    WHERE ph.UserId = u.UserId AND ph.PasswordHash = u.PasswordHash
);

PRINT 'Backfilled DisplayName, PasswordExpiryDate, and seeded PasswordHistory for all existing users.';
GO

-- ============================================================================
-- STEP 4: INSTALL / REPLACE ALL 20 STORED PROCEDURES IN [CCS_720]
-- ============================================================================
USE [CCS_720]
GO
/****** Object:  StoredProcedure [dbo].[usp_BlockUser]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_BlockUser]
    @UserId    INT,
    @UpdatedBy NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Username NVARCHAR(50);
    SELECT @Username = Username FROM dbo.UserAccounts WHERE UserId = @UserId;

    IF @Username IS NULL
    BEGIN RAISERROR('User not found.', 16, 1); RETURN; END

    IF EXISTS (SELECT 1 FROM dbo.UserAccounts WHERE UserId=@UserId AND IsBlocked=3)
    BEGIN RAISERROR('System user cannot be blocked.', 16, 1); RETURN; END

    UPDATE dbo.UserAccounts
    SET IsBlocked=1, LockoutUntil=NULL, ModifiedBy=@UpdatedBy, ModifiedDate=GETDATE()
    WHERE UserId=@UserId;

    DECLARE @BlockMsg NVARCHAR(500);
    SET @BlockMsg = 'User ' + @Username + ' manually blocked by ' + ISNULL(@UpdatedBy, '');
    EXEC dbo.usp_LogAudit @Username=@UpdatedBy, @Action='ACCOUNT_LOCKED',
        @Details=@BlockMsg,
        @OldValue='Active', @NewValue='Blocked', @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_ChangePassword]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_ChangePassword]
    @Username       NVARCHAR(50),
    @OldPasswordHash NVARCHAR(255),   -- SHA1 hash of what user typed in Old Password field
    @NewPasswordHash NVARCHAR(255),   -- SHA1 hash of new password
    @UpdatedBy      NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @UserId INT, @StoredHash NVARCHAR(255), @IsNew TINYINT;

    -- Get user (active only)
    SELECT @UserId = UserId, @StoredHash = PasswordHash, @IsNew = ISNULL(IsNew, 0)
    FROM dbo.UserAccounts
    WHERE Username = @Username AND Is_Active = 0 AND IsDeleted = 0;

    IF @UserId IS NULL
    BEGIN
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='PASSWORD_CHANGE_FAILED',
            @Details='User not found or inactive', @Result='FAILURE';
        RAISERROR('User not found or account is inactive.', 16, 1);
        RETURN;
    END

    -- VERIFY OLD PASSWORD (hashed client-side, compared to stored hash)
    -- This is the KEY FIX: old password MUST be verified, not bypassed
    IF @StoredHash <> @OldPasswordHash
    BEGIN
        DECLARE @OldPassFailMsg NVARCHAR(500);
        SET @OldPassFailMsg = 'Incorrect current password provided by ' + ISNULL(@UpdatedBy, '');
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='PASSWORD_CHANGE_FAILED',
            @Details=@OldPassFailMsg,
            @Result='FAILURE';
        RAISERROR('Current password is incorrect.', 16, 1);
        RETURN;
    END

    -- CHECK NEW PASSWORD != OLD PASSWORD (same check)
    IF @StoredHash = @NewPasswordHash
    BEGIN
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='PASSWORD_CHANGE_FAILED',
            @Details='New password is same as current password', @Result='FAILURE';
        RAISERROR('New password must be different from current password.', 16, 1);
        RETURN;
    END

    -- CHECK PASSWORD HISTORY
    DECLARE @HistIsUsed BIT = 0;
    EXEC dbo.usp_CheckPasswordHistory @Username=@Username, @NewPasswordHash=@NewPasswordHash,
         @IsUsed=@HistIsUsed OUTPUT;

    IF @HistIsUsed = 1
    BEGIN
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='PASSWORD_CHANGE_FAILED',
            @Details='Password recently used — rejected by history policy', @Result='FAILURE';
        RAISERROR('This password was used recently. Please choose a different password.', 16, 1);
        RETURN;
    END

    -- SAVE CURRENT PASSWORD TO HISTORY
    INSERT INTO dbo.PasswordHistory (UserId, PasswordHash, ChangedDate, ChangedBy)
    VALUES (@UserId, @StoredHash, GETDATE(), @UpdatedBy);

    -- TRIM HISTORY: keep only PasswordHistoryCount most recent entries
    DECLARE @HistCount INT;
    SELECT @HistCount = ISNULL(PasswordHistoryCount, 0) FROM dbo.SecuritySettings;
    IF @HistCount > 0
    BEGIN
        DELETE FROM dbo.PasswordHistory
        WHERE UserId = @UserId
          AND HistoryId NOT IN (
                SELECT TOP (@HistCount) HistoryId
                FROM dbo.PasswordHistory WHERE UserId = @UserId
                ORDER BY ChangedDate DESC
              );
    END

    -- CALCULATE NEW EXPIRY DATE
    DECLARE @ExpiryDays INT, @ExpiryDate DATETIME;
    SELECT @ExpiryDays = ISNULL(PasswordExpiryDays, 0) FROM dbo.SecuritySettings;
    SET @ExpiryDate = CASE WHEN @ExpiryDays > 0 THEN DATEADD(DAY, @ExpiryDays, GETDATE()) ELSE NULL END;

    -- UPDATE USER RECORD
    UPDATE dbo.UserAccounts
    SET PasswordHash        = @NewPasswordHash,
        PasswordChangedDate = GETDATE(),
        PasswordExpiryDate  = @ExpiryDate,
        IsNew               = 0,            -- Clear first-login / admin-reset flag
        ModifiedBy          = @UpdatedBy,
        ModifiedDate        = GETDATE()
    WHERE UserId = @UserId;

    DECLARE @ChangeSuccessMsg NVARCHAR(500);
    SET @ChangeSuccessMsg = 'Password changed successfully by ' + ISNULL(@UpdatedBy, '');
    EXEC dbo.usp_LogAudit @Username=@Username, @Action='PASSWORD_CHANGED',
        @Details=@ChangeSuccessMsg,
        @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_CheckPasswordHistory]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_CheckPasswordHistory]
    @Username       NVARCHAR(50),
    @NewPasswordHash NVARCHAR(255),
    @IsUsed         BIT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET @IsUsed = 0;

    DECLARE @UserId INT, @HistoryCount INT;

    SELECT @UserId = UserId FROM dbo.UserAccounts WHERE Username = @Username AND Is_Active = 0;
    IF @UserId IS NULL RETURN;

    SELECT @HistoryCount = ISNULL(PasswordHistoryCount, 0)
    FROM dbo.SecuritySettings;

    IF @HistoryCount = 0 RETURN;  -- History disabled

    -- Check current password first
    IF EXISTS (SELECT 1 FROM dbo.UserAccounts WHERE UserId = @UserId AND PasswordHash = @NewPasswordHash)
    BEGIN SET @IsUsed = 1; RETURN; END

    -- Check history table
    IF EXISTS (
        SELECT 1 FROM dbo.PasswordHistory ph
        WHERE ph.UserId = @UserId
          AND ph.PasswordHash = @NewPasswordHash
          AND ph.HistoryId IN (
                SELECT TOP (@HistoryCount) HistoryId
                FROM dbo.PasswordHistory
                WHERE UserId = @UserId
                ORDER BY ChangedDate DESC
              )
    )
    BEGIN SET @IsUsed = 1; END
END
GO
/****** Object:  StoredProcedure [dbo].[usp_CreateGroup]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_CreateGroup]
    @GroupName   NVARCHAR(50),
    @GroupDesc   NVARCHAR(200) = NULL,
    @LoginTimeout INT = 15,
    @LoginType   INT = 1,
    @L1 INT = 0, @L2 INT = 0, @L3 INT = 0,
    @L4 INT = 0, @L5 INT = 0, @L6 INT = 0,
    @UpdatedBy   NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM dbo.GroupPermissions WHERE GroupName = @GroupName AND Is_Active = 0)
    BEGIN RAISERROR('Group name already exists.', 16, 1); RETURN; END

    INSERT INTO dbo.GroupPermissions
        (GroupName, Purpose, LoginTimeout, LoginType,
         Permission1, Permission2, Permission3, Permission4, Permission5, Permission6, Is_Active)
    VALUES
        (@GroupName, ISNULL(@GroupDesc,''), @LoginTimeout, @LoginType,
         @L1, @L2, @L3, @L4, @L5, @L6, 0);

    DECLARE @CreateGroupMsg NVARCHAR(500);
    SET @CreateGroupMsg = 'Group ' + @GroupName + ' created';
    EXEC dbo.usp_LogAudit @Username=@UpdatedBy, @Action='USER_CREATED',
        @Details=@CreateGroupMsg, @NewValue=@GroupName, @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_CreateUser]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_CreateUser]
    @Username     NVARCHAR(50),
    @PasswordHash NVARCHAR(255),
    @GroupId      INT,
    @UpdatedBy    NVARCHAR(50),
    @DisplayName  NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    -- Check duplicate (active users only)
    IF EXISTS (SELECT 1 FROM dbo.UserAccounts WHERE Username = @Username AND Is_Active = 0 AND IsDeleted = 0)
    BEGIN
        RAISERROR('Username already exists.', 16, 1);
        RETURN;
    END

    -- Check if soft-deleted username exists — block re-use by default
    -- (Policy: deleted usernames cannot be reused to prevent audit confusion)
    IF EXISTS (SELECT 1 FROM dbo.UserAccounts WHERE Username = @Username AND IsDeleted = 1)
    BEGIN
        RAISERROR('This username was previously deleted. Contact administrator to re-enable or choose a different username.', 16, 1);
        RETURN;
    END

    DECLARE @ExpiryDays INT;
    SELECT @ExpiryDays = ISNULL(PasswordExpiryDays, 90) FROM dbo.SecuritySettings;

    -- IsNew = 1: forces password change on first login
    INSERT INTO dbo.UserAccounts
        (Username, DisplayName, PasswordHash, GroupId, Is_Active, IsNew, IsBlocked,
         IsDeleted, FailedLoginCount, PasswordChangedDate, PasswordExpiryDate,
         CreatedBy, CreatedDate, ModifiedBy, ModifiedDate)
    VALUES
        (@Username,
         ISNULL(NULLIF(@DisplayName,''), @Username),
         @PasswordHash,
         @GroupId,
         0,       -- Is_Active = 0 = ACTIVE
         1,       -- IsNew = 1 = NEW USER (forces password change)
         0,       -- IsBlocked = 0 = not blocked
         0,       -- IsDeleted = 0
         0,       -- FailedLoginCount = 0
         GETDATE(),
         NULL,    -- PasswordExpiryDate NULL until first password set
         @UpdatedBy, GETDATE(), @UpdatedBy, GETDATE());

    DECLARE @CreateMsg NVARCHAR(500);
    SET @CreateMsg = 'User ' + @Username + ' created with default password. First login change required.';
    EXEC dbo.usp_LogAudit @Username=@UpdatedBy, @Action='USER_CREATED',
        @Details=@CreateMsg,
        @NewValue=@Username, @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_DeleteUser]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_DeleteUser]
    @UserId    INT,
    @UpdatedBy NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Username NVARCHAR(50);
    SELECT @Username = Username FROM dbo.UserAccounts WHERE UserId = @UserId;

    IF @Username IS NULL
    BEGIN RAISERROR('User not found.', 16, 1); RETURN; END

    -- Protect system users (IsBlocked=3)
    IF EXISTS (SELECT 1 FROM dbo.UserAccounts WHERE UserId=@UserId AND IsBlocked=3)
    BEGIN RAISERROR('This user cannot be deleted.', 16, 1); RETURN; END

    -- Soft delete: mark inactive AND deleted
    UPDATE dbo.UserAccounts
    SET Is_Active  = 1,      -- 1 = inactive (existing convention)
        IsDeleted  = 1,      -- 1 = logically deleted
        IsBlocked  = 1,      -- 1 = blocked (belt+suspenders: cannot login)
        ModifiedBy = @UpdatedBy,
        ModifiedDate = GETDATE()
    WHERE UserId = @UserId;

    DECLARE @DelMsg NVARCHAR(500);
    SET @DelMsg = 'User ' + @Username + ' soft-deleted. Login permanently blocked.';
    EXEC dbo.usp_LogAudit @Username=@UpdatedBy, @Action='USER_DELETED',
        @Details=@DelMsg,
        @OldValue=@Username, @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_ReenableUser] ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_ReenableUser]
    @UserId    INT,
    @UpdatedBy NVARCHAR(50) = N'SYSTEM'
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Username NVARCHAR(50);
    SELECT @Username = Username FROM dbo.UserAccounts WHERE UserId = @UserId;

    IF @Username IS NULL
    BEGIN RAISERROR('User not found.', 16, 1); RETURN; END

    -- Re-enable user: mark active, clear deleted, clear blocked, reset failed count
    UPDATE dbo.UserAccounts
    SET Is_Active        = 0,      -- 0 = ENABLED
        IsDeleted        = 0,      -- 0 = NOT DELETED
        IsBlocked        = 0,      -- 0 = UNBLOCKED
        FailedLoginCount = 0,
        LockoutUntil     = NULL,
        ModifiedBy       = @UpdatedBy,
        ModifiedDate     = GETDATE()
    WHERE UserId = @UserId;

    DECLARE @ReMsg NVARCHAR(500);
    SET @ReMsg = 'User ' + @Username + ' re-enabled and unblocked by ' + ISNULL(@UpdatedBy, 'SYSTEM');
    EXEC dbo.usp_LogAudit @Username=@UpdatedBy, @Action='USER_REENABLED',
        @Details=@ReMsg,
        @TargetUser=@Username, @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_EditGroup]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_EditGroup]
    @GroupId     INT,
    @GroupName   NVARCHAR(50),
    @GroupDesc   NVARCHAR(200) = NULL,
    @LoginTimeout INT = 15,
    @LoginType   INT = 1,
    @L1 INT = 0, @L2 INT = 0, @L3 INT = 0,
    @L4 INT = 0, @L5 INT = 0, @L6 INT = 0,
    @UpdatedBy   NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @OldName NVARCHAR(50);
    SELECT @OldName = GroupName FROM dbo.GroupPermissions WHERE GroupId = @GroupId;

    UPDATE dbo.GroupPermissions
    SET GroupName=@GroupName, Purpose=ISNULL(@GroupDesc,''),
        LoginTimeout=@LoginTimeout, LoginType=@LoginType,
        Permission1=@L1, Permission2=@L2, Permission3=@L3,
        Permission4=@L4, Permission5=@L5, Permission6=@L6
    WHERE GroupId=@GroupId;

    DECLARE @EditGroupMsg NVARCHAR(500);
    SET @EditGroupMsg = 'Group ' + ISNULL(@OldName,'') + ' modified';
    EXEC dbo.usp_LogAudit @Username=@UpdatedBy, @Action='PERMISSION_CHANGED',
        @Details=@EditGroupMsg,
        @OldValue=@OldName, @NewValue=@GroupName, @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_ForceLogoutUser]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_ForceLogoutUser]
    @Username  NVARCHAR(50),
    @UpdatedBy NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @ForcedLogoutMsg NVARCHAR(500);
    SET @ForcedLogoutMsg = 'User ' + @Username + ' forcibly logged out by ' + ISNULL(@UpdatedBy, '');
    EXEC dbo.usp_LogAudit @Username=@Username, @Action='FORCED_LOGOUT',
        @Details=@ForcedLogoutMsg,
        @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_GetActiveSessions]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_GetActiveSessions]
AS
BEGIN
    SET NOCOUNT ON;

    SELECT l.LogId, u.Username, g.GroupName,
           l.LoginTime, l.IpAddress
    FROM dbo.UserLoginLog l
    JOIN dbo.UserAccounts u ON l.UserId = u.UserId
    LEFT JOIN dbo.GroupPermissions g ON u.GroupId = g.GroupId
    WHERE l.LogoutTime IS NULL
      AND l.LoginStatus LIKE 'Success%';
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetAuditLog]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_GetAuditLog]
    @DateFrom  DATETIME     = NULL,
    @DateTo    DATETIME     = NULL,
    @Username  NVARCHAR(50) = NULL,
    @EventType NVARCHAR(50) = NULL,
    @Result    NVARCHAR(10) = NULL,
    @TopN      INT          = 1000
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (@TopN)
        AuditId, Timestamp, Username, EventType, Result,
        Screen, Station, Details, OldValue, NewValue, Reason
    FROM dbo.AuditLog
    WHERE
        (@DateFrom  IS NULL OR Timestamp >= @DateFrom)
        AND (@DateTo IS NULL OR Timestamp <= @DateTo)
        AND (@Username  IS NULL OR Username  LIKE '%' + @Username  + '%')
        AND (@EventType IS NULL OR EventType LIKE '%' + @EventType + '%')
        AND (@Result    IS NULL OR Result     = @Result)
    ORDER BY Timestamp DESC;
END
GO
/****** Object:  StoredProcedure [dbo].[usp_GetSecuritySettings]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_GetSecuritySettings]
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 1
        MinPasswordLength, MaxPasswordLength,
        MinSymbolChars, MinNumericChars, MinAlphaChars,
        PasswordExpiryDays, ExpiryNotificationDays,
        FailedLoginAttempts, AutoLogoutMinutes, PasswordHistoryCount,
        ISNULL(RequireUppercase, 1)        AS RequireUppercase,
        ISNULL(RequireLowercase, 1)        AS RequireLowercase,
        ISNULL(LockoutDurationMinutes, 0)  AS LockoutDurationMinutes
    FROM dbo.SecuritySettings;
END
GO
/****** Object:  StoredProcedure [dbo].[usp_GetUserPermissions]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_GetUserPermissions]
    @Username  NVARCHAR(50),
    @UpdatedBy NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        g.GroupName, g.LoginTimeout, g.LoginType,
        g.Permission1, g.Permission2,
        g.Permission3, g.Permission4,
        g.Permission5, g.Permission6
    FROM dbo.UserAccounts u
    INNER JOIN dbo.GroupPermissions g ON u.GroupId = g.GroupId
    WHERE u.Username = @Username AND u.Is_Active = 0 AND u.IsDeleted = 0;
END
GO
/****** Object:  StoredProcedure [dbo].[usp_LogAudit]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_LogAudit]
    @Username  NVARCHAR(50),
    @Action    NVARCHAR(50),
    @Details   NVARCHAR(500) = NULL,
    @OldValue  NVARCHAR(255) = NULL,
    @NewValue  NVARCHAR(255) = NULL,
    @Reason    NVARCHAR(255) = NULL,
    @Result    NVARCHAR(10)  = 'SUCCESS',
    @Screen    NVARCHAR(100) = NULL,
    @Station   NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.AuditLog
        (Timestamp, Username, EventType, Result, Screen, Station, Details, OldValue, NewValue, Reason)
    VALUES
        (GETDATE(), ISNULL(@Username,''), @Action, ISNULL(@Result,'SUCCESS'),
         @Screen, @Station, @Details, @OldValue, @NewValue, @Reason);
END
GO
/****** Object:  StoredProcedure [dbo].[usp_LoginUser]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_LoginUser]
    @Username           NVARCHAR(50),
    @PasswordHash       NVARCHAR(255),
    @IpAddress          NVARCHAR(50) = NULL,
    @UpdatedBy          NVARCHAR(50) = N'SYSTEM',
    @GroupId            INT  OUTPUT,
    @LoginStatus        INT  OUTPUT,
    @DaysToExpire       INT  OUTPUT,
    @ShowExpiryWarning  BIT  OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    -- Defaults
    SET @GroupId           = 0;
    SET @LoginStatus       = 4;   -- default: invalid
    SET @DaysToExpire      = 0;
    SET @ShowExpiryWarning = 0;

    DECLARE
        @UserId         INT,
        @StoredHash     NVARCHAR(255),
        @IsBlocked      TINYINT,
        @IsActive       INT,
        @IsDeleted      BIT,
        @IsNew          TINYINT,
        @FailedCount    INT,
        @LockoutUntil   DATETIME,
        @PasswordExpiry DATETIME,
        @MaxFailed      INT,
        @LockoutMin     INT,
        @WarnDays       INT,
        @ExpiryDays     INT,
        @GroupIdLocal   INT;

    -- Load security policy
    SELECT @MaxFailed  = ISNULL(FailedLoginAttempts, 0),
           @LockoutMin = ISNULL(LockoutDurationMinutes, 0),
           @WarnDays   = ISNULL(ExpiryNotificationDays, 7)
    FROM dbo.SecuritySettings;

    -- Lookup user — use COLLATE to ensure case-insensitive match regardless of DB collation
    SELECT
        @UserId        = UserId,
        @StoredHash    = PasswordHash,
        @IsBlocked     = ISNULL(IsBlocked, 0),
        @IsActive      = ISNULL(Is_Active, 1),
        @IsDeleted     = ISNULL(IsDeleted, 0),
        @IsNew         = ISNULL(IsNew, 0),
        @GroupIdLocal  = GroupId,
        @FailedCount   = ISNULL(FailedLoginCount, 0),
        @LockoutUntil  = LockoutUntil,
        @PasswordExpiry= PasswordExpiryDate
    FROM dbo.UserAccounts
    WHERE Username COLLATE SQL_Latin1_General_CP1_CI_AS = @Username;

    -- USER NOT FOUND — generic message (do not reveal user existence)
    IF @UserId IS NULL
    BEGIN
        SET @LoginStatus = 4;
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='LOGIN_FAILED',
            @Details='Invalid credentials (user not found)', @Result='FAILURE', @Station=@IpAddress;
        RETURN;
    END

    -- SOFT-DELETED user
    IF @IsDeleted = 1
    BEGIN
        SET @LoginStatus = 4;
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='LOGIN_FAILED',
            @Details='Login attempt on deleted account', @Result='FAILURE', @Station=@IpAddress;
        RETURN;
    END

    -- INACTIVE user (Is_Active = 1 means inactive in this system)
    IF @IsActive = 1
    BEGIN
        SET @LoginStatus = 4;
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='LOGIN_FAILED',
            @Details='Login attempt on inactive account', @Result='FAILURE', @Station=@IpAddress;
        RETURN;
    END

    -- SYSTEM-PROTECTED user (IsBlocked=3 = cannot be operated on)
    IF @IsBlocked = 3
    BEGIN
        -- System users bypass lockout — just verify password
        IF @StoredHash <> @PasswordHash
        BEGIN
            SET @LoginStatus = 4;
            EXEC dbo.usp_LogAudit @Username=@Username, @Action='LOGIN_FAILED',
                @Details='Invalid password for system user', @Result='FAILURE', @Station=@IpAddress;
            RETURN;
        END
        -- System user login success (skip all expiry checks)
        SET @GroupId      = @GroupIdLocal;
        SET @LoginStatus  = 1;
        UPDATE dbo.UserAccounts SET LastLoginDate=GETDATE(), FailedLoginCount=0 WHERE UserId=@UserId;
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='LOGIN_SUCCESS',
            @Details='System user logged in', @Result='SUCCESS', @Station=@IpAddress;
        RETURN;
    END

    -- LOCKED user — check if timed lockout has expired
    IF @IsBlocked = 1
    BEGIN
        IF @LockoutMin > 0 AND @LockoutUntil IS NOT NULL AND @LockoutUntil < GETDATE()
        BEGIN
            -- Auto-unlock after timed lockout
            UPDATE dbo.UserAccounts
            SET IsBlocked=0, LockoutUntil=NULL, FailedLoginCount=0,
                ModifiedBy='SYSTEM', ModifiedDate=GETDATE()
            WHERE UserId=@UserId;
            SET @IsBlocked   = 0;
            SET @FailedCount = 0;
            EXEC dbo.usp_LogAudit @Username=@Username, @Action='ACCOUNT_UNLOCKED',
                @Details='Auto-unlocked after lockout duration expired', @Result='SUCCESS';
        END
        ELSE
        BEGIN
            SET @LoginStatus = 3;
            EXEC dbo.usp_LogAudit @Username=@Username, @Action='LOGIN_FAILED',
                @Details='Login attempt on blocked/locked account', @Result='FAILURE', @Station=@IpAddress;
            RETURN;
        END
    END

    -- VERIFY PASSWORD
    IF @StoredHash <> @PasswordHash
    BEGIN
        SET @FailedCount = @FailedCount + 1;

        -- If @MaxFailed > 0, lockout is ACTIVE. If @MaxFailed = 0, lockout is DISABLED
        IF @MaxFailed > 0 AND @FailedCount >= @MaxFailed
        BEGIN
            -- Lock account
            DECLARE @LockUntil DATETIME = NULL;
            IF @LockoutMin > 0 SET @LockUntil = DATEADD(MINUTE, @LockoutMin, GETDATE());

            UPDATE dbo.UserAccounts
            SET FailedLoginCount=@FailedCount, IsBlocked=1,
                LockoutUntil=@LockUntil, ModifiedBy='SYSTEM', ModifiedDate=GETDATE()
            WHERE UserId=@UserId;

            SET @LoginStatus = 3;
            DECLARE @LockMsg NVARCHAR(500);
            SET @LockMsg = 'Account locked after ' + CAST(@FailedCount AS NVARCHAR)
                          + ' failed attempts. Lockout: '
                          + CASE WHEN @LockoutMin > 0 THEN CAST(@LockoutMin AS NVARCHAR)+' min'
                                 ELSE 'Manual unlock required (duration disabled)' END;
            EXEC dbo.usp_LogAudit @Username=@Username, @Action='ACCOUNT_LOCKED',
                @Details=@LockMsg,
                @Result='FAILURE', @Station=@IpAddress;
        END
        ELSE
        BEGIN
            UPDATE dbo.UserAccounts
            SET FailedLoginCount=@FailedCount, ModifiedBy='SYSTEM', ModifiedDate=GETDATE()
            WHERE UserId=@UserId;

            SET @LoginStatus = 4;
            DECLARE @FailMsg NVARCHAR(500);
            IF @MaxFailed > 0
                SET @FailMsg = 'Invalid password. Attempt ' + CAST(@FailedCount AS NVARCHAR)
                              + ' of ' + CAST(@MaxFailed AS NVARCHAR);
            ELSE
                SET @FailMsg = 'Invalid password. Attempt ' + CAST(@FailedCount AS NVARCHAR)
                              + ' (Lockout disabled)';
            EXEC dbo.usp_LogAudit @Username=@Username, @Action='LOGIN_FAILED',
                @Details=@FailMsg,
                @Result='FAILURE', @Station=@IpAddress;
        END
        RETURN;
    END

    -- PASSWORD CORRECT — reset failed count
    UPDATE dbo.UserAccounts
    SET FailedLoginCount=0, LastLoginDate=GETDATE(), ModifiedBy='SYSTEM', ModifiedDate=GETDATE()
    WHERE UserId=@UserId;

    -- IS NEW / FIRST LOGIN check (handled BEFORE password check so flow is correct)
    -- NOTE: CHECK_NEW_LOGIN() in VBScript already handles IsNew=1/3 BEFORE calling this SP.
    -- This is a safety net in case someone calls usp_LoginUser directly.
    IF @IsNew = 1 OR @IsNew = 3
    BEGIN
        SET @GroupId     = @GroupIdLocal;
        SET @LoginStatus = 2;   -- Treat as "expired" to force password change screen
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='FIRST_LOGIN_ATTEMPT',
            @Details='User must change password before accessing system', @Result='SUCCESS', @Station=@IpAddress;
        RETURN;
    END

    -- PASSWORD EXPIRY check
    IF @PasswordExpiry IS NOT NULL AND @PasswordExpiry < GETDATE()
    BEGIN
        SET @GroupId     = @GroupIdLocal;
        SET @LoginStatus = 2;
        EXEC dbo.usp_LogAudit @Username=@Username, @Action='PASSWORD_EXPIRED',
            @Details='Password expired, must change', @Result='FAILURE', @Station=@IpAddress;
        RETURN;
    END

    -- EXPIRY WARNING
    IF @PasswordExpiry IS NOT NULL
    BEGIN
        SET @DaysToExpire = DATEDIFF(DAY, GETDATE(), @PasswordExpiry);
        DECLARE @WarnDaysLocal INT;
        SELECT @WarnDaysLocal = ISNULL(ExpiryNotificationDays, 7) FROM dbo.SecuritySettings;
        IF @DaysToExpire <= @WarnDaysLocal AND @DaysToExpire >= 0
        BEGIN
            SET @ShowExpiryWarning = 1;
            DECLARE @WarnMsg NVARCHAR(500);
            SET @WarnMsg = 'Password expires in ' + CAST(@DaysToExpire AS NVARCHAR) + ' days';
            EXEC dbo.usp_LogAudit @Username=@Username, @Action='PASSWORD_EXPIRY_WARNING',
                @Details=@WarnMsg,
                @Result='SUCCESS', @Station=@IpAddress;
        END
    END

    -- SUCCESS
    SET @GroupId     = @GroupIdLocal;
    SET @LoginStatus = 1;
    EXEC dbo.usp_LogAudit @Username=@Username, @Action='LOGIN_SUCCESS',
        @Details='User logged in successfully', @Result='SUCCESS', @Station=@IpAddress;
END
GO
/****** Object:  StoredProcedure [dbo].[usp_LogUnauthorizedAccess]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_LogUnauthorizedAccess]
    @Username   NVARCHAR(50),
    @Screen     NVARCHAR(100),
    @Permission NVARCHAR(50),
    @Station    NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @UnauthMsg NVARCHAR(500);
    SET @UnauthMsg = 'Attempted access to ' + ISNULL(@Screen,'') + ' requiring permission: ' + ISNULL(@Permission,'');
    EXEC dbo.usp_LogAudit
        @Username = @Username,
        @Action   = 'UNAUTHORIZED_ACCESS',
        @Details  = @UnauthMsg,
        @Screen   = @Screen,
        @Station  = @Station,
        @Result   = 'FAILURE';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_ResetPasswordByAdmin]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_ResetPasswordByAdmin]
    @Username        NVARCHAR(50),
    @TempPasswordHash NVARCHAR(255),
    @UpdatedBy       NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @UserId INT;
    SELECT @UserId = UserId FROM dbo.UserAccounts
    WHERE Username = @Username AND Is_Active = 0 AND IsDeleted = 0;

    IF @UserId IS NULL
    BEGIN RAISERROR('User not found or inactive.', 16, 1); RETURN; END

    -- Save current password to history before resetting
    INSERT INTO dbo.PasswordHistory (UserId, PasswordHash, ChangedDate, ChangedBy)
    SELECT UserId, PasswordHash, GETDATE(), @UpdatedBy
    FROM dbo.UserAccounts WHERE UserId = @UserId;

    UPDATE dbo.UserAccounts
    SET PasswordHash   = @TempPasswordHash,
        IsNew          = 3,          -- Admin reset: force password change on next login
        IsBlocked      = 0,          -- Unblock if previously locked
        LockoutUntil   = NULL,
        FailedLoginCount = 0,
        ModifiedBy     = @UpdatedBy,
        ModifiedDate   = GETDATE()
    WHERE UserId = @UserId;

    DECLARE @AdminResetMsg NVARCHAR(500);
    SET @AdminResetMsg = 'Admin reset password for user ' + @Username + '. User must change on next login.';
    EXEC dbo.usp_LogAudit @Username=@UpdatedBy, @Action='USER_UPDATED',
        @Details=@AdminResetMsg,
        @OldValue='', @NewValue='TEMP_PASSWORD_SET', @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_SetPasswordNewLogin]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_SetPasswordNewLogin]
    @Username           NVARCHAR(50),
    @NewPasswordHash    NVARCHAR(255),
    @PasswordExpiryDays INT,
    @UpdatedBy          NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @UserId INT, @StoredHash NVARCHAR(255);

    SELECT @UserId = UserId, @StoredHash = PasswordHash
    FROM dbo.UserAccounts
    WHERE Username = @Username AND Is_Active = 0 AND IsDeleted = 0;

    IF @UserId IS NULL
    BEGIN
        RAISERROR('User not found or account is inactive.', 16, 1);
        RETURN;
    END

    -- Prevent reuse of default/temp password
    IF @StoredHash = @NewPasswordHash
    BEGIN
        RAISERROR('You cannot reuse your initial/temporary password. Please choose a new password.', 16, 1);
        RETURN;
    END

    -- Save temp password to history
    INSERT INTO dbo.PasswordHistory (UserId, PasswordHash, ChangedDate, ChangedBy)
    VALUES (@UserId, @StoredHash, GETDATE(), @UpdatedBy);

    -- Calculate expiry
    DECLARE @ExpiryDate DATETIME;
    SET @ExpiryDate = CASE WHEN @PasswordExpiryDays > 0
                           THEN DATEADD(DAY, @PasswordExpiryDays, GETDATE())
                           ELSE NULL END;

    UPDATE dbo.UserAccounts
    SET PasswordHash        = @NewPasswordHash,
        PasswordChangedDate = GETDATE(),
        PasswordExpiryDate  = @ExpiryDate,
        IsNew               = 0,
        ModifiedBy          = @UpdatedBy,
        ModifiedDate        = GETDATE()
    WHERE UserId = @UserId;

    DECLARE @FirstLoginSuccessMsg NVARCHAR(500);
    SET @FirstLoginSuccessMsg = 'First login password set successfully by ' + ISNULL(@UpdatedBy, '');
    EXEC dbo.usp_LogAudit @Username=@Username, @Action='FIRST_LOGIN_PASSWORD_CHANGED',
        @Details=@FirstLoginSuccessMsg,
        @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_UnblockUser]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_UnblockUser]
    @UserId    INT,
    @UpdatedBy NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Username NVARCHAR(50);
    SELECT @Username = Username FROM dbo.UserAccounts WHERE UserId = @UserId;

    IF @Username IS NULL
    BEGIN RAISERROR('User not found.', 16, 1); RETURN; END

    UPDATE dbo.UserAccounts
    SET IsBlocked=0, LockoutUntil=NULL, FailedLoginCount=0,
        ModifiedBy=@UpdatedBy, ModifiedDate=GETDATE()
    WHERE UserId=@UserId;

    DECLARE @UnblockMsg NVARCHAR(500);
    SET @UnblockMsg = 'User ' + @Username + ' manually unblocked by ' + ISNULL(@UpdatedBy, '');
    EXEC dbo.usp_LogAudit @Username=@UpdatedBy, @Action='ACCOUNT_UNLOCKED',
        @Details=@UnblockMsg,
        @OldValue='Blocked', @NewValue='Active', @Result='SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_UpdateSecuritySettings]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_UpdateSecuritySettings]
    @MinPasswordLength      INT,
    @MaxPasswordLength      INT,
    @MinSymbolChars         INT,
    @MinNumericChars        INT,
    @MinAlphaChars          INT,
    @PasswordExpiryDays     INT,
    @ExpiryNotificationDays INT,
    @FailedLoginAttempts    INT,
    @AutoLogoutMinutes      INT,
    @PasswordHistoryCount   INT,
    @UpdatedBy              NVARCHAR(50),
    @RequireUppercase       BIT  = 1,
    @RequireLowercase       BIT  = 1,
    @LockoutDurationMinutes INT  = 0
AS
BEGIN
    SET NOCOUNT ON;

    -- Validate minimums
    IF @MinPasswordLength < 6 SET @MinPasswordLength = 6;
    IF @MaxPasswordLength < @MinPasswordLength SET @MaxPasswordLength = @MinPasswordLength + 16;
    IF @FailedLoginAttempts < 0 SET @FailedLoginAttempts = 0;        -- 0 = Lockout disabled
    IF @LockoutDurationMinutes < 0 SET @LockoutDurationMinutes = 0;  -- 0 = Manual unlock only (timer disabled)

    UPDATE dbo.SecuritySettings
    SET MinPasswordLength      = @MinPasswordLength,
        MaxPasswordLength      = @MaxPasswordLength,
        MinSymbolChars         = @MinSymbolChars,
        MinNumericChars        = @MinNumericChars,
        MinAlphaChars          = @MinAlphaChars,
        PasswordExpiryDays     = @PasswordExpiryDays,
        ExpiryNotificationDays = @ExpiryNotificationDays,
        FailedLoginAttempts    = @FailedLoginAttempts,
        AutoLogoutMinutes      = @AutoLogoutMinutes,
        PasswordHistoryCount   = @PasswordHistoryCount,
        RequireUppercase       = @RequireUppercase,
        RequireLowercase       = @RequireLowercase,
        LockoutDurationMinutes = @LockoutDurationMinutes;

    EXEC dbo.usp_LogAudit
        @Username = @UpdatedBy,
        @Action   = 'SECURITY_SETTING_CHANGED',
        @Details  = 'Security settings updated',
        @Result   = 'SUCCESS';
END
GO
/****** Object:  StoredProcedure [dbo].[usp_UpdateUserGroup]    Script Date: 17-11-2026 12:38:33 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER PROCEDURE [dbo].[usp_UpdateUserGroup]
    @UserId    INT,
    @GroupId   INT,
    @UpdatedBy NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Username NVARCHAR(50), @OldGroupId INT, @OldGroupName NVARCHAR(50), @NewGroupName NVARCHAR(50);

    SELECT @Username = Username, @OldGroupId = GroupId
    FROM dbo.UserAccounts WHERE UserId = @UserId;

    SELECT @OldGroupName = GroupName FROM dbo.GroupPermissions WHERE GroupId = @OldGroupId;
    SELECT @NewGroupName = GroupName FROM dbo.GroupPermissions WHERE GroupId = @GroupId;

    UPDATE dbo.UserAccounts
    SET GroupId=@GroupId, ModifiedBy=@UpdatedBy, ModifiedDate=GETDATE()
    WHERE UserId=@UserId;

    DECLARE @GroupChangeMsg NVARCHAR(500);
    SET @GroupChangeMsg = 'Group changed for user ' + ISNULL(@Username,'') + ' from ' + ISNULL(@OldGroupName,'?') + ' to ' + ISNULL(@NewGroupName,'?');
    EXEC dbo.usp_LogAudit @Username=@UpdatedBy, @Action='ROLE_CHANGED',
        @Details=@GroupChangeMsg,
        @OldValue=@OldGroupName, @NewValue=@NewGroupName, @Result='SUCCESS';
END
GO
