-- ============================================================================
-- Blank_Database_Setup.sql
-- Turnkey Clean / Blank Database Initialization for Non-Fitzpatrick Machines
-- (Tablet Presses, Fluid Bed Dryers, Bin Blenders, Coaters, Autoclaves, Custom PLCs)
-- Compliant with: 21 CFR Part 11, EU Annex 11, GAMP 5
-- Idempotent & Guarded: Safe to execute on a new or existing database.
-- ============================================================================

USE [master];
GO

-- ----------------------------------------------------------------------------
-- Change target database name here if desired (Default: OmniBatch_DataService)
-- ----------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = 'OmniBatch_DataService')
BEGIN
    CREATE DATABASE [OmniBatch_DataService];
    PRINT 'Created database [OmniBatch_DataService]';
END
ELSE
BEGIN
    PRINT 'Database [OmniBatch_DataService] already exists.';
END
GO

USE [OmniBatch_DataService];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

PRINT '========================================================================';
PRINT '  PHASE 1: CORE DATA SERVICE PLATFORM SCHEMA (Clean Architecture / EF)  ';
PRINT '========================================================================';
GO

IF OBJECT_ID(N'[dbo].[DeviceMaster]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DeviceMaster] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [DeviceKey] NVARCHAR(128) NOT NULL,
        [Name] NVARCHAR(128) NOT NULL,
        [Description] NVARCHAR(MAX) NULL,
        [ServerId] NVARCHAR(MAX) NOT NULL,
        [Enabled] BIT NOT NULL,
        [Location] NVARCHAR(MAX) NULL,
        [Status] NVARCHAR(32) NOT NULL,
        [LastSeenUtc] DATETIMEOFFSET NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_DeviceMaster] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[DeviceMaster]';
END;
GO

IF OBJECT_ID(N'[dbo].[TagMaster]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TagMaster] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [TagKey] NVARCHAR(256) NOT NULL,
        [DeviceKey] NVARCHAR(128) NOT NULL,
        [NodeId] NVARCHAR(MAX) NOT NULL,
        [Name] NVARCHAR(MAX) NOT NULL,
        [Units] NVARCHAR(MAX) NULL,
        [DataType] NVARCHAR(32) NOT NULL,
        [Enabled] BIT NOT NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_TagMaster] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[TagMaster]';
END;
GO

IF OBJECT_ID(N'[dbo].[TagConfiguration]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TagConfiguration] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [TagKey] NVARCHAR(256) NOT NULL,
        [Mode] NVARCHAR(32) NOT NULL,
        [SamplingIntervalMs] INT NOT NULL,
        [PublishingIntervalMs] INT NOT NULL,
        [Deadband] FLOAT NOT NULL,
        [DeadbandPercent] FLOAT NULL,
        [QueueSize] INT NOT NULL,
        [HasAlarm] BIT NOT NULL,
        [AlarmType] NVARCHAR(32) NULL,
        [Enabled] BIT NOT NULL,
        [Historize] BIT NOT NULL CONSTRAINT [DF_TagConfiguration_Historize] DEFAULT(0),
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_TagConfiguration] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[TagConfiguration]';
END;
GO

IF OBJECT_ID(N'[dbo].[DeviceConfiguration]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DeviceConfiguration] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [DeviceKey] NVARCHAR(128) NOT NULL,
        [Protocol] NVARCHAR(32) NOT NULL,
        [EndpointUrl] NVARCHAR(MAX) NULL,
        [PollIntervalMs] INT NOT NULL,
        [ReconnectDelayMs] INT NOT NULL,
        [HeartbeatIntervalMs] INT NOT NULL,
        [WatchdogTimeoutMs] INT NOT NULL,
        [Enabled] BIT NOT NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_DeviceConfiguration] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[DeviceConfiguration]';
END;
GO

IF OBJECT_ID(N'[dbo].[TagHistory]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TagHistory] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Machine] NVARCHAR(128) NOT NULL,
        [TagName] NVARCHAR(256) NOT NULL,
        [Value] FLOAT NULL,
        [StringValue] NVARCHAR(MAX) NULL,
        [Quality] NVARCHAR(32) NOT NULL,
        [SourceTimestampUtc] DATETIMEOFFSET NOT NULL,
        [ServerTimestampUtc] DATETIMEOFFSET NOT NULL,
        [Status] NVARCHAR(MAX) NOT NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_TagHistory] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[TagHistory]';
END;
GO

IF OBJECT_ID(N'[dbo].[AlarmHistory]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AlarmHistory] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Machine] NVARCHAR(128) NOT NULL,
        [TagName] NVARCHAR(MAX) NULL,
        [AlarmClass] NVARCHAR(MAX) NULL,
        [Message] NVARCHAR(MAX) NOT NULL,
        [State] INT NOT NULL,
        [Priority] INT NOT NULL,
        [RaisedUtc] DATETIMEOFFSET NOT NULL,
        [ClearedUtc] DATETIMEOFFSET NULL,
        [AckedBy] NVARCHAR(MAX) NULL,
        [AckedUtc] DATETIMEOFFSET NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_AlarmHistory] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[AlarmHistory]';
END;
GO

IF OBJECT_ID(N'[dbo].[EventHistory]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[EventHistory] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Source] NVARCHAR(MAX) NOT NULL,
        [EventType] NVARCHAR(MAX) NOT NULL,
        [Message] NVARCHAR(MAX) NOT NULL,
        [Severity] INT NOT NULL,
        [OccurredUtc] DATETIMEOFFSET NOT NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_EventHistory] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[EventHistory]';
END;
GO

