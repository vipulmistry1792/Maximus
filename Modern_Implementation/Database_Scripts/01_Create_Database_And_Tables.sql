-- ============================================================================
-- WinCC User Authentication & Audit System - Database & Tables Setup
-- Database Name: WinCC_UserAuth
-- Generated for WinCC SCADA Integration (Standalone, Server-Client & Redundant)
-- ============================================================================

IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'WinCC_UserAuth')
BEGIN
    CREATE DATABASE [WinCC_UserAuth];
    PRINT 'Database [WinCC_UserAuth] created successfully.';
END
GO

USE [WinCC_UserAuth]
GO
/****** Object:  Table [dbo].[AuditLog]    Script Date: 17-11-2026 12:37:55 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AuditLog](
	[AuditId] [bigint] IDENTITY(1,1) NOT NULL,
	[Timestamp] [datetime] NOT NULL,
	[Username] [nvarchar](50) NOT NULL,
	[EventType] [nvarchar](50) NOT NULL,
	[Result] [nvarchar](10) NOT NULL,
	[Screen] [nvarchar](100) NULL,
	[Station] [nvarchar](100) NULL,
	[Details] [nvarchar](500) NULL,
	[OldValue] [nvarchar](255) NULL,
	[NewValue] [nvarchar](255) NULL,
	[Reason] [nvarchar](255) NULL,
 CONSTRAINT [PK_AuditLog] PRIMARY KEY CLUSTERED 
(
	[AuditId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[AuditTrail]    Script Date: 17-11-2026 12:37:56 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AuditTrail](
	[AuditId] [bigint] IDENTITY(1,1) NOT NULL,
	[EventTime] [datetime2](7) NOT NULL,
	[Username] [nvarchar](250) NOT NULL,
	[Action] [nvarchar](max) NOT NULL,
	[Details] [nvarchar](max) NULL,
	[IpAddress] [nvarchar](max) NULL,
	[HostName] [nvarchar](max) NULL,
	[OldValue] [nvarchar](max) NULL,
	[NewValue] [nvarchar](max) NULL,
	[Reason] [nvarchar](max) NULL,
PRIMARY KEY CLUSTERED 
(
	[AuditId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[GroupPermissions]    Script Date: 17-11-2026 12:37:56 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[GroupPermissions](
	[GroupId] [int] IDENTITY(1,1) NOT NULL,
	[GroupName] [nvarchar](50) NOT NULL,
	[LoginTimeout] [int] NULL,
	[LoginType] [int] NULL,
	[Permission1] [bit] NOT NULL,
	[Permission2] [bit] NOT NULL,
	[Permission3] [bit] NOT NULL,
	[Permission4] [bit] NOT NULL,
	[Permission5] [bit] NOT NULL,
	[Permission6] [bit] NOT NULL,
	[CreatedAt] [datetime2](7) NOT NULL,
	[UpdatedAt] [datetime2](7) NOT NULL,
	[Is_Active] [int] NOT NULL,
	[Purpose] [nvarchar](200) NULL,
PRIMARY KEY CLUSTERED 
(
	[GroupId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
UNIQUE NONCLUSTERED 
(
	[GroupName] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[PasswordHistory]    Script Date: 17-11-2026 12:37:56 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[PasswordHistory](
	[HistoryId] [int] IDENTITY(1,1) NOT NULL,
	[UserId] [int] NOT NULL,
	[PasswordHash] [nvarchar](255) NOT NULL,
	[ChangedDate] [datetime] NOT NULL,
	[ChangedBy] [nvarchar](50) NULL,
 CONSTRAINT [PK_PasswordHistory] PRIMARY KEY CLUSTERED 
(
	[HistoryId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[SecuritySettings]    Script Date: 17-11-2026 12:37:56 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[SecuritySettings](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[MinPasswordLength] [int] NULL,
	[MinSymbolChars] [int] NULL,
	[MinNumericChars] [int] NULL,
	[MinAlphaChars] [int] NULL,
	[PasswordExpiryDays] [int] NULL,
	[ExpiryNotificationDays] [int] NULL,
	[FailedLoginAttempts] [int] NULL,
	[AutoLogoutMinutes] [int] NULL,
	[LastUpdated] [datetime] NULL,
	[MaxPasswordLength] [int] NULL,
	[PasswordHistoryCount] [int] NOT NULL,
	[RequireUppercase] [bit] NOT NULL,
	[RequireLowercase] [bit] NOT NULL,
	[LockoutDurationMinutes] [int] NOT NULL,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[UserAccounts]    Script Date: 17-11-2026 12:37:56 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UserAccounts](
	[UserId] [int] IDENTITY(1,1) NOT NULL,
	[Username] [nvarchar](50) NOT NULL,
	[PasswordHash] [nvarchar](255) NOT NULL,
	[IsNew] [int] NOT NULL,
	[IsBlocked] [int] NOT NULL,
	[FailedAttempts] [int] NOT NULL,
	[GroupId] [int] NOT NULL,
	[LastLogin] [datetime2](7) NULL,
	[PasswordExpiry] [date] NULL,
	[CreatedAt] [datetime2](7) NOT NULL,
	[UpdatedAt] [datetime2](7) NOT NULL,
	[Is_Active] [int] NOT NULL,
	[DisplayName] [nvarchar](100) NULL,
	[FailedLoginCount] [int] NOT NULL,
	[LockoutUntil] [datetime] NULL,
	[LastLoginDate] [datetime] NULL,
	[PasswordChangedDate] [datetime] NULL,
	[PasswordExpiryDate] [datetime] NULL,
	[PasswordSalt] [nvarchar](64) NULL,
	[IsDeleted] [bit] NOT NULL,
	[CreatedBy] [nvarchar](50) NULL,
	[CreatedDate] [datetime] NULL,
	[ModifiedBy] [nvarchar](50) NULL,
	[ModifiedDate] [datetime] NULL,
PRIMARY KEY CLUSTERED 
(
	[UserId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
UNIQUE NONCLUSTERED 
(
	[Username] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[UserLoginLog]    Script Date: 17-11-2026 12:37:56 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UserLoginLog](
	[LogId] [bigint] IDENTITY(1,1) NOT NULL,
	[UserId] [int] NOT NULL,
	[LoginTime] [datetime2](7) NOT NULL,
	[LogoutTime] [datetime2](7) NULL,
	[IpAddress] [nvarchar](50) NULL,
	[LoginStatus] [nvarchar](20) NOT NULL,
PRIMARY KEY CLUSTERED 
(
	[LogId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[UserPasswordLog]    Script Date: 17-11-2026 12:37:56 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UserPasswordLog](
	[LogId] [bigint] IDENTITY(1,1) NOT NULL,
	[UserId] [int] NOT NULL,
	[OldPasswordHash] [nvarchar](255) NOT NULL,
	[ChangedAt] [datetime2](7) NOT NULL,
PRIMARY KEY CLUSTERED 
(
	[LogId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
ALTER TABLE [dbo].[AuditLog] ADD  DEFAULT (getdate()) FOR [Timestamp]
GO
ALTER TABLE [dbo].[AuditLog] ADD  DEFAULT ('') FOR [Username]
GO
ALTER TABLE [dbo].[AuditLog] ADD  DEFAULT ('SUCCESS') FOR [Result]
GO
ALTER TABLE [dbo].[AuditTrail] ADD  DEFAULT (sysdatetime()) FOR [EventTime]
GO
ALTER TABLE [dbo].[GroupPermissions] ADD  DEFAULT ((0)) FOR [Permission1]
GO
ALTER TABLE [dbo].[GroupPermissions] ADD  DEFAULT ((0)) FOR [Permission2]
GO
ALTER TABLE [dbo].[GroupPermissions] ADD  DEFAULT ((0)) FOR [Permission3]
GO
ALTER TABLE [dbo].[GroupPermissions] ADD  DEFAULT ((0)) FOR [Permission4]
GO
ALTER TABLE [dbo].[GroupPermissions] ADD  DEFAULT ((0)) FOR [Permission5]
GO
ALTER TABLE [dbo].[GroupPermissions] ADD  DEFAULT ((0)) FOR [Permission6]
GO
ALTER TABLE [dbo].[GroupPermissions] ADD  DEFAULT (sysdatetime()) FOR [CreatedAt]
GO
ALTER TABLE [dbo].[GroupPermissions] ADD  DEFAULT (sysdatetime()) FOR [UpdatedAt]
GO
ALTER TABLE [dbo].[GroupPermissions] ADD  DEFAULT ((0)) FOR [Is_Active]
GO
ALTER TABLE [dbo].[PasswordHistory] ADD  DEFAULT (getdate()) FOR [ChangedDate]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((8)) FOR [MinPasswordLength]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((1)) FOR [MinSymbolChars]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((1)) FOR [MinNumericChars]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((1)) FOR [MinAlphaChars]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((90)) FOR [PasswordExpiryDays]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((10)) FOR [ExpiryNotificationDays]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((3)) FOR [FailedLoginAttempts]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((15)) FOR [AutoLogoutMinutes]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT (getdate()) FOR [LastUpdated]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((5)) FOR [PasswordHistoryCount]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((1)) FOR [RequireUppercase]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((1)) FOR [RequireLowercase]
GO
ALTER TABLE [dbo].[SecuritySettings] ADD  DEFAULT ((0)) FOR [LockoutDurationMinutes]
GO
ALTER TABLE [dbo].[UserAccounts] ADD  DEFAULT ((1)) FOR [IsNew]
GO
ALTER TABLE [dbo].[UserAccounts] ADD  DEFAULT ((0)) FOR [IsBlocked]
GO
ALTER TABLE [dbo].[UserAccounts] ADD  DEFAULT ((0)) FOR [FailedAttempts]
GO
ALTER TABLE [dbo].[UserAccounts] ADD  DEFAULT (sysdatetime()) FOR [CreatedAt]
GO
ALTER TABLE [dbo].[UserAccounts] ADD  DEFAULT (sysdatetime()) FOR [UpdatedAt]
GO
ALTER TABLE [dbo].[UserAccounts] ADD  DEFAULT ((0)) FOR [Is_Active]
GO
ALTER TABLE [dbo].[UserAccounts] ADD  DEFAULT ((0)) FOR [FailedLoginCount]
GO
ALTER TABLE [dbo].[UserAccounts] ADD  DEFAULT ((0)) FOR [IsDeleted]
GO
ALTER TABLE [dbo].[UserAccounts] ADD  DEFAULT (getdate()) FOR [CreatedDate]
GO
ALTER TABLE [dbo].[UserLoginLog] ADD  DEFAULT (sysdatetime()) FOR [LoginTime]
GO
ALTER TABLE [dbo].[UserPasswordLog] ADD  DEFAULT (sysdatetime()) FOR [ChangedAt]
GO
ALTER TABLE [dbo].[PasswordHistory]  WITH CHECK ADD  CONSTRAINT [FK_PasswordHistory_User] FOREIGN KEY([UserId])
REFERENCES [dbo].[UserAccounts] ([UserId])
ON DELETE CASCADE
GO
ALTER TABLE [dbo].[PasswordHistory] CHECK CONSTRAINT [FK_PasswordHistory_User]
GO
ALTER TABLE [dbo].[UserAccounts]  WITH NOCHECK ADD FOREIGN KEY([GroupId])
REFERENCES [dbo].[GroupPermissions] ([GroupId])
GO
ALTER TABLE [dbo].[UserLoginLog]  WITH CHECK ADD FOREIGN KEY([UserId])
REFERENCES [dbo].[UserAccounts] ([UserId])
GO
ALTER TABLE [dbo].[UserPasswordLog]  WITH CHECK ADD FOREIGN KEY([UserId])
REFERENCES [dbo].[UserAccounts] ([UserId])
GO

-- =============================================================================
-- [CL_TRAILDATA] (Siemens WinCC Audit Trail Table)
-- =============================================================================
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'CL_TRAILDATA' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE [dbo].[CL_TRAILDATA] (
        [ID]                     INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [ProjectID]              NVARCHAR(50) NULL,
        [ProjectName]            NVARCHAR(100) NULL,
        [DateTime]               NVARCHAR(50) NULL,
        [TimeZoneOffset]         INT NULL,
        [WindowsUser]            NVARCHAR(50) NULL,
        [ApplicationUser]        NVARCHAR(50) NULL,
        [ComputerName]           NVARCHAR(50) NULL,
        [CategoryID]             INT NULL DEFAULT 17,
        [SubCategoryID]          INT NULL DEFAULT 0,
        [TargetID]               INT NULL DEFAULT 0,
        [TargetName]             NVARCHAR(255) NULL,
        [SpecificChangeID]       NVARCHAR(255) NULL,
        [ModificationID]         INT NULL DEFAULT 5,
        [OldValue]               NVARCHAR(MAX) NULL,
        [NewValue]               NVARCHAR(MAX) NULL,
        [OperatorMsgID]          INT NULL DEFAULT 0,
        [Reason]                 NVARCHAR(500) NULL,
        [AuditType]              NVARCHAR(10) NULL DEFAULT 'OA',
        [Legacy_ProjectGUID]     NVARCHAR(50) NULL,
        [Legacy_DatabaseName]    NVARCHAR(100) NULL,
        [Legacy_ApplicationName] NVARCHAR(100) NULL,
        [Legacy_TableName]       NVARCHAR(100) NULL,
        [Legacy_FieldName]       NVARCHAR(100) NULL,
        [Legacy_EventType]       NVARCHAR(100) NULL,
        [Legacy_EventItem]       NVARCHAR(100) NULL,
        [LocalIPAddress]         NVARCHAR(50) NULL,
        [RemoteIPAddress]        NVARCHAR(50) NULL,
        [ProductName]            NVARCHAR(50) NULL DEFAULT 'WinCC',
        [ApplicationName]        NVARCHAR(50) NULL DEFAULT 'CCS720',
        [TrackingCheckSum]       NVARCHAR(100) NULL
    );
END
GO
