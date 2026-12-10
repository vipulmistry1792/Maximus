-- ============================================================================
-- Script: Auth_Schema_And_Procedures_CCS720.sql
-- Database: CCS_720
-- Description: Creates / alters tables and stored procedures for .NET-based
--              User Authentication & Password Management Control for Siemens WinCC.
-- Compatibility: SQL Server 2016+, Preserves existing data, Idempotent.
-- ============================================================================

USE [CCS_720];
GO

-- ============================================================================
-- 1. Table: dbo.SecuritySettings
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'SecuritySettings')
BEGIN
    CREATE TABLE [dbo].[SecuritySettings] (
        [Id]                      INT IDENTITY(1,1) PRIMARY KEY,
        [MinPasswordLength]       INT NOT NULL DEFAULT 8,
        [MaxPasswordLength]       INT NOT NULL DEFAULT 32,
        [MinAlphaChars]           INT NOT NULL DEFAULT 1,
        [MinNumericChars]         INT NOT NULL DEFAULT 1,
        [MinSymbolChars]          INT NOT NULL DEFAULT 1,
        [RequireUppercase]        BIT NOT NULL DEFAULT 1,
        [RequireLowercase]        BIT NOT NULL DEFAULT 1,
        [MinUppercaseChars]       INT NOT NULL DEFAULT 1,
        [MinLowercaseChars]       INT NOT NULL DEFAULT 1,
        [PasswordExpiryDays]      INT NOT NULL DEFAULT 90,
        [ExpiryNotificationDays]  INT NOT NULL DEFAULT 10,
        [FailedLoginAttempts]     INT NOT NULL DEFAULT 3,
        [LockoutDurationMinutes]  INT NOT NULL DEFAULT 15,
        [PasswordHistoryCount]    INT NOT NULL DEFAULT 5,
        [AutoLogoutMinutes]       INT NOT NULL DEFAULT 15,
        [LastUpdated]             DATETIME NOT NULL DEFAULT GETDATE()
    );

    -- Seed default policies
    INSERT INTO [dbo].[SecuritySettings] (
        [MinPasswordLength], [MaxPasswordLength], [MinAlphaChars], [MinNumericChars],
        [MinSymbolChars], [RequireUppercase], [RequireLowercase], [PasswordExpiryDays],
        [ExpiryNotificationDays], [FailedLoginAttempts], [LockoutDurationMinutes],
        [PasswordHistoryCount], [AutoLogoutMinutes], [LastUpdated]
    ) VALUES (
        8, 32, 1, 1, 1, 1, 1, 90, 10, 3, 15, 5, 15, GETDATE()
    );
END
ELSE
BEGIN
    -- Ensure all columns exist if table was partially created
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'MaxPasswordLength')
        ALTER TABLE [dbo].[SecuritySettings] ADD [MaxPasswordLength] INT NOT NULL DEFAULT 32;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'MinAlphaChars')
        ALTER TABLE [dbo].[SecuritySettings] ADD [MinAlphaChars] INT NOT NULL DEFAULT 1;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'MinNumericChars')
        ALTER TABLE [dbo].[SecuritySettings] ADD [MinNumericChars] INT NOT NULL DEFAULT 1;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'MinSymbolChars')
        ALTER TABLE [dbo].[SecuritySettings] ADD [MinSymbolChars] INT NOT NULL DEFAULT 1;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'RequireUppercase')
        ALTER TABLE [dbo].[SecuritySettings] ADD [RequireUppercase] BIT NOT NULL DEFAULT 1;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'RequireLowercase')
        ALTER TABLE [dbo].[SecuritySettings] ADD [RequireLowercase] BIT NOT NULL DEFAULT 1;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'MinUppercaseChars')
        ALTER TABLE [dbo].[SecuritySettings] ADD [MinUppercaseChars] INT NOT NULL DEFAULT 1;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'MinLowercaseChars')
        ALTER TABLE [dbo].[SecuritySettings] ADD [MinLowercaseChars] INT NOT NULL DEFAULT 1;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'PasswordExpiryDays')
        ALTER TABLE [dbo].[SecuritySettings] ADD [PasswordExpiryDays] INT NOT NULL DEFAULT 90;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'ExpiryNotificationDays')
        ALTER TABLE [dbo].[SecuritySettings] ADD [ExpiryNotificationDays] INT NOT NULL DEFAULT 10;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'FailedLoginAttempts')
        ALTER TABLE [dbo].[SecuritySettings] ADD [FailedLoginAttempts] INT NOT NULL DEFAULT 3;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'LockoutDurationMinutes')
        ALTER TABLE [dbo].[SecuritySettings] ADD [LockoutDurationMinutes] INT NOT NULL DEFAULT 15;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'PasswordHistoryCount')
        ALTER TABLE [dbo].[SecuritySettings] ADD [PasswordHistoryCount] INT NOT NULL DEFAULT 5;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'AutoLogoutMinutes')
        ALTER TABLE [dbo].[SecuritySettings] ADD [AutoLogoutMinutes] INT NOT NULL DEFAULT 15;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SecuritySettings' AND COLUMN_NAME = 'LastUpdated')
        ALTER TABLE [dbo].[SecuritySettings] ADD [LastUpdated] DATETIME NOT NULL DEFAULT GETDATE();
END
GO

