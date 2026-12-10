/* ============================================================================
   CCS.DataService — core schema (master, history, audit, report-template tables) — SQL Server
   Generated to match the EF Core model in src/CCS.Infrastructure.Sql/Context/CcsDbContext.cs.
   RUN ORDER: 01_core_schema_sqlserver.sql -> 02_config_schema.sql -> ../seed/protocols/00_all_ccs_seed.sql
   Idempotent (guarded). Enums stored as .NET name in NVARCHAR(32). Id is IDENTITY.
   Object names follow EF Core's default convention.
   ============================================================================ */
SET XACT_ABORT ON;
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
END;
GO

/* ---- foreign keys ---- */
IF OBJECT_ID(N'[dbo].[FK_ReportTemplateField_ReportTemplate_ReportTemplateId]', N'F') IS NULL
    ALTER TABLE [dbo].[ReportTemplateField] WITH CHECK
        ADD CONSTRAINT [FK_ReportTemplateField_ReportTemplate_ReportTemplateId]
        FOREIGN KEY ([ReportTemplateId]) REFERENCES [dbo].[ReportTemplate] ([Id]) ON DELETE CASCADE;
GO

/* ---- indexes ---- */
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
