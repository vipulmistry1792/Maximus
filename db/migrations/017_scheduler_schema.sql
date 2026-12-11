-- ============================================================================
-- 017_scheduler_schema.sql
-- Automated Report Scheduler & Idempotent Execution Audit Log
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Report Schedules
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportSchedule' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportSchedule (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportSchedule PRIMARY KEY,
        ScheduleKey NVARCHAR(64) NOT NULL,
        Name NVARCHAR(128) NOT NULL,
        ReportKey NVARCHAR(64) NOT NULL,
        TemplateKey NVARCHAR(64) NULL,
        ScheduleType NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportSchedule_Type DEFAULT 'Daily', -- Daily | Weekly | Monthly | ShiftEnd | BatchCompletion | Cron
        CronOrTimeExpr NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportSchedule_Expr DEFAULT '0 0 * * *',
        OutputFormatsCsv NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportSchedule_Formats DEFAULT 'PDF',
        DeliveryMode NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportSchedule_Delivery DEFAULT 'Folder', -- Folder | Email | Both
        DeliveryFolder NVARCHAR(512) NULL,
        EmailRecipients NVARCHAR(1024) NULL,
        ParametersJson NVARCHAR(MAX) NULL,
        MaxRetries INT NOT NULL CONSTRAINT DF_ReportSchedule_Retries DEFAULT 3,
        SiteConfigurationId BIGINT NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_ReportSchedule_Active DEFAULT 1,
        LastRunUtc DATETIMEOFFSET NULL,
        NextRunUtc DATETIMEOFFSET NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportSchedule_Created DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_ReportSchedule_Key ON dbo.ReportSchedule (ScheduleKey);
    CREATE NONCLUSTERED INDEX IX_ReportSchedule_Due ON dbo.ReportSchedule (IsActive, NextRunUtc);
    PRINT 'Created table dbo.ReportSchedule';
END
GO

-- 2. Scheduler Execution Audit & Idempotency Log
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportScheduleRunLog' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportScheduleRunLog (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportScheduleRunLog PRIMARY KEY,
        ScheduleKey NVARCHAR(64) NOT NULL,
        IdempotencyKey NVARCHAR(192) NOT NULL,
        WorkerNodeId NVARCHAR(128) NOT NULL,
        AttemptNumber INT NOT NULL CONSTRAINT DF_ReportScheduleRunLog_Attempt DEFAULT 1,
        Status NVARCHAR(32) NOT NULL, -- Succeeded | Failed | Retrying | Skipped
        OutputPath NVARCHAR(512) NULL,
        Sha256Hex NVARCHAR(64) NULL,
        ErrorMessage NVARCHAR(1024) NULL,
        StartedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportScheduleRunLog_Started DEFAULT SYSDATETIMEOFFSET(),
        CompletedAtUtc DATETIMEOFFSET NULL
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_ReportScheduleRunLog_Idemp
        ON dbo.ReportScheduleRunLog (IdempotencyKey);
    CREATE NONCLUSTERED INDEX IX_ReportScheduleRunLog_Sched_Time
        ON dbo.ReportScheduleRunLog (ScheduleKey, StartedAtUtc DESC);
    PRINT 'Created table dbo.ReportScheduleRunLog';
END
GO