-- ============================================================================
-- 2. Table: dbo.UserAccounts
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'UserAccounts')
BEGIN
    CREATE TABLE [dbo].[UserAccounts] (
        [UserId]               INT IDENTITY(1,1) PRIMARY KEY,
        [Username]             NVARCHAR(50) NOT NULL UNIQUE,
        [PasswordHash]         NVARCHAR(255) NOT NULL,
        [PasswordSalt]         NVARCHAR(64) NULL,
        [DisplayName]          NVARCHAR(100) NULL,
        [GroupId]              INT NOT NULL DEFAULT 1,
        [Is_Active]            INT NOT NULL DEFAULT 0,    -- 0 = Active, 1 = Inactive
        [IsDeleted]            BIT NOT NULL DEFAULT 0,    -- 0 = Not Deleted, 1 = Deleted
        [IsBlocked]            INT NOT NULL DEFAULT 0,    -- 0 = Normal, 1 = Blocked/Locked, 3 = Special System User
        [IsNew]                INT NOT NULL DEFAULT 0,    -- 0 = Normal, 1 or 3 = Must change password
        [FailedAttempts]       INT NOT NULL DEFAULT 0,
        [FailedLoginCount]     INT NOT NULL DEFAULT 0,
        [LockoutUntil]         DATETIME NULL,
        [LastLogin]            DATETIME2 NULL,
        [LastLoginDate]        DATETIME NULL,
        [PasswordChangedDate]  DATETIME NULL,
        [PasswordExpiryDate]   DATETIME NULL,
        [PasswordExpiry]       DATE NULL,
        [CreatedAt]            DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        [CreatedDate]          DATETIME NOT NULL DEFAULT GETDATE(),
        [CreatedBy]            NVARCHAR(50) NULL,
        [UpdatedAt]            DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        [ModifiedDate]         DATETIME NOT NULL DEFAULT GETDATE(),
        [ModifiedBy]           NVARCHAR(50) NULL
    );

    -- Seed an initial administrator user if empty (Password: Velox@123)
    -- SHA-1: 345cbb607684d084eeeb51fa97df57cf8e11a144 (or plain legacy format for initial bootstrap)
    INSERT INTO [dbo].[UserAccounts] (
        [Username], [PasswordHash], [DisplayName], [GroupId], [Is_Active],
        [IsDeleted], [IsBlocked], [IsNew], [CreatedBy], [CreatedDate]
    ) VALUES (
        'Administrator', 'Velox@123', 'System Administrator', 1, 0, 0, 0, 1, 'SETUP', GETDATE()
    );
END
ELSE
BEGIN
    -- Ensure all columns exist in existing UserAccounts table
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'DisplayName')
        ALTER TABLE [dbo].[UserAccounts] ADD [DisplayName] NVARCHAR(100) NULL;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'PasswordSalt')
        ALTER TABLE [dbo].[UserAccounts] ADD [PasswordSalt] NVARCHAR(64) NULL;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'Is_Active')
        ALTER TABLE [dbo].[UserAccounts] ADD [Is_Active] INT NOT NULL DEFAULT 0;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'IsDeleted')
        ALTER TABLE [dbo].[UserAccounts] ADD [IsDeleted] BIT NOT NULL DEFAULT 0;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'IsBlocked')
        ALTER TABLE [dbo].[UserAccounts] ADD [IsBlocked] INT NOT NULL DEFAULT 0;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'IsNew')
        ALTER TABLE [dbo].[UserAccounts] ADD [IsNew] INT NOT NULL DEFAULT 0;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'FailedAttempts')
        ALTER TABLE [dbo].[UserAccounts] ADD [FailedAttempts] INT NOT NULL DEFAULT 0;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'FailedLoginCount')
        ALTER TABLE [dbo].[UserAccounts] ADD [FailedLoginCount] INT NOT NULL DEFAULT 0;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'LockoutUntil')
        ALTER TABLE [dbo].[UserAccounts] ADD [LockoutUntil] DATETIME NULL;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'LastLogin')
        ALTER TABLE [dbo].[UserAccounts] ADD [LastLogin] DATETIME2 NULL;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'LastLoginDate')
        ALTER TABLE [dbo].[UserAccounts] ADD [LastLoginDate] DATETIME NULL;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'PasswordChangedDate')
        ALTER TABLE [dbo].[UserAccounts] ADD [PasswordChangedDate] DATETIME NULL;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'PasswordExpiryDate')
        ALTER TABLE [dbo].[UserAccounts] ADD [PasswordExpiryDate] DATETIME NULL;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'PasswordExpiry')
        ALTER TABLE [dbo].[UserAccounts] ADD [PasswordExpiry] DATE NULL;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'CreatedAt')
        ALTER TABLE [dbo].[UserAccounts] ADD [CreatedAt] DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME();
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'CreatedDate')
        ALTER TABLE [dbo].[UserAccounts] ADD [CreatedDate] DATETIME NOT NULL DEFAULT GETDATE();
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'CreatedBy')
        ALTER TABLE [dbo].[UserAccounts] ADD [CreatedBy] NVARCHAR(50) NULL;
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'UpdatedAt')
        ALTER TABLE [dbo].[UserAccounts] ADD [UpdatedAt] DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME();
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'ModifiedDate')
        ALTER TABLE [dbo].[UserAccounts] ADD [ModifiedDate] DATETIME NOT NULL DEFAULT GETDATE();
    IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'UserAccounts' AND COLUMN_NAME = 'ModifiedBy')
        ALTER TABLE [dbo].[UserAccounts] ADD [ModifiedBy] NVARCHAR(50) NULL;
END
GO

-- ============================================================================
-- 3. Table: dbo.PasswordHistory
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'PasswordHistory')
BEGIN
    CREATE TABLE [dbo].[PasswordHistory] (
        [Id]           INT IDENTITY(1,1) PRIMARY KEY,
        [UserId]       INT NOT NULL,
        [PasswordHash] NVARCHAR(255) NOT NULL,
        [PasswordSalt] NVARCHAR(64) NULL,
        [ChangedDate]  DATETIME NOT NULL DEFAULT GETDATE(),
        CONSTRAINT [FK_PasswordHistory_UserAccounts] FOREIGN KEY ([UserId]) REFERENCES [dbo].[UserAccounts]([UserId])
    );
    CREATE INDEX [IX_PasswordHistory_UserId_Date] ON [dbo].[PasswordHistory]([UserId], [ChangedDate] DESC);
END
GO

-- ============================================================================
-- 4. Table: dbo.AuditLog
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = 'AuditLog')
BEGIN
    CREATE TABLE [dbo].[AuditLog] (
        [Id]         INT IDENTITY(1,1) PRIMARY KEY,
        [Username]   NVARCHAR(50) NULL,
        [Action]     NVARCHAR(100) NOT NULL,
        [Details]    NVARCHAR(MAX) NULL,
        [OldValue]   NVARCHAR(MAX) NULL,
        [NewValue]   NVARCHAR(MAX) NULL,
        [Reason]     NVARCHAR(255) NULL,
        [Result]     NVARCHAR(50) NULL,
        [Screen]     NVARCHAR(100) NULL,
        [Station]    NVARCHAR(100) NULL,
        [Timestamp]  DATETIME NOT NULL DEFAULT GETDATE()
    );
    CREATE INDEX [IX_AuditLog_Timestamp] ON [dbo].[AuditLog]([Timestamp] DESC);
    CREATE INDEX [IX_AuditLog_Username] ON [dbo].[AuditLog]([Username]);
