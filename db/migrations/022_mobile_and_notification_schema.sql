-- ============================================================================
-- 022_mobile_and_notification_schema.sql
-- Mobile PWA Device Registration, MFA Secrets & Notification Dispatch
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Mobile Device & MFA Enrollment
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'MobileDeviceRegistration' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.MobileDeviceRegistration (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MobileDeviceRegistration PRIMARY KEY,
        UserName NVARCHAR(128) NOT NULL,
        DeviceId NVARCHAR(128) NOT NULL,
        DeviceName NVARCHAR(128) NULL,
        Platform NVARCHAR(32) NOT NULL CONSTRAINT DF_MobileDevice_Platform DEFAULT 'PWA',
        PushEndpoint NVARCHAR(512) NULL,
        MfaSecretProtected NVARCHAR(512) NULL,
        MfaEnabled BIT NOT NULL CONSTRAINT DF_MobileDevice_Mfa DEFAULT 1,
        IsRevoked BIT NOT NULL CONSTRAINT DF_MobileDevice_Revoked DEFAULT 0,
        LastSeenUtc DATETIMEOFFSET NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_MobileDevice_Created DEFAULT SYSDATETIMEOFFSET()
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_MobileDevice_User_Device
        ON dbo.MobileDeviceRegistration (UserName, DeviceId);
    PRINT 'Created table dbo.MobileDeviceRegistration';
END
GO

-- 2. Notification Dispatch Queue (Approvals, Alarms, Scheduled Reports)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'NotificationDispatch' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.NotificationDispatch (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_NotificationDispatch PRIMARY KEY,
        Category NVARCHAR(64) NOT NULL, -- ApprovalRequired | ScheduledReport | Alarm | Compliance
        Severity NVARCHAR(16) NOT NULL CONSTRAINT DF_NotificationDispatch_Sev DEFAULT 'Info',
        Title NVARCHAR(256) NOT NULL,
        Message NVARCHAR(1024) NOT NULL,
        TargetUser NVARCHAR(128) NULL,
        SiteConfigurationId BIGINT NULL,
        EntityKey NVARCHAR(128) NULL,
        IsRead BIT NOT NULL CONSTRAINT DF_NotificationDispatch_Read DEFAULT 0,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_NotificationDispatch_Created DEFAULT SYSDATETIMEOFFSET()
    );

    CREATE NONCLUSTERED INDEX IX_NotificationDispatch_User_Read
        ON dbo.NotificationDispatch (TargetUser, IsRead, CreatedAtUtc DESC);
    PRINT 'Created table dbo.NotificationDispatch';
END
GO
