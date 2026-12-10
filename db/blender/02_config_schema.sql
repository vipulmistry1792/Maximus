/* ============================================================================
   CCS.DataService — configuration schema (tables edited by CCS.ConfigUI) — SQL Server
   Generated to match the EF Core model in src/CCS.Infrastructure.Sql/Context/CcsDbContext.cs.
   RUN AFTER 01_core_schema_sqlserver.sql.
   Idempotent (guarded). Enums stored as .NET name in NVARCHAR(32). Id is IDENTITY.
   Object names follow EF Core's default convention.
   ============================================================================ */
SET XACT_ABORT ON;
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
    [RowGroup] NVARCHAR(128) NULL,
    [Trigger] NVARCHAR(16) NOT NULL,
    [TriggerTagKey] NVARCHAR(MAX) NULL,
    [TriggerEdgeMode] NVARCHAR(24) NOT NULL CONSTRAINT [DF_TagWriteMapping_TriggerEdgeMode_New] DEFAULT 'Rising',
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
END;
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
END;
GO

/* ---- indexes ---- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ServerConfiguration_ServerId' AND object_id = OBJECT_ID(N'[dbo].[ServerConfiguration]'))
    CREATE UNIQUE INDEX [IX_ServerConfiguration_ServerId] ON [dbo].[ServerConfiguration] ([ServerId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AlarmConfiguration_TagKey_BitNumber' AND object_id = OBJECT_ID(N'[dbo].[AlarmConfiguration]'))
    CREATE UNIQUE INDEX [IX_AlarmConfiguration_TagKey_BitNumber] ON [dbo].[AlarmConfiguration] ([TagKey], [BitNumber]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TagWriteMapping_TagKey_TargetTable_TargetColumn' AND object_id = OBJECT_ID(N'[dbo].[TagWriteMapping]'))
BEGIN
    ;WITH CTE AS (
        SELECT Id, ROW_NUMBER() OVER (PARTITION BY TagKey, TargetTable, TargetColumn ORDER BY Id) as rn
        FROM [dbo].[TagWriteMapping]
    )
    DELETE FROM CTE WHERE rn > 1;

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

/* ---- Alter tables for existing databases (idempotent columns) ---- */
IF OBJECT_ID(N'[dbo].[TagWriteMapping]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagKey') IS NULL
        ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagKey] NVARCHAR(256) NULL;
    IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagValue') IS NULL
        ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagValue] FLOAT NULL;
    IF COL_LENGTH('dbo.TagWriteMapping', 'TriggerEdgeMode') IS NULL
        ALTER TABLE [dbo].[TagWriteMapping] ADD [TriggerEdgeMode] NVARCHAR(24) NOT NULL CONSTRAINT [DF_TagWriteMapping_TriggerEdgeMode] DEFAULT 'Rising';
END
GO