END
GO

-- ============================================================================
-- 5. Stored Procedure: dbo.usp_GetSecuritySettings
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_GetSecuritySettings]
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 1
        [Id], [MinPasswordLength], [MaxPasswordLength], [MinAlphaChars],
        [MinNumericChars], [MinSymbolChars], [RequireUppercase], [RequireLowercase],
        [MinUppercaseChars], [MinLowercaseChars],
        [PasswordExpiryDays], [ExpiryNotificationDays], [FailedLoginAttempts],
        [LockoutDurationMinutes], [PasswordHistoryCount], [AutoLogoutMinutes],
        [LastUpdated]
    FROM [dbo].[SecuritySettings]
    ORDER BY [Id] DESC;
END
GO

-- ============================================================================
-- 6. Stored Procedure: dbo.usp_UpdateSecuritySettings
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_UpdateSecuritySettings]
    @MinPasswordLength       INT,
    @MaxPasswordLength       INT,
    @MinAlphaChars           INT,
    @MinNumericChars         INT,
    @MinSymbolChars          INT,
    @RequireUppercase        BIT,
    @RequireLowercase        BIT,
    @PasswordExpiryDays      INT,
    @ExpiryNotificationDays  INT,
    @FailedLoginAttempts     INT,
    @LockoutDurationMinutes  INT,
    @PasswordHistoryCount    INT,
    @AutoLogoutMinutes       INT,
    @ModifiedBy              NVARCHAR(50) = NULL,
    @MinUppercaseChars       INT = 1,
    @MinLowercaseChars       INT = 1