IF OBJECT_ID(N'[dbo].[AuditHistory]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AuditHistory] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [UserName] NVARCHAR(MAX) NOT NULL,
        [Action] NVARCHAR(MAX) NOT NULL,
        [Reason] NVARCHAR(MAX) NULL,
        [OldValue] NVARCHAR(MAX) NULL,
        [NewValue] NVARCHAR(MAX) NULL,
        [Comment] NVARCHAR(MAX) NULL,
        [ElectronicSignature] NVARCHAR(MAX) NULL,
        [SignatureHash] NVARCHAR(64) NOT NULL,
        [PreviousHash] NVARCHAR(64) NULL,
        [TimestampUtc] DATETIMEOFFSET NOT NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_AuditHistory] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[AuditHistory]';
END;
GO

IF OBJECT_ID(N'[dbo].[BatchHistory]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[BatchHistory] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [BatchId] NVARCHAR(128) NOT NULL,
        [RecipeType] NVARCHAR(64) NOT NULL,
        [RecipeName] NVARCHAR(MAX) NULL,
        [StartTimeUtc] DATETIMEOFFSET NULL,
        [EndTimeUtc] DATETIMEOFFSET NULL,
        [CheckedBy] NVARCHAR(MAX) NULL,
        [ApprovedBy] NVARCHAR(MAX) NULL,
        [LotNo] FLOAT NULL,
        [ChargeNo] FLOAT NULL,
        [ExecStatus] NVARCHAR(MAX) NULL,
        [AlarmStatus] NVARCHAR(MAX) NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_BatchHistory] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[BatchHistory]';
END;
GO

IF OBJECT_ID(N'[dbo].[BatchSummary]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[BatchSummary] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [BatchId] NVARCHAR(128) NOT NULL,
        [LotNo] FLOAT NULL,
        [ChargeNo] FLOAT NULL,
        [RunningMode] NVARCHAR(MAX) NOT NULL,
        [Device] NVARCHAR(128) NOT NULL,
        [PathStartTimeUtc] DATETIMEOFFSET NULL,
        [Minimum] FLOAT NULL,
        [Maximum] FLOAT NULL,
        [Average] FLOAT NULL,
        [Units] NVARCHAR(MAX) NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_BatchSummary] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[BatchSummary]';
END;
GO

IF OBJECT_ID(N'[dbo].[CommunicationLog]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[CommunicationLog] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [ServerId] NVARCHAR(128) NOT NULL,
        [DeviceKey] NVARCHAR(MAX) NULL,
        [Direction] NVARCHAR(MAX) NOT NULL,
        [Category] NVARCHAR(MAX) NOT NULL,
        [Detail] NVARCHAR(MAX) NULL,
        [Success] BIT NOT NULL,
        [DurationMs] BIGINT NULL,
        [OccurredUtc] DATETIMEOFFSET NOT NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_CommunicationLog] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[CommunicationLog]';
END;
GO

IF OBJECT_ID(N'[dbo].[ServiceLog]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ServiceLog] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Level] NVARCHAR(MAX) NOT NULL,
        [Category] NVARCHAR(MAX) NULL,
        [Message] NVARCHAR(MAX) NOT NULL,
        [Exception] NVARCHAR(MAX) NULL,
        [MachineName] NVARCHAR(MAX) NULL,
        [OccurredUtc] DATETIMEOFFSET NOT NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_ServiceLog] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[ServiceLog]';
END;
GO

IF OBJECT_ID(N'[dbo].[DeadLetterQueue]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DeadLetterQueue] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Payload] NVARCHAR(MAX) NOT NULL,
        [Reason] NVARCHAR(MAX) NOT NULL,
        [Attempts] INT NOT NULL,
        [FirstFailedUtc] DATETIMEOFFSET NOT NULL,
        [LastFailedUtc] DATETIMEOFFSET NOT NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_DeadLetterQueue] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[DeadLetterQueue]';
END;
GO

IF OBJECT_ID(N'[dbo].[StoreForwardQueue]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[StoreForwardQueue] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Payload] NVARCHAR(MAX) NOT NULL,
        [State] NVARCHAR(32) NOT NULL,
        [Attempts] INT NOT NULL,
        [EnqueuedUtc] DATETIMEOFFSET NOT NULL,
        [NextAttemptUtc] DATETIMEOFFSET NULL,
        [LastError] NVARCHAR(MAX) NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_StoreForwardQueue] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[StoreForwardQueue]';
END;
GO

IF OBJECT_ID(N'[dbo].[ReportTemplate]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ReportTemplate] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [TemplateKey] NVARCHAR(64) NOT NULL,
        [Name] NVARCHAR(128) NOT NULL,
        [Description] NVARCHAR(MAX) NULL,
        [RecipeType] NVARCHAR(64) NOT NULL,
        [Revision] INT NOT NULL,
        [IsActive] BIT NOT NULL,
        [IsDefault] BIT NOT NULL,
        [PageSize] NVARCHAR(MAX) NOT NULL,
        [Orientation] NVARCHAR(MAX) NOT NULL,
        [ModifiedBy] NVARCHAR(MAX) NULL,
        [ModifiedAtUtc] DATETIMEOFFSET NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_ReportTemplate] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[ReportTemplate]';
END;
GO

IF OBJECT_ID(N'[dbo].[ReportTemplateField]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ReportTemplateField] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [ReportTemplateId] BIGINT NOT NULL,
        [SourceField] NVARCHAR(128) NOT NULL,
        [Label] NVARCHAR(128) NOT NULL,
        [Section] NVARCHAR(64) NOT NULL,
        [SortOrder] INT NOT NULL,
        [DataType] NVARCHAR(MAX) NOT NULL,
        [FormatString] NVARCHAR(MAX) NULL,
        [Units] NVARCHAR(MAX) NULL,
        [Visible] BIT NOT NULL,
        [Column] INT NOT NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_ReportTemplateField] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[ReportTemplateField]';
END;
GO