AS
BEGIN
    SET NOCOUNT ON;

    -- Validation
    IF @MinPasswordLength < 4 OR (@MaxPasswordLength > 0 AND @MaxPasswordLength < @MinPasswordLength)
    BEGIN
        RAISERROR('Invalid password length configuration.', 16, 1);
        RETURN;
    END

    IF @PasswordExpiryDays < 0 OR @ExpiryNotificationDays < 0 OR @FailedLoginAttempts < 1 OR @LockoutDurationMinutes < 1
    BEGIN
        RAISERROR('Policy values cannot be negative.', 16, 1);
        RETURN;
    END

    IF @MinUppercaseChars < 0 OR @MinLowercaseChars < 0 OR @MinNumericChars < 0 OR @MinSymbolChars < 0
    BEGIN
        RAISERROR('Character count requirements cannot be negative.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM [dbo].[SecuritySettings])
    BEGIN
        UPDATE [dbo].[SecuritySettings]
        SET [MinPasswordLength]       = @MinPasswordLength,
            [MaxPasswordLength]       = @MaxPasswordLength,
            [MinAlphaChars]           = @MinAlphaChars,
            [MinNumericChars]         = @MinNumericChars,
            [MinSymbolChars]          = @MinSymbolChars,
            [RequireUppercase]        = @RequireUppercase,
            [RequireLowercase]        = @RequireLowercase,
            [MinUppercaseChars]       = @MinUppercaseChars,
            [MinLowercaseChars]       = @MinLowercaseChars,
            [PasswordExpiryDays]      = @PasswordExpiryDays,
            [ExpiryNotificationDays]  = @ExpiryNotificationDays,
            [FailedLoginAttempts]     = @FailedLoginAttempts,
            [LockoutDurationMinutes]  = @LockoutDurationMinutes,
            [PasswordHistoryCount]    = @PasswordHistoryCount,
            [AutoLogoutMinutes]       = @AutoLogoutMinutes,
            [LastUpdated]             = GETDATE();
    END
    ELSE
    BEGIN
        INSERT INTO [dbo].[SecuritySettings] (
            [MinPasswordLength], [MaxPasswordLength], [MinAlphaChars], [MinNumericChars],
            [MinSymbolChars], [RequireUppercase], [RequireLowercase], [MinUppercaseChars], [MinLowercaseChars],
            [PasswordExpiryDays], [ExpiryNotificationDays], [FailedLoginAttempts], [LockoutDurationMinutes],
            [PasswordHistoryCount], [AutoLogoutMinutes], [LastUpdated]
        ) VALUES (
            @MinPasswordLength, @MaxPasswordLength, @MinAlphaChars, @MinNumericChars,
            @MinSymbolChars, @RequireUppercase, @RequireLowercase, @MinUppercaseChars, @MinLowercaseChars,
            @PasswordExpiryDays, @ExpiryNotificationDays, @FailedLoginAttempts, @LockoutDurationMinutes,
            @PasswordHistoryCount, @AutoLogoutMinutes, GETDATE()
        );
    END

    -- Audit log
    DECLARE @SecMsg NVARCHAR(500) = 'Security settings updated by ''' + ISNULL(@ModifiedBy, 'SYSTEM') + '''';
    EXEC [dbo].[usp_LogAudit]
        @Username = @ModifiedBy,
        @Action = 'SecuritySettingsModified',
        @Details = @SecMsg,
        @Result = 'Success',
        @Screen = 'SecuritySettings';
END
GO

-- ============================================================================
-- 7. Stored Procedure: dbo.usp_LogAudit
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_LogAudit]
    @Username   NVARCHAR(50) = NULL,
    @Action     NVARCHAR(100),
    @Details    NVARCHAR(MAX) = NULL,
    @OldValue   NVARCHAR(MAX) = NULL,
    @NewValue   NVARCHAR(MAX) = NULL,
    @Reason     NVARCHAR(255) = NULL,
    @Result     NVARCHAR(50) = NULL,
    @Screen     NVARCHAR(100) = NULL,
    @Station    NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO [dbo].[AuditLog] (
        [Username], [Action], [Details], [OldValue], [NewValue],
        [Reason], [Result], [Screen], [Station], [Timestamp]
    ) VALUES (
        @Username, @Action, @Details, @OldValue, @NewValue,
        @Reason, @Result, @Screen, @Station, GETDATE()
    );

    -- Dual-audit: Capture in Siemens WinCC Audit table [CL_TRAILDATA] if present in this database
    IF OBJECT_ID('dbo.CL_TRAILDATA', 'U') IS NOT NULL
    BEGIN
        INSERT INTO [dbo].[CL_TRAILDATA] (
            [ProjectID], [ProjectName], [DateTime], [TimeZoneOffset], [WindowsUser], [ApplicationUser], [ComputerName],
            [CategoryID], [SubCategoryID], [TargetID], [TargetName], [SpecificChangeID], [ModificationID],
            [OldValue], [NewValue], [OperatorMsgID], [Reason], [AuditType], [Legacy_ProjectGUID],
            [LocalIPAddress], [RemoteIPAddress], [ProductName], [ApplicationName], [TrackingCheckSum]
        ) VALUES (
            '00000000-0000-0000-0000-000000000000', 'CCS720',
            CONVERT(NVARCHAR(50), GETDATE(), 120), 330, SUSER_SNAME(), ISNULL(@Username, 'SYSTEM'), ISNULL(@Station, HOST_NAME()),
            17, 0, 0, ISNULL(@Details, @Action), @Action, 5,
            @OldValue, @NewValue, 0, ISNULL(@Reason, @Details), 'OA', '00000000-0000-0000-0000-000000000000',
            '127.0.0.1', '127.0.0.1', 'WinCC', 'CCS720', CONVERT(NVARCHAR(50), GETDATE(), 120)
        );
    END
END
GO

-- ============================================================================
-- 8. Stored Procedure: dbo.usp_GetAuditLogs
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_GetAuditLogs]
    @FromDate   DATETIME = NULL,
    @ToDate     DATETIME = NULL,
    @Username   NVARCHAR(50) = NULL,
    @Action     NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        [Id], [Username], [Action], [Details], [OldValue], [NewValue],
        [Reason], [Result], [Screen], [Station], [Timestamp]
    FROM [dbo].[AuditLog]
    WHERE (@FromDate IS NULL OR [Timestamp] >= @FromDate)
      AND (@ToDate IS NULL OR [Timestamp] <= @ToDate)
      AND (@Username IS NULL OR [Username] LIKE '%' + @Username + '%')
      AND (@Action IS NULL OR [Action] LIKE '%' + @Action + '%')
    ORDER BY [Timestamp] DESC;
END
GO

-- ============================================================================
-- 9. Stored Procedure: dbo.usp_GetUserForAuthentication
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_GetUserForAuthentication]
    @Username NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    
    DECLARE @Now DATETIME = GETDATE();
    DECLARE @Today DATE = CAST(@Now AS DATE);

    SELECT TOP 1
        u.[UserId],
        u.[Username],
        u.[PasswordHash],
        u.[PasswordSalt],
        u.[DisplayName],
        u.[GroupId],
        u.[Is_Active],
        u.[IsDeleted],
        u.[IsBlocked],
        u.[IsNew],
        u.[FailedAttempts],
        u.[FailedLoginCount],
        u.[LockoutUntil],
        u.[LastLoginDate],
        u.[PasswordChangedDate],
        u.[PasswordExpiryDate],
        u.[PasswordExpiry],
        -- Calculated status code candidate
        CASE
            WHEN u.[IsDeleted] = 1 OR u.[Is_Active] = 1 THEN 4
            WHEN u.[IsBlocked] = 1 OR (u.[LockoutUntil] IS NOT NULL AND u.[LockoutUntil] > @Now) THEN 3
            WHEN u.[IsNew] IN (1, 3) OR (u.[PasswordExpiryDate] IS NOT NULL AND CAST(u.[PasswordExpiryDate] AS DATE) < @Today) THEN 2
            ELSE 1
        END AS [PreAuthStatusCode]
    FROM [dbo].[UserAccounts] u
    WHERE u.[Username] = @Username;
END
GO

-- ============================================================================
-- 10. Stored Procedure: dbo.usp_RecordLoginSuccess
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_RecordLoginSuccess]
    @UserId           INT,
    @Station          NVARCHAR(100) = NULL,
    @ResolvedUsername NVARCHAR(50) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME = GETDATE();
    DECLARE @NowUtc DATETIME2 = SYSUTCDATETIME();
    DECLARE @Username NVARCHAR(50);

    SELECT @Username = [Username] FROM [dbo].[UserAccounts] WHERE [UserId] = @UserId;
    SET @ResolvedUsername = @Username;

    UPDATE [dbo].[UserAccounts]
    SET [FailedAttempts]   = 0,
        [FailedLoginCount] = 0,
        [LockoutUntil]     = NULL,
        [LastLoginDate]    = @Now,
        [LastLogin]        = @NowUtc,
        [UpdatedAt]        = @NowUtc
    WHERE [UserId] = @UserId;

    -- Log audit entry
    DECLARE @Details NVARCHAR(500) = 'User ''' + ISNULL(@Username, '') + ''' logged in successfully';

    EXEC [dbo].[usp_LogAudit]
        @Username = @Username,
        @Action   = 'UserLoginSuccess',
        @Details  = @Details,
        @Result   = 'Success',
        @Screen   = 'Login',
        @Station  = @Station;
END
GO

-- ============================================================================
-- 11. Stored Procedure: dbo.usp_RecordLoginFailure
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_RecordLoginFailure]
    @Username NVARCHAR(50),
    @Station  NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME = GETDATE();
    DECLARE @NowUtc DATETIME2 = SYSUTCDATETIME();
    DECLARE @UserId INT;
    DECLARE @FailedCount INT = 0;
    DECLARE @MaxAttempts INT = 3;
    DECLARE @LockoutMins INT = 15;
    DECLARE @LockoutUntil DATETIME = NULL;

    SELECT TOP 1
        @MaxAttempts = [FailedLoginAttempts],
        @LockoutMins = [LockoutDurationMinutes]
    FROM [dbo].[SecuritySettings]
    ORDER BY [Id] DESC;

    SELECT @UserId = [UserId], @FailedCount = ISNULL([FailedLoginCount], 0)
    FROM [dbo].[UserAccounts]
    WHERE [Username] = @Username AND [IsDeleted] = 0;

    IF @UserId IS NOT NULL
    BEGIN
        SET @FailedCount = @FailedCount + 1;

        IF @FailedCount >= @MaxAttempts
        BEGIN
            SET @LockoutUntil = DATEADD(MINUTE, @LockoutMins, @Now);

            UPDATE [dbo].[UserAccounts]
            SET [FailedLoginCount] = @FailedCount,
                [FailedAttempts]   = @FailedCount,
                [LockoutUntil]     = @LockoutUntil,
                [UpdatedAt]        = @NowUtc
            WHERE [UserId] = @UserId;

            DECLARE @LockMsg NVARCHAR(500) = 'User ''' + ISNULL(@Username, '') + ''' account locked due to consecutive failed login attempts';
            EXEC [dbo].[usp_LogAudit]
                @Username = @Username,
                @Action   = 'AccountLocked',
                @Details  = @LockMsg,
                @Result   = 'Locked',
                @Screen   = 'Login',
                @Station  = @Station;
        END
        ELSE
        BEGIN
            UPDATE [dbo].[UserAccounts]
            SET [FailedLoginCount] = @FailedCount,
                [FailedAttempts]   = @FailedCount,
                [UpdatedAt]        = @NowUtc
            WHERE [UserId] = @UserId;

            DECLARE @FailMsg NVARCHAR(500) = 'User ''' + ISNULL(@Username, '') + ''' login failed: Invalid credentials entered';
            EXEC [dbo].[usp_LogAudit]
                @Username = @Username,
                @Action   = 'UserLoginFailed',
                @Details  = @FailMsg,
                @Result   = 'Failed',
                @Screen   = 'Login',
                @Station  = @Station;
        END
    END
    ELSE
    BEGIN
        -- Unknown user audit
        DECLARE @UnknownMsg NVARCHAR(500) = 'Login failed: Unknown username ''' + ISNULL(@Username, '') + ''' entered';
        EXEC [dbo].[usp_LogAudit]
            @Username = @Username,
            @Action   = 'UserLoginFailed',
            @Details  = @UnknownMsg,
            @Result   = 'Failed',
            @Screen   = 'Login',
            @Station  = @Station;
    END
END
GO

-- ============================================================================
-- 12. Stored Procedure: dbo.usp_UpgradePasswordHash
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_UpgradePasswordHash]
    @UserId       INT,
    @NewHash      NVARCHAR(255),
    @NewSalt      NVARCHAR(64)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE [dbo].[UserAccounts]
    SET [PasswordHash] = @NewHash,
        [PasswordSalt] = @NewSalt,
        [UpdatedAt]    = SYSUTCDATETIME()
    WHERE [UserId] = @UserId;
END
GO

-- ============================================================================
-- 13. Stored Procedure: dbo.usp_ChangePassword
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_ChangePassword]
    @Username     NVARCHAR(50),
    @NewHash      NVARCHAR(255),
    @NewSalt      NVARCHAR(64),
    @ModifiedBy   NVARCHAR(50) = NULL,
    @Station      NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;
    BEGIN TRY
        DECLARE @UserId INT;
        DECLARE @Now DATETIME = GETDATE();
        DECLARE @NowUtc DATETIME2 = SYSUTCDATETIME();
        DECLARE @ExpiryDays INT = 90;
        DECLARE @ExpiryDate DATETIME = NULL;
        DECLARE @ExpiryDateOnly DATE = NULL;

        SELECT @UserId = [UserId] FROM [dbo].[UserAccounts] WHERE [Username] = @Username;

        IF @UserId IS NULL
        BEGIN
            RAISERROR('User not found.', 16, 1);
            ROLLBACK TRANSACTION;
            RETURN;
        END

        SELECT TOP 1 @ExpiryDays = [PasswordExpiryDays] FROM [dbo].[SecuritySettings] ORDER BY [Id] DESC;

        IF @ExpiryDays > 0
        BEGIN
            SET @ExpiryDate = DATEADD(DAY, @ExpiryDays, @Now);
            SET @ExpiryDateOnly = CAST(@ExpiryDate AS DATE);
        END
        ELSE
        BEGIN
            SET @ExpiryDate = NULL;
            SET @ExpiryDateOnly = NULL;
        END

        -- Record into PasswordHistory
        INSERT INTO [dbo].[PasswordHistory] ([UserId], [PasswordHash], [PasswordSalt], [ChangedDate])
        VALUES (@UserId, @NewHash, @NewSalt, @Now);

        -- Update UserAccount
        UPDATE [dbo].[UserAccounts]
        SET [PasswordHash]        = @NewHash,
            [PasswordSalt]        = @NewSalt,
            [PasswordChangedDate] = @Now,
            [PasswordExpiryDate]  = @ExpiryDate,
            [PasswordExpiry]      = @ExpiryDateOnly,
            [IsNew]               = 0,
            [FailedAttempts]      = 0,
            [FailedLoginCount]    = 0,
            [LockoutUntil]        = NULL,
            [ModifiedDate]        = @Now,
            [ModifiedBy]          = ISNULL(@ModifiedBy, @Username),
            [UpdatedAt]           = @NowUtc
        WHERE [UserId] = @UserId;

        -- Audit log
        DECLARE @ChangeMsg NVARCHAR(500) = 'User ''' + @Username + ''' password changed successfully';
        EXEC [dbo].[usp_LogAudit]
            @Username = @Username,
            @Action   = 'PasswordChanged',
            @Details  = @ChangeMsg,
            @Result   = 'Success',
            @Screen   = 'ChangePassword',
            @Station  = @Station;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

-- ============================================================================
-- 14. Stored Procedure: dbo.usp_GetPasswordHistory
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_GetPasswordHistory]
    @UserId INT,
    @TopCount INT = 5
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (@TopCount)
        [PasswordHash],
        [PasswordSalt],
        [ChangedDate]
    FROM [dbo].[PasswordHistory]
    WHERE [UserId] = @UserId
    ORDER BY [ChangedDate] DESC;
END
GO

-- ============================================================================
-- 15. Stored Procedure: dbo.usp_GetUsers
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_GetUsers]
    @Search NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today DATE = CAST(GETDATE() AS DATE);

    SELECT
        u.[UserId],
        u.[Username],
        u.[DisplayName],
        u.[GroupId],
        ISNULL(g.[GroupName], 'Group ' + CAST(u.[GroupId] AS NVARCHAR(10))) AS [GroupName],
        u.[Is_Active],
        u.[IsBlocked],
        u.[IsNew],
        u.[FailedLoginCount],
        u.[LockoutUntil],
        u.[LastLoginDate],
        u.[PasswordChangedDate],
        u.[PasswordExpiryDate],
        CASE
            WHEN u.[PasswordExpiryDate] IS NULL THEN NULL
            ELSE DATEDIFF(DAY, @Today, CAST(u.[PasswordExpiryDate] AS DATE))
        END AS [DaysToExpire],
        u.[CreatedDate],
        u.[CreatedBy]
    FROM [dbo].[UserAccounts] u
    LEFT JOIN [dbo].[GroupPermissions] g ON u.[GroupId] = g.[GroupId]
    WHERE u.[IsDeleted] = 0
      AND (@Search IS NULL OR u.[Username] LIKE '%' + @Search + '%' OR u.[DisplayName] LIKE '%' + @Search + '%')
    ORDER BY u.[Username];
END
GO

-- ============================================================================
-- 16. Stored Procedure: dbo.usp_CreateUser
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_CreateUser]
    @Username    NVARCHAR(50),
    @DisplayName NVARCHAR(100) = NULL,
    @PasswordHash NVARCHAR(255),
    @PasswordSalt NVARCHAR(64),
    @GroupId     INT = 1,
    @ForceChange BIT = 1,
    @CreatedBy   NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM [dbo].[UserAccounts] WHERE [Username] = @Username AND [IsDeleted] = 0)
    BEGIN
        RAISERROR('Username already exists.', 16, 1);
        RETURN;
    END

    DECLARE @Now DATETIME = GETDATE();
    DECLARE @NowUtc DATETIME2 = SYSUTCDATETIME();
    DECLARE @ExpiryDays INT = 90;
    DECLARE @ExpiryDate DATETIME = NULL;
    DECLARE @ExpiryDateOnly DATE = NULL;

    SELECT TOP 1 @ExpiryDays = [PasswordExpiryDays] FROM [dbo].[SecuritySettings] ORDER BY [Id] DESC;

    IF @ExpiryDays > 0
    BEGIN
        SET @ExpiryDate = DATEADD(DAY, @ExpiryDays, @Now);
        SET @ExpiryDateOnly = CAST(@ExpiryDate AS DATE);
    END

    INSERT INTO [dbo].[UserAccounts] (
        [Username], [DisplayName], [PasswordHash], [PasswordSalt],
        [GroupId], [Is_Active], [IsDeleted], [IsBlocked], [IsNew],
        [PasswordChangedDate], [PasswordExpiryDate], [PasswordExpiry],
        [CreatedDate], [CreatedBy], [ModifiedDate], [ModifiedBy],
        [CreatedAt], [UpdatedAt]
    ) VALUES (
        @Username, @DisplayName, @PasswordHash, @PasswordSalt,
        @GroupId, 0, 0, 0, CASE WHEN @ForceChange = 1 THEN 1 ELSE 0 END,
        @Now, @ExpiryDate, @ExpiryDateOnly,
        @Now, @CreatedBy, @Now, @CreatedBy,
        @NowUtc, @NowUtc
    );

    EXEC [dbo].[usp_LogAudit]
        @Username = @CreatedBy,
        @Action   = 'UserCreated',
        @Details  = 'User created successfully',
        @NewValue = @Username,
        @Result   = 'Success',
        @Screen   = 'UserManagement';
END
GO

-- ============================================================================
-- 17. Stored Procedure: dbo.usp_UpdateUser
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_UpdateUser]
    @UserId      INT,
    @DisplayName NVARCHAR(100) = NULL,
    @GroupId     INT,
    @Is_Active   INT,
    @IsBlocked   INT,
    @ForceChange BIT = 0,
    @ModifiedBy  NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME = GETDATE();
    DECLARE @NowUtc DATETIME2 = SYSUTCDATETIME();
    DECLARE @Username NVARCHAR(50);

    SELECT @Username = [Username] FROM [dbo].[UserAccounts] WHERE [UserId] = @UserId;

    IF @Username IS NULL
    BEGIN
        RAISERROR('User not found.', 16, 1);
        RETURN;
    END

    UPDATE [dbo].[UserAccounts]
    SET [DisplayName]  = @DisplayName,
        [GroupId]      = @GroupId,
        [Is_Active]    = @Is_Active,
        [IsBlocked]    = @IsBlocked,
        [IsNew]        = CASE WHEN @ForceChange = 1 THEN 1 ELSE [IsNew] END,
        [ModifiedDate] = @Now,
        [ModifiedBy]   = @ModifiedBy,
        [UpdatedAt]    = @NowUtc
    WHERE [UserId] = @UserId;

    EXEC [dbo].[usp_LogAudit]
        @Username = @ModifiedBy,
        @Action   = 'UserUpdated',
        @Details  = 'User properties updated',
        @NewValue = @Username,
        @Result   = 'Success',
        @Screen   = 'UserManagement';
END
GO

-- ============================================================================
-- 17b. Stored Procedure: dbo.usp_DeleteUser (Soft Delete)
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_DeleteUser]
    @UserId     INT,
    @DeletedBy  NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Username NVARCHAR(50);
    DECLARE @IsBlocked INT;

    SELECT @Username = [Username], @IsBlocked = [IsBlocked]
    FROM [dbo].[UserAccounts]
    WHERE [UserId] = @UserId AND [IsDeleted] = 0;

    IF @Username IS NULL
    BEGIN
        RAISERROR('User not found or already deleted.', 16, 1);
        RETURN;
    END

    -- Guard: System user condition (IsBlocked = 3) must never be deleted
    IF @IsBlocked = 3
    BEGIN
        RAISERROR('System user cannot be deleted.', 16, 1);
        RETURN;
    END

    UPDATE [dbo].[UserAccounts]
    SET [IsDeleted] = 1,
        [Is_Active] = 1,
        [ModifiedBy] = @DeletedBy,
        [ModifiedDate] = GETDATE(),
        [UpdatedAt] = SYSUTCDATETIME()
    WHERE [UserId] = @UserId;

    EXEC [dbo].[usp_LogAudit]
        @Username = @DeletedBy,
        @Action   = 'USER_DELETED',
        @Details  = 'User soft-deleted',
        @OldValue = @Username,
        @Result   = 'Success',
        @Screen   = 'UserManagement';
END
GO

-- ============================================================================
-- 17c. Stored Procedure: dbo.usp_GetGroupPermissions
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_GetGroupPermissions]
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        [GroupId],
        [GroupName],
        [Purpose],
        ISNULL([LoginTimeout], 15) AS [LoginTimeout],
        ISNULL([LoginType], 1) AS [LoginType],
        [Permission1],
        [Permission2],
        [Permission3],
        [Permission4],
        [Permission5],
        [Permission6],
        [Is_Active],
        [CreatedAt],
        [UpdatedAt]
    FROM [dbo].[GroupPermissions]
    ORDER BY [GroupId];
END
GO

-- ============================================================================
-- 17d. Stored Procedure: dbo.usp_CreateGroup
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_CreateGroup]
    @GroupName     NVARCHAR(50),
    @Purpose       NVARCHAR(200) = NULL,
    @LoginTimeout  INT = 15,
    @LoginType     INT = 1,
    @Permission1   BIT = 0,
    @Permission2   BIT = 0,
    @Permission3   BIT = 0,
    @Permission4   BIT = 0,
    @Permission5   BIT = 0,
    @Permission6   BIT = 0,
    @CreatedBy     NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM [dbo].[GroupPermissions] WHERE [GroupName] = @GroupName)
    BEGIN
        RAISERROR('Group name already exists.', 16, 1);
        RETURN;
    END

    INSERT INTO [dbo].[GroupPermissions] (
        [GroupName], [Purpose], [LoginTimeout], [LoginType],
        [Permission1], [Permission2], [Permission3],
        [Permission4], [Permission5], [Permission6],
        [Is_Active], [CreatedAt], [UpdatedAt]
    ) VALUES (
        @GroupName, @Purpose, @LoginTimeout, @LoginType,
        @Permission1, @Permission2, @Permission3,
        @Permission4, @Permission5, @Permission6,
        0, SYSUTCDATETIME(), SYSUTCDATETIME()
    );

    EXEC [dbo].[usp_LogAudit]
        @Username = @CreatedBy,
        @Action   = 'ROLE_CREATED',
        @Details  = 'Group permission created',
        @NewValue = @GroupName,
        @Result   = 'Success',
        @Screen   = 'GroupManagement';
END
GO

-- ============================================================================
-- 17e. Stored Procedure: dbo.usp_UpdateGroup
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_UpdateGroup]
    @GroupId       INT,
    @GroupName     NVARCHAR(50),
    @Purpose       NVARCHAR(200) = NULL,
    @LoginTimeout  INT = 15,
    @LoginType     INT = 1,
    @Permission1   BIT = 0,
    @Permission2   BIT = 0,
    @Permission3   BIT = 0,
    @Permission4   BIT = 0,
    @Permission5   BIT = 0,
    @Permission6   BIT = 0,
    @Is_Active     INT = 0,
    @ModifiedBy    NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @OldName NVARCHAR(50);
    SELECT @OldName = [GroupName] FROM [dbo].[GroupPermissions] WHERE [GroupId] = @GroupId;

    IF @OldName IS NULL
    BEGIN
        RAISERROR('Group not found.', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT 1 FROM [dbo].[GroupPermissions] WHERE [GroupName] = @GroupName AND [GroupId] <> @GroupId)
    BEGIN
        RAISERROR('Another group with this name already exists.', 16, 1);
        RETURN;
    END

    UPDATE [dbo].[GroupPermissions]
    SET [GroupName]    = @GroupName,
        [Purpose]      = @Purpose,
        [LoginTimeout] = @LoginTimeout,
        [LoginType]    = @LoginType,
        [Permission1]  = @Permission1,
        [Permission2]  = @Permission2,
        [Permission3]  = @Permission3,
        [Permission4]  = @Permission4,
        [Permission5]  = @Permission5,
        [Permission6]  = @Permission6,
        [Is_Active]    = @Is_Active,
        [UpdatedAt]    = SYSUTCDATETIME()
    WHERE [GroupId] = @GroupId;

    EXEC [dbo].[usp_LogAudit]
        @Username = @ModifiedBy,
        @Action   = 'ROLE_UPDATED',
        @Details  = 'Group permission updated',
        @OldValue = @OldName,
        @NewValue = @GroupName,
        @Result   = 'Success',
        @Screen   = 'GroupManagement';
END
GO

-- ============================================================================
-- 17f. Stored Procedure: dbo.usp_DeleteGroup
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_DeleteGroup]
    @GroupId     INT,
    @DeletedBy   NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @GroupName NVARCHAR(50);
    SELECT @GroupName = [GroupName] FROM [dbo].[GroupPermissions] WHERE [GroupId] = @GroupId;

    IF @GroupName IS NULL
    BEGIN
        RAISERROR('Group not found.', 16, 1);
        RETURN;
    END

    -- Check if any non-deleted user belongs to this group
    IF EXISTS (SELECT 1 FROM [dbo].[UserAccounts] WHERE [GroupId] = @GroupId AND [IsDeleted] = 0)
    BEGIN
        RAISERROR('Cannot delete group: Active user accounts are currently assigned to this group.', 16, 1);
        RETURN;
    END

    UPDATE [dbo].[GroupPermissions]
    SET [Is_Active] = 1,
        [UpdatedAt] = SYSUTCDATETIME()
    WHERE [GroupId] = @GroupId;

    EXEC [dbo].[usp_LogAudit]
        @Username = @DeletedBy,
        @Action   = 'ROLE_DELETED',
        @Details  = 'Group deactivated/deleted',
        @OldValue = @GroupName,
        @Result   = 'Success',
        @Screen   = 'GroupManagement';
END
GO

-- ============================================================================
-- 18. Stored Procedure: dbo.usp_ResetUserPassword
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[usp_ResetUserPassword]
    @UserId       INT,
    @NewHash      NVARCHAR(255),
    @NewSalt      NVARCHAR(64),
    @ResetBy      NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME = GETDATE();
    DECLARE @NowUtc DATETIME2 = SYSUTCDATETIME();
    DECLARE @Username NVARCHAR(50);
    DECLARE @ExpiryDays INT = 90;
    DECLARE @ExpiryDate DATETIME = NULL;
    DECLARE @ExpiryDateOnly DATE = NULL;

    SELECT @Username = [Username] FROM [dbo].[UserAccounts] WHERE [UserId] = @UserId;

    IF @Username IS NULL
    BEGIN
        RAISERROR('User not found.', 16, 1);
        RETURN;
    END

    SELECT TOP 1 @ExpiryDays = [PasswordExpiryDays] FROM [dbo].[SecuritySettings] ORDER BY [Id] DESC;

    IF @ExpiryDays > 0
    BEGIN
        SET @ExpiryDate = DATEADD(DAY, @ExpiryDays, @Now);
        SET @ExpiryDateOnly = CAST(@ExpiryDate AS DATE);
    END

    UPDATE [dbo].[UserAccounts]
    SET [PasswordHash]        = @NewHash,
        [PasswordSalt]        = @NewSalt,
        [PasswordChangedDate] = @Now,
        [PasswordExpiryDate]  = @ExpiryDate,
        [PasswordExpiry]      = @ExpiryDateOnly,
        [IsNew]               = 1,    -- Must change password on next login
        [FailedAttempts]      = 0,
        [FailedLoginCount]    = 0,
        [LockoutUntil]        = NULL,
        [ModifiedDate]        = @Now,
        [ModifiedBy]          = @ResetBy,
        [UpdatedAt]           = @NowUtc
    WHERE [UserId] = @UserId;

    EXEC [dbo].[usp_LogAudit]
        @Username = @ResetBy,
        @Action   = 'PasswordResetByAdmin',
        @Details  = 'Password reset by administrator',
        @NewValue = @Username,
        @Result   = 'Success',
        @Screen   = 'UserManagement';
END
GO

-- ============================================================================
-- 19. Stored Procedure: dbo.LOGIN_CHECK (WinCC VBScript direct compatibility)
-- ============================================================================
CREATE OR ALTER PROCEDURE [dbo].[LOGIN_CHECK]
    @USERNAME   NVARCHAR(50),
    @PASSWORD   NVARCHAR(255),
    @IP_ADDRESS NVARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Now DATETIME = GETDATE();
    DECLARE @Today DATE = CAST(@Now AS DATE);
    DECLARE @UserId INT;
    DECLARE @StoredHash NVARCHAR(255);
    DECLARE @StoredSalt NVARCHAR(64);
    DECLARE @IsActive INT;
    DECLARE @IsDeleted BIT;
    DECLARE @IsBlocked INT;
    DECLARE @IsNew INT;
    DECLARE @LockoutUntil DATETIME;
    DECLARE @PasswordExpiryDate DATETIME;
    DECLARE @GroupId INT;
    DECLARE @DisplayName NVARCHAR(100);

    SELECT TOP 1
        @UserId             = [UserId],
        @StoredHash         = [PasswordHash],
        @StoredSalt         = [PasswordSalt],
        @DisplayName        = [DisplayName],
        @GroupId            = [GroupId],
        @IsActive           = [Is_Active],
        @IsDeleted          = [IsDeleted],
        @IsBlocked          = [IsBlocked],
        @IsNew              = [IsNew],
        @LockoutUntil       = [LockoutUntil],
        @PasswordExpiryDate = [PasswordExpiryDate]
    FROM [dbo].[UserAccounts]
    WHERE [Username] = @USERNAME;

    -- Case 1: User does not exist or inactive or deleted
    IF @UserId IS NULL OR @IsDeleted = 1 OR @IsActive = 1
    BEGIN
        EXEC [dbo].[usp_RecordLoginFailure] @Username = @USERNAME, @Station = @IP_ADDRESS;
        SELECT 4 AS [Status], 'Invalid username or account inactive' AS [Message], 0 AS [GroupId], '' AS [Username];
        RETURN;
    END

    -- Case 2: Account is blocked or locked
    IF @IsBlocked = 1 OR (@LockoutUntil IS NOT NULL AND @LockoutUntil > @Now)
    BEGIN
        DECLARE @BlockedMsg NVARCHAR(500) = 'User ''' + @USERNAME + ''' login rejected: account is locked/blocked';
        EXEC [dbo].[usp_LogAudit]
            @Username = @USERNAME,
            @Action   = 'LoginAttemptBlocked',
            @Details  = @BlockedMsg,
            @Result   = 'Blocked',
            @Screen   = 'Login',
            @Station  = @IP_ADDRESS;

        SELECT 3 AS [Status], 'Account is blocked or locked' AS [Message], @GroupId AS [GroupId], @USERNAME AS [Username];
        RETURN;
    END

    -- Password validation:
    -- If PasswordSalt is NULL or empty, check legacy plain or SHA-1
    DECLARE @PasswordValid BIT = 0;

    IF @StoredSalt IS NULL OR LEN(@StoredSalt) = 0
    BEGIN
        IF @StoredHash = @PASSWORD 
           OR @StoredHash = CONVERT(NVARCHAR(255), HASHBYTES('SHA1', @PASSWORD), 2)
           OR @StoredHash = SUBSTRING(sys.fn_sqlvarbasetostr(HASHBYTES('SHA1', @PASSWORD)), 3, 40)
        BEGIN
            SET @PasswordValid = 1;
        END
    END
    -- Note: When PasswordSalt is present, modern PBKDF2 hash verification occurs in .NET layer.

    IF @PasswordValid = 1
    BEGIN
        -- Success
        EXEC [dbo].[usp_RecordLoginSuccess] @UserId = @UserId, @Station = @IP_ADDRESS;

        -- Check if password change required
        IF @IsNew IN (1, 3) OR (@PasswordExpiryDate IS NOT NULL AND CAST(@PasswordExpiryDate AS DATE) < @Today)
        BEGIN
            SELECT 2 AS [Status], 'Password change required' AS [Message], @GroupId AS [GroupId], @USERNAME AS [Username], @DisplayName AS [DisplayName], @UserId AS [UserId];
            RETURN;
        END

        SELECT 1 AS [Status], 'Success' AS [Message], @GroupId AS [GroupId], @USERNAME AS [Username], @DisplayName AS [DisplayName], @UserId AS [UserId];
        RETURN;
    END
    ELSE
    BEGIN
        -- If salt is present, let .NET handle it or return failure
        EXEC [dbo].[usp_RecordLoginFailure] @Username = @USERNAME, @Station = @IP_ADDRESS;
        SELECT 4 AS [Status], 'Invalid credentials' AS [Message], 0 AS [GroupId], '' AS [Username];
        RETURN;
    END
END
GO