-- Core Foreign Keys & Indexes
IF OBJECT_ID(N'[dbo].[FK_ReportTemplateField_ReportTemplate_ReportTemplateId]', N'F') IS NULL
    ALTER TABLE [dbo].[ReportTemplateField] WITH CHECK
        ADD CONSTRAINT [FK_ReportTemplateField_ReportTemplate_ReportTemplateId]
        FOREIGN KEY ([ReportTemplateId]) REFERENCES [dbo].[ReportTemplate] ([Id]) ON DELETE CASCADE;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DeviceMaster_DeviceKey' AND object_id = OBJECT_ID(N'[dbo].[DeviceMaster]'))
    CREATE UNIQUE INDEX [IX_DeviceMaster_DeviceKey] ON [dbo].[DeviceMaster] ([DeviceKey]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TagMaster_TagKey' AND object_id = OBJECT_ID(N'[dbo].[TagMaster]'))
    CREATE UNIQUE INDEX [IX_TagMaster_TagKey] ON [dbo].[TagMaster] ([TagKey]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TagMaster_DeviceKey' AND object_id = OBJECT_ID(N'[dbo].[TagMaster]'))
    CREATE INDEX [IX_TagMaster_DeviceKey] ON [dbo].[TagMaster] ([DeviceKey]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TagConfiguration_TagKey' AND object_id = OBJECT_ID(N'[dbo].[TagConfiguration]'))
    CREATE UNIQUE INDEX [IX_TagConfiguration_TagKey] ON [dbo].[TagConfiguration] ([TagKey]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DeviceConfiguration_DeviceKey' AND object_id = OBJECT_ID(N'[dbo].[DeviceConfiguration]'))
    CREATE UNIQUE INDEX [IX_DeviceConfiguration_DeviceKey] ON [dbo].[DeviceConfiguration] ([DeviceKey]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TagHistory_Machine_TagName_SourceTimestampUtc' AND object_id = OBJECT_ID(N'[dbo].[TagHistory]'))
    CREATE INDEX [IX_TagHistory_Machine_TagName_SourceTimestampUtc] ON [dbo].[TagHistory] ([Machine], [TagName], [SourceTimestampUtc]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TagHistory_SourceTimestampUtc' AND object_id = OBJECT_ID(N'[dbo].[TagHistory]'))
    CREATE INDEX [IX_TagHistory_SourceTimestampUtc] ON [dbo].[TagHistory] ([SourceTimestampUtc]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AlarmHistory_Machine_RaisedUtc' AND object_id = OBJECT_ID(N'[dbo].[AlarmHistory]'))
    CREATE INDEX [IX_AlarmHistory_Machine_RaisedUtc] ON [dbo].[AlarmHistory] ([Machine], [RaisedUtc]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EventHistory_OccurredUtc' AND object_id = OBJECT_ID(N'[dbo].[EventHistory]'))
    CREATE INDEX [IX_EventHistory_OccurredUtc] ON [dbo].[EventHistory] ([OccurredUtc]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditHistory_SignatureHash' AND object_id = OBJECT_ID(N'[dbo].[AuditHistory]'))
    CREATE UNIQUE INDEX [IX_AuditHistory_SignatureHash] ON [dbo].[AuditHistory] ([SignatureHash]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditHistory_TimestampUtc' AND object_id = OBJECT_ID(N'[dbo].[AuditHistory]'))
    CREATE INDEX [IX_AuditHistory_TimestampUtc] ON [dbo].[AuditHistory] ([TimestampUtc]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BatchHistory_BatchId_RecipeType' AND object_id = OBJECT_ID(N'[dbo].[BatchHistory]'))
    CREATE INDEX [IX_BatchHistory_BatchId_RecipeType] ON [dbo].[BatchHistory] ([BatchId], [RecipeType]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BatchHistory_LotNo_ChargeNo' AND object_id = OBJECT_ID(N'[dbo].[BatchHistory]'))
    CREATE INDEX [IX_BatchHistory_LotNo_ChargeNo] ON [dbo].[BatchHistory] ([LotNo], [ChargeNo]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BatchSummary_BatchId_Device' AND object_id = OBJECT_ID(N'[dbo].[BatchSummary]'))
    CREATE INDEX [IX_BatchSummary_BatchId_Device] ON [dbo].[BatchSummary] ([BatchId], [Device]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CommunicationLog_ServerId_OccurredUtc' AND object_id = OBJECT_ID(N'[dbo].[CommunicationLog]'))
    CREATE INDEX [IX_CommunicationLog_ServerId_OccurredUtc] ON [dbo].[CommunicationLog] ([ServerId], [OccurredUtc]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ServiceLog_OccurredUtc' AND object_id = OBJECT_ID(N'[dbo].[ServiceLog]'))
    CREATE INDEX [IX_ServiceLog_OccurredUtc] ON [dbo].[ServiceLog] ([OccurredUtc]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StoreForwardQueue_State_NextAttemptUtc' AND object_id = OBJECT_ID(N'[dbo].[StoreForwardQueue]'))
    CREATE INDEX [IX_StoreForwardQueue_State_NextAttemptUtc] ON [dbo].[StoreForwardQueue] ([State], [NextAttemptUtc]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ReportTemplate_TemplateKey_Revision' AND object_id = OBJECT_ID(N'[dbo].[ReportTemplate]'))
    CREATE UNIQUE INDEX [IX_ReportTemplate_TemplateKey_Revision] ON [dbo].[ReportTemplate] ([TemplateKey], [Revision]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ReportTemplate_RecipeType_IsActive_IsDefault' AND object_id = OBJECT_ID(N'[dbo].[ReportTemplate]'))
    CREATE INDEX [IX_ReportTemplate_RecipeType_IsActive_IsDefault] ON [dbo].[ReportTemplate] ([RecipeType], [IsActive], [IsDefault]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ReportTemplateField_ReportTemplateId_Section_SortOrder' AND object_id = OBJECT_ID(N'[dbo].[ReportTemplateField]'))
    CREATE INDEX [IX_ReportTemplateField_ReportTemplateId_Section_SortOrder] ON [dbo].[ReportTemplateField] ([ReportTemplateId], [Section], [SortOrder]);
GO

PRINT '========================================================================';
PRINT '  PHASE 2: CONFIGURATION SCHEMA (ConfigUI & Dynamic Ingestion Pipeline) ';
PRINT '========================================================================';
GO

IF OBJECT_ID(N'[dbo].[ServerConfiguration]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ServerConfiguration] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [ServerId] NVARCHAR(128) NOT NULL,
        [Name] NVARCHAR(MAX) NOT NULL,
        [Description] NVARCHAR(MAX) NULL,
        [Protocol] NVARCHAR(32) NOT NULL,
        [EndpointUrl] NVARCHAR(MAX) NULL,
        [Username] NVARCHAR(MAX) NULL,
        [Password] NVARCHAR(MAX) NULL,
        [UseSecurity] BIT NOT NULL,
        [ReconnectDelayMs] INT NOT NULL,
        [PollIntervalMs] INT NOT NULL,
        [Enabled] BIT NOT NULL,
        [ModifiedBy] NVARCHAR(MAX) NULL,
        [ModifiedAtUtc] DATETIMEOFFSET NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_ServerConfiguration] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[ServerConfiguration]';
END;
GO

IF OBJECT_ID(N'[dbo].[AlarmConfiguration]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[AlarmConfiguration] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [TagKey] NVARCHAR(256) NOT NULL,
        [AlarmType] NVARCHAR(16) NOT NULL CONSTRAINT [DF_AlarmConfiguration_AlarmType] DEFAULT 'Discrete',
        [BitNumber] INT NOT NULL CONSTRAINT [DF_AlarmConfiguration_BitNumber] DEFAULT 0,
        [AlarmNumber] INT NULL,
        [MessageText] NVARCHAR(MAX) NULL,
        [Enabled] BIT NOT NULL,
        [AlarmClass] NVARCHAR(64) NOT NULL,
        [Priority] INT NOT NULL,
        [HighHigh] FLOAT NULL,
        [High] FLOAT NULL,
        [Low] FLOAT NULL,
        [LowLow] FLOAT NULL,
        [Setpoint] FLOAT NULL,
        [DeviationLimit] FLOAT NULL,
        [Hysteresis] FLOAT NOT NULL,
        [DelayMs] INT NOT NULL,
        [AlarmOnBadQuality] BIT NOT NULL,
        [MessageTemplate] NVARCHAR(MAX) NOT NULL,
        [RequiresAck] BIT NOT NULL,
        [ModifiedBy] NVARCHAR(MAX) NULL,
        [ModifiedAtUtc] DATETIMEOFFSET NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_AlarmConfiguration] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[AlarmConfiguration]';
END;
GO

IF OBJECT_ID(N'[dbo].[TagWriteMapping]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TagWriteMapping] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Name] NVARCHAR(MAX) NOT NULL,
        [TagKey] NVARCHAR(256) NOT NULL,
        [SourceType] NVARCHAR(MAX) NOT NULL,
        [ConstantValue] NVARCHAR(MAX) NULL,
        [TimestampFormat] NVARCHAR(MAX) NULL,
        [TargetTable] NVARCHAR(128) NOT NULL,
        [TargetColumn] NVARCHAR(128) NOT NULL,
        [Operation] NVARCHAR(16) NOT NULL,
        [KeyColumn] NVARCHAR(MAX) NULL,
        [KeyTagKey] NVARCHAR(MAX) NULL,
        [RowGroup] NVARCHAR(MAX) NULL,
        [Trigger] NVARCHAR(16) NOT NULL,
        [TriggerTagKey] NVARCHAR(MAX) NULL,
        [IntervalMs] INT NOT NULL,
        [IntervalTagKey] NVARCHAR(MAX) NULL,
        [IntervalTagUnit] NVARCHAR(MAX) NOT NULL,
        [EnableTagKey] NVARCHAR(256) NULL,
        [EnableTagValue] FLOAT NULL,
        [IdempotencyColumns] NVARCHAR(MAX) NULL,
        [Aggregate] NVARCHAR(16) NOT NULL,
        [Scale] FLOAT NOT NULL,
        [Offset] FLOAT NOT NULL,
        [FormatString] NVARCHAR(MAX) NULL,
        [GoodQualityOnly] BIT NOT NULL,
        [Enabled] BIT NOT NULL,
        [ModifiedBy] NVARCHAR(MAX) NULL,
        [ModifiedAtUtc] DATETIMEOFFSET NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_TagWriteMapping] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[TagWriteMapping]';
END;
GO

IF OBJECT_ID(N'[dbo].[TagWriteMapping]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagKey') IS NULL
    BEGIN
        ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagKey] NVARCHAR(256) NULL;
        PRINT 'Added [EnableTagKey] to [dbo].[TagWriteMapping]';
    END
    IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagValue') IS NULL
    BEGIN
        ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagValue] FLOAT NULL;
        PRINT 'Added [EnableTagValue] to [dbo].[TagWriteMapping]';
    END
END
GO

IF OBJECT_ID(N'[dbo].[LoggingConfiguration]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[LoggingConfiguration] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Name] NVARCHAR(MAX) NOT NULL,
        [IsActive] BIT NOT NULL,
        [CsvEnabled] BIT NOT NULL,
        [CsvDirectory] NVARCHAR(MAX) NOT NULL,
        [CsvFilePattern] NVARCHAR(MAX) NOT NULL,
        [CsvWriteHeader] BIT NOT NULL,
        [CsvRetentionDays] INT NOT NULL,
        [SqlHistoryEnabled] BIT NOT NULL,
        [SqlDeadbandOnly] BIT NOT NULL,
        [SqlRetentionDays] INT NOT NULL,
        [FileLogEnabled] BIT NOT NULL,
        [LogDirectory] NVARCHAR(MAX) NOT NULL,
        [MinimumLevel] NVARCHAR(MAX) NOT NULL,
        [JsonLogEnabled] BIT NOT NULL,
        [EventLogEnabled] BIT NOT NULL,
        [SqlServiceLogEnabled] BIT NOT NULL,
        [LogRetentionDays] INT NOT NULL,
        [BatchSize] INT NOT NULL,
        [BatchFlushIntervalMs] INT NOT NULL,
        [WriterParallelism] INT NOT NULL,
        [StoreAndForward] BIT NOT NULL,
        [ModifiedBy] NVARCHAR(MAX) NULL,
        [ModifiedAtUtc] DATETIMEOFFSET NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_LoggingConfiguration] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[LoggingConfiguration]';
END;
GO

IF OBJECT_ID(N'[dbo].[MappingPostAction]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[MappingPostAction] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Name] NVARCHAR(MAX) NOT NULL,
        [TargetTable] NVARCHAR(128) NOT NULL,
        [RowGroup] NVARCHAR(128) NULL,
        [TagKey] NVARCHAR(256) NOT NULL,
        [Value] NVARCHAR(MAX) NOT NULL,
        [ValueType] NVARCHAR(MAX) NOT NULL,
        [Order] INT NOT NULL,
        [Enabled] BIT NOT NULL,
        [ModifiedBy] NVARCHAR(MAX) NULL,
        [ModifiedAtUtc] DATETIMEOFFSET NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_MappingPostAction] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[MappingPostAction]';
END;
GO

IF OBJECT_ID(N'[dbo].[WriteFailureAction]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[WriteFailureAction] (
        [Id] BIGINT NOT NULL IDENTITY(1,1),
        [Name] NVARCHAR(128) NOT NULL,
        [TargetTable] NVARCHAR(128) NOT NULL,
        [RowGroup] NVARCHAR(128) NULL,
        [Machine] NVARCHAR(128) NOT NULL,
        [Enabled] BIT NOT NULL,
        [FailureTagKey] NVARCHAR(256) NULL,
        [FailureValue] NVARCHAR(64) NOT NULL,
        [ValueType] NVARCHAR(16) NOT NULL,
        [ResetTagOnSuccess] BIT NOT NULL,
        [ResetValue] NVARCHAR(64) NOT NULL,
        [ReasonTagKey] NVARCHAR(256) NULL,
        [ReasonValueType] NVARCHAR(16) NOT NULL,
        [ReasonMaxLength] INT NOT NULL,
        [RaiseDatabaseAlarm] BIT NOT NULL,
        [AlarmClass] NVARCHAR(64) NOT NULL,
        [Priority] INT NOT NULL,
        [MessageTemplate] NVARCHAR(512) NOT NULL,
        [RequiresAck] BIT NOT NULL,
        [ClearAlarmOnSuccess] BIT NOT NULL,
        [WriteEventHistory] BIT NOT NULL,
        [RepeatSuppressionSeconds] INT NOT NULL,
        [ModifiedBy] NVARCHAR(MAX) NULL,
        [ModifiedAtUtc] DATETIMEOFFSET NULL,
        [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
        [CreatedBy] NVARCHAR(MAX) NULL,
        CONSTRAINT [PK_WriteFailureAction] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[WriteFailureAction]';
END;
GO

-- Configuration Indexes
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ServerConfiguration_ServerId' AND object_id = OBJECT_ID(N'[dbo].[ServerConfiguration]'))
    CREATE UNIQUE INDEX [IX_ServerConfiguration_ServerId] ON [dbo].[ServerConfiguration] ([ServerId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AlarmConfiguration_TagKey_BitNumber' AND object_id = OBJECT_ID(N'[dbo].[AlarmConfiguration]'))
    CREATE UNIQUE INDEX [IX_AlarmConfiguration_TagKey_BitNumber] ON [dbo].[AlarmConfiguration] ([TagKey], [BitNumber]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TagWriteMapping_TagKey_TargetTable_TargetColumn' AND object_id = OBJECT_ID(N'[dbo].[TagWriteMapping]'))
BEGIN
    CREATE UNIQUE INDEX [IX_TagWriteMapping_TagKey_TargetTable_TargetColumn] ON [dbo].[TagWriteMapping] ([TagKey], [TargetTable], [TargetColumn]);
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TagWriteMapping_TargetTable_RowGroup' AND object_id = OBJECT_ID(N'[dbo].[TagWriteMapping]'))
    CREATE INDEX [IX_TagWriteMapping_TargetTable_RowGroup] ON [dbo].[TagWriteMapping] ([TargetTable], [RowGroup]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LoggingConfiguration_IsActive' AND object_id = OBJECT_ID(N'[dbo].[LoggingConfiguration]'))
    CREATE INDEX [IX_LoggingConfiguration_IsActive] ON [dbo].[LoggingConfiguration] ([IsActive]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MappingPostAction_TargetTable_RowGroup_Order' AND object_id = OBJECT_ID(N'[dbo].[MappingPostAction]'))
    CREATE INDEX [IX_MappingPostAction_TargetTable_RowGroup_Order] ON [dbo].[MappingPostAction] ([TargetTable], [RowGroup], [Order]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WriteFailureAction_TargetTable_RowGroup' AND object_id = OBJECT_ID(N'[dbo].[WriteFailureAction]'))
    CREATE INDEX [IX_WriteFailureAction_TargetTable_RowGroup] ON [dbo].[WriteFailureAction] ([TargetTable], [RowGroup]);
GO

PRINT '========================================================================';
PRINT '  PHASE 3: BATCH SIGN-OFF COLUMNS (21 CFR Part 11 Electronic Signatures)';
PRINT '========================================================================';
GO

IF COL_LENGTH('dbo.BatchHistory','CheckedDateUtc') IS NULL
BEGIN
    ALTER TABLE [dbo].[BatchHistory] ADD [CheckedDateUtc] DATETIMEOFFSET NULL;
    PRINT 'Added BatchHistory.CheckedDateUtc';
END
GO
IF COL_LENGTH('dbo.BatchHistory','ApprovedDateUtc') IS NULL
BEGIN
    ALTER TABLE [dbo].[BatchHistory] ADD [ApprovedDateUtc] DATETIMEOFFSET NULL;
    PRINT 'Added BatchHistory.ApprovedDateUtc';
END
GO

PRINT '========================================================================';
PRINT '  PHASE 4: DYNAMIC MULTI-SITE, MULTI-EQUIPMENT & REPORTING SCHEMA       ';
PRINT '========================================================================';
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'SiteConfiguration' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.SiteConfiguration (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SiteConfiguration PRIMARY KEY,
        SiteCode NVARCHAR(64) NOT NULL,
        CompanyName NVARCHAR(256) NOT NULL,
        SiteName NVARCHAR(256) NOT NULL,
        FacilityCode NVARCHAR(64) NULL,
        TimeZoneId NVARCHAR(64) NOT NULL CONSTRAINT DF_SiteConfiguration_TimeZoneId DEFAULT 'UTC',
        DateFormat NVARCHAR(32) NOT NULL CONSTRAINT DF_SiteConfiguration_DateFormat DEFAULT 'dd-MMM-yyyy',
        TimeFormat NVARCHAR(32) NOT NULL CONSTRAINT DF_SiteConfiguration_TimeFormat DEFAULT 'HH:mm:ss',
        LogoPath NVARCHAR(512) NULL,
        FooterText NVARCHAR(256) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_SiteConfiguration_IsActive DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_SiteConfiguration_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_SiteConfiguration_SiteCode ON dbo.SiteConfiguration (SiteCode);
    PRINT 'Created table dbo.SiteConfiguration';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'EquipmentProfile' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.EquipmentProfile (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_EquipmentProfile PRIMARY KEY,
        EquipmentCode NVARCHAR(64) NOT NULL,
        Name NVARCHAR(128) NOT NULL,
        Category NVARCHAR(64) NOT NULL CONSTRAINT DF_EquipmentProfile_Category DEFAULT 'Custom',
        Model NVARCHAR(64) NULL,
        SerialNumber NVARCHAR(64) NULL,
        AssetId NVARCHAR(64) NULL,
        SiteConfigurationId BIGINT NULL CONSTRAINT FK_EquipmentProfile_SiteConfiguration REFERENCES dbo.SiteConfiguration(Id) ON DELETE SET NULL,
        DefaultTemplateKey NVARCHAR(64) NULL,
        ProcessLogTableName NVARCHAR(128) NOT NULL CONSTRAINT DF_EquipmentProfile_ProcessLogTableName DEFAULT 'DataLog',
        BatchSummaryTableName NVARCHAR(128) NOT NULL CONSTRAINT DF_EquipmentProfile_BatchSummaryTableName DEFAULT 'Batch_Summary',
        IsActive BIT NOT NULL CONSTRAINT DF_EquipmentProfile_IsActive DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_EquipmentProfile_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_EquipmentProfile_EquipmentCode ON dbo.EquipmentProfile (EquipmentCode);
    PRINT 'Created table dbo.EquipmentProfile';
END
GO

-- Extend ReportTemplate
IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplate' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'EquipmentProfileId')
        ALTER TABLE dbo.ReportTemplate ADD EquipmentProfileId BIGINT NULL CONSTRAINT FK_ReportTemplate_EquipmentProfile REFERENCES dbo.EquipmentProfile(Id) ON DELETE SET NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'SiteConfigurationId')
        ALTER TABLE dbo.ReportTemplate ADD SiteConfigurationId BIGINT NULL CONSTRAINT FK_ReportTemplate_SiteConfiguration REFERENCES dbo.SiteConfiguration(Id) ON DELETE SET NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'Status')
        ALTER TABLE dbo.ReportTemplate ADD Status NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplate_Status DEFAULT 'Approved';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'RequireSignOff')
        ALTER TABLE dbo.ReportTemplate ADD RequireSignOff BIT NOT NULL CONSTRAINT DF_ReportTemplate_RequireSignOff DEFAULT 1;

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplate') AND name = 'ShowEmptySections')
        ALTER TABLE dbo.ReportTemplate ADD ShowEmptySections BIT NOT NULL CONSTRAINT DF_ReportTemplate_ShowEmptySections DEFAULT 1;

    PRINT 'Extended ReportTemplate with equipment & lifecycle metadata';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateSection' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportTemplateSection (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportTemplateSection PRIMARY KEY,
        ReportTemplateId BIGINT NOT NULL CONSTRAINT FK_ReportTemplateSection_ReportTemplate REFERENCES dbo.ReportTemplate(Id) ON DELETE CASCADE,
        SectionKey NVARCHAR(64) NOT NULL,
        Title NVARCHAR(128) NOT NULL,
        SectionType NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportTemplateSection_SectionType DEFAULT 'ProcessDataLog',
        SortOrder INT NOT NULL CONSTRAINT DF_ReportTemplateSection_SortOrder DEFAULT 0,
        PageBreakBefore BIT NOT NULL CONSTRAINT DF_ReportTemplateSection_PageBreakBefore DEFAULT 0,
        ShowIfEmpty BIT NOT NULL CONSTRAINT DF_ReportTemplateSection_ShowIfEmpty DEFAULT 1,
        Description NVARCHAR(512) NULL,
        Visible BIT NOT NULL CONSTRAINT DF_ReportTemplateSection_Visible DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportTemplateSection_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE NONCLUSTERED INDEX IX_ReportTemplateSection_Template_Order ON dbo.ReportTemplateSection (ReportTemplateId, SortOrder);
    PRINT 'Created table dbo.ReportTemplateSection';
END
GO

-- Extend ReportTemplateField
IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateField' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'ReportTemplateSectionId')
        ALTER TABLE dbo.ReportTemplateField ADD ReportTemplateSectionId BIGINT NULL CONSTRAINT FK_ReportTemplateField_Section REFERENCES dbo.ReportTemplateSection(Id) ON DELETE NO ACTION;

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'TableSource')
        ALTER TABLE dbo.ReportTemplateField ADD TableSource NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportTemplateField_TableSource DEFAULT 'ProcessDataLog';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'WidthPercentage')
        ALTER TABLE dbo.ReportTemplateField ADD WidthPercentage REAL NOT NULL CONSTRAINT DF_ReportTemplateField_WidthPercentage DEFAULT 100.0;

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'Alignment')
        ALTER TABLE dbo.ReportTemplateField ADD Alignment NVARCHAR(16) NOT NULL CONSTRAINT DF_ReportTemplateField_Alignment DEFAULT 'Left';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'AggregationType')
        ALTER TABLE dbo.ReportTemplateField ADD AggregationType NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateField_AggregationType DEFAULT 'None';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateField') AND name = 'OutOfSpecRule')
        ALTER TABLE dbo.ReportTemplateField ADD OutOfSpecRule NVARCHAR(256) NULL;

    PRINT 'Extended ReportTemplateField with multi-source attributes';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateChart' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportTemplateChart (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportTemplateChart PRIMARY KEY,
        ReportTemplateId BIGINT NOT NULL CONSTRAINT FK_ReportTemplateChart_ReportTemplate REFERENCES dbo.ReportTemplate(Id) ON DELETE CASCADE,
        ReportTemplateSectionId BIGINT NULL CONSTRAINT FK_ReportTemplateChart_Section REFERENCES dbo.ReportTemplateSection(Id) ON DELETE NO ACTION,
        Title NVARCHAR(128) NOT NULL,
        Height REAL NOT NULL CONSTRAINT DF_ReportTemplateChart_Height DEFAULT 600.0,
        SortOrder INT NOT NULL CONSTRAINT DF_ReportTemplateChart_SortOrder DEFAULT 0,
        PrimaryAxisTitle NVARCHAR(64) NULL,
        SecondaryAxisTitle NVARCHAR(64) NULL,
        PrimaryAxisMin FLOAT NULL,
        PrimaryAxisMax FLOAT NULL,
        PageBreakBefore BIT NOT NULL CONSTRAINT DF_ReportTemplateChart_PageBreakBefore DEFAULT 1,
        Visible BIT NOT NULL CONSTRAINT DF_ReportTemplateChart_Visible DEFAULT 1,
        DataSource NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateChart_DataSource DEFAULT 'Auto',
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportTemplateChart_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE NONCLUSTERED INDEX IX_ReportTemplateChart_Template_Order ON dbo.ReportTemplateChart (ReportTemplateId, SortOrder);
    PRINT 'Created table dbo.ReportTemplateChart';
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.ReportTemplateChart') AND name = 'DataSource')
    BEGIN
        ALTER TABLE dbo.ReportTemplateChart ADD DataSource NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateChart_DataSource DEFAULT 'Auto';
        PRINT 'Added DataSource column to dbo.ReportTemplateChart';
    END
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportTemplateChartSeries' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportTemplateChartSeries (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportTemplateChartSeries PRIMARY KEY,
        ReportTemplateChartId BIGINT NOT NULL CONSTRAINT FK_ReportTemplateChartSeries_Chart REFERENCES dbo.ReportTemplateChart(Id) ON DELETE CASCADE,
        SourceTag NVARCHAR(128) NOT NULL,
        Title NVARCHAR(128) NOT NULL,
        SeriesType NVARCHAR(32) NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_SeriesType DEFAULT 'Line',
        ColorHex NVARCHAR(16) NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_ColorHex DEFAULT '#1976D2',
        LineWidth INT NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_LineWidth DEFAULT 2,
        UseSecondaryAxis BIT NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_UseSecondaryAxis DEFAULT 0,
        HighLimit FLOAT NULL,
        LowLimit FLOAT NULL,
        SortOrder INT NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_SortOrder DEFAULT 0,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportTemplateChartSeries_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    PRINT 'Created table dbo.ReportTemplateChartSeries';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ReportSignatureWorkflow' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.ReportSignatureWorkflow (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReportSignatureWorkflow PRIMARY KEY,
        ReportTemplateId BIGINT NOT NULL CONSTRAINT FK_ReportSignatureWorkflow_Template REFERENCES dbo.ReportTemplate(Id) ON DELETE CASCADE,
        StepNumber INT NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_StepNumber DEFAULT 1,
        RoleName NVARCHAR(64) NOT NULL,
        Caption NVARCHAR(128) NOT NULL,
        DefaultMeaning NVARCHAR(128) NOT NULL,
        IsMandatory BIT NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_IsMandatory DEFAULT 1,
        TargetUserColumn NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_TargetUserColumn DEFAULT 'Checked_By',
        TargetDateColumn NVARCHAR(64) NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_TargetDateColumn DEFAULT 'Checked_By_Date',
        IsActive BIT NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_IsActive DEFAULT 1,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_ReportSignatureWorkflow_CreatedAtUtc DEFAULT SYSDATETIMEOFFSET(),
        CreatedBy NVARCHAR(128) NULL
    );
    CREATE UNIQUE NONCLUSTERED INDEX UQ_ReportSignatureWorkflow_Step ON dbo.ReportSignatureWorkflow (ReportTemplateId, StepNumber);
    PRINT 'Created table dbo.ReportSignatureWorkflow';
END
GO

PRINT '========================================================================';
PRINT '  PHASE 5: GENERIC / BASE MULTI-EQUIPMENT SEED (Zero Fitzpatrick Data)  ';
PRINT '========================================================================';
GO

-- 1. Default Generic Site Configuration
IF NOT EXISTS (SELECT 1 FROM dbo.SiteConfiguration WHERE SiteCode = 'PLANT-01')
BEGIN
    INSERT INTO dbo.SiteConfiguration (
        SiteCode, CompanyName, SiteName, FacilityCode, TimeZoneId, DateFormat, TimeFormat, FooterText, IsActive
    ) VALUES (
        'PLANT-01',
        'Pharmaceutical Manufacturing Plant',
        'Main Formulation Facility',
        'BLDG-01',
        'Asia/Kolkata',
        'dd-MMM-yyyy',
        'HH:mm:ss',
        'Automated Data Acquisition & Electronic Batch Record System',
        1
    );
    PRINT 'Seeded default SiteConfiguration: PLANT-01';
END
GO

DECLARE @DefaultSiteId BIGINT = (SELECT TOP 1 Id FROM dbo.SiteConfiguration WHERE SiteCode = 'PLANT-01');

-- 2. Base Generic Equipment Profile (Custom Machine)
IF NOT EXISTS (SELECT 1 FROM dbo.EquipmentProfile WHERE EquipmentCode = 'EQUIP-01')
BEGIN
    INSERT INTO dbo.EquipmentProfile (
        EquipmentCode, Name, Category, Model, SerialNumber, AssetId, SiteConfigurationId,
        DefaultTemplateKey, ProcessLogTableName, BatchSummaryTableName, IsActive
    ) VALUES (
        'EQUIP-01', 'General Production Machine', 'Custom', 'GEN-V1', 'SN-001', 'EQ/PRD/01',
        @DefaultSiteId, 'GENERIC-STANDARD', 'Batch_Data_Prod', 'Batch_Summary', 1
    );
    PRINT 'Seeded generic EquipmentProfile: EQUIP-01';
END
GO

-- 3. Standard Generic Batch Report Template
DECLARE @EquipProfileId BIGINT = (SELECT TOP 1 Id FROM dbo.EquipmentProfile WHERE EquipmentCode = 'EQUIP-01');
DECLARE @SiteId BIGINT = (SELECT TOP 1 Id FROM dbo.SiteConfiguration WHERE SiteCode = 'PLANT-01');

IF NOT EXISTS (SELECT 1 FROM dbo.ReportTemplate WHERE TemplateKey = 'GENERIC-STANDARD')
BEGIN
    INSERT INTO dbo.ReportTemplate (
        TemplateKey, Name, Description, RecipeType, EquipmentProfileId, SiteConfigurationId,
        Status, Revision, IsActive, IsDefault, PageSize, Orientation, RequireSignOff, ShowEmptySections,
        CreatedAtUtc, CreatedBy
    ) VALUES (
        'GENERIC-STANDARD', 'Standard Industrial Batch Report',
        'Turnkey 21 CFR Part 11 compliant batch report for general pharmaceutical & industrial equipment',
        'Production', @EquipProfileId, @SiteId,
        'Approved', 1, 1, 1, 'A4', 'Portrait', 1, 1,
        SYSDATETIMEOFFSET(), 'installer'
    );

    DECLARE @TplGenId BIGINT = SCOPE_IDENTITY();

    -- Sections
    INSERT INTO dbo.ReportTemplateSection (ReportTemplateId, SectionKey, Title, SectionType, SortOrder, PageBreakBefore) VALUES
    (@TplGenId, 'Cover', 'BATCH REPORT', 'CoverPage', 1, 0),
    (@TplGenId, 'RecipeParams', 'PROCESS PARAMETERS', 'RecipeParameters', 2, 1),
    (@TplGenId, 'Alarms', 'BATCH ALARMS', 'Alarms', 3, 1),
    (@TplGenId, 'DataLog', 'PROCESS LOG', 'ProcessDataLog', 4, 1),
    (@TplGenId, 'Audit', 'AUDIT TRAIL', 'AuditTrail', 5, 1),
    (@TplGenId, 'Charts', 'PROCESS TRENDS', 'TrendCharts', 6, 1),
    (@TplGenId, 'Signatures', 'BATCH SIGN-OFF', 'Signatures', 7, 0);

    -- Signatures (Standard 3-Tier Pharma Sign-off)
    INSERT INTO dbo.ReportSignatureWorkflow (ReportTemplateId, StepNumber, RoleName, Caption, DefaultMeaning, IsMandatory, TargetUserColumn, TargetDateColumn) VALUES
    (@TplGenId, 1, 'Operator', 'Prepared & Executed By:', 'Batch Execution Complete', 1, 'StartUser', 'Batch_Start'),
    (@TplGenId, 2, 'Supervisor', 'Reviewed & Verified By:', 'Process Verification', 1, 'Checked_By', 'Checked_By_Date'),
    (@TplGenId, 3, 'QAManager', 'Disposition Approved & Released By:', 'QA Batch Release', 1, 'Approved_By', 'Approved_By_Date');

    PRINT 'Seeded default ReportTemplate: GENERIC-STANDARD';
END
GO

PRINT '========================================================================';
PRINT '  SUCCESS: BLANK DATABASE INITIALIZED SUCCESSFULLY!                     ';
PRINT '========================================================================';
PRINT 'Notice for CCS.ConfigUI:';
PRINT '  If standing up a new machine, set ConfigUI:RequireProvisionedDatabase ';
PRINT '  to false in src\CCS.ConfigUI\appsettings.json until tags are added.   ';
PRINT '========================================================================';
GO
