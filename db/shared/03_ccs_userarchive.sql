/* ============================================================================
   CCS.DataService — WinCC UserArchive-equivalent tables (SQL Server, idempotent)
   Batch_Summary + DataLog (written by mappings), Parameters + ParameterMinMax
   (reference), EquipmentSettings (EAV). Run after 01/02 core+config schema.
   ============================================================================ */
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'[dbo].[Batch_Summary]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Batch_Summary] (
    [Id] BIGINT NOT NULL IDENTITY(1,1),
    [Machine] NVARCHAR(16) NOT NULL,
    [Receipe_Name] NVARCHAR(100) NULL,
    [Batch_ID] NVARCHAR(50) NOT NULL,
    [Batch_Number] NVARCHAR(50) NULL,
    [Product_Name] NVARCHAR(100) NULL,
    [B_Start_Sec_Name] NVARCHAR(50) NULL,
    [B_End_Sec_Name] NVARCHAR(50) NULL,
    [Batch_Start] NVARCHAR(70) NULL,
    [Batch_End] NVARCHAR(70) NULL,
    [Batch_Total_Time] NVARCHAR(50) NULL,
    [BMR_No] NVARCHAR(50) NULL,
    [Area] NVARCHAR(50) NULL,
    [Batch_Size] NVARCHAR(50) NULL,
    [LotNo] NVARCHAR(70) NULL,
    [Checked_By] NVARCHAR(70) NULL,
    [Approved_By] NVARCHAR(70) NULL,
    [Checked_By_Date] NVARCHAR(70) NULL,
    [Approved_By_Date] NVARCHAR(70) NULL,
    [Fingerprint] NVARCHAR(64) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NULL,
    [CreatedBy] NVARCHAR(64) NULL,
    CONSTRAINT [PK_Batch_Summary] PRIMARY KEY ([Id])
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_Batch_Summary_Machine_BatchId' AND object_id=OBJECT_ID(N'[dbo].[Batch_Summary]'))
    CREATE UNIQUE INDEX [IX_Batch_Summary_Machine_BatchId] ON [dbo].[Batch_Summary] ([Machine], [Batch_ID]);
GO

IF OBJECT_ID(N'[dbo].[DataLog]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DataLog] (
    [Id] BIGINT NOT NULL IDENTITY(1,1),
    [Machine] NVARCHAR(16) NULL,
    [Batch_Name] NVARCHAR(50) NOT NULL,
    [Date_DT] NVARCHAR(20) NULL,
    [Time_TM] NVARCHAR(20) NULL,
    [SampleTimeUtc] DATETIMEOFFSET NULL,
    [HFS_CURRENT] FLOAT NULL,
    [VFS_CURRENT] FLOAT NULL,
    [IFS_CURRENT] FLOAT NULL,
    [SB_CURRENT] FLOAT NULL,
    [ROLLS_CURRENT] FLOAT NULL,
    [MILL_CURENT] FLOAT NULL,
    [HFS_SPEED] FLOAT NULL,
    [VFS_SPEED] FLOAT NULL,
    [IFS_SPEED] FLOAT NULL,
    [SB_SPEED] FLOAT NULL,
    [ROLLS_SPEED] FLOAT NULL,
    [MILL_SPEED] FLOAT NULL,
    [ROLLS_PRESSURE] FLOAT NULL,
    [ROLLS_FORCE] FLOAT NULL,
    [ROLLS_GAP] FLOAT NULL,
    [WATER_INLET] FLOAT NULL,
    [WATER_OUTLET] FLOAT NULL,
    [VACUUM_DE_AERATION] FLOAT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NULL,
    [CreatedBy] NVARCHAR(64) NULL,
    CONSTRAINT [PK_DataLog] PRIMARY KEY ([Id])
    );
END;
GO
IF OBJECT_ID(N'[dbo].[DataLog]', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[DataLog]') AND name = N'WATER_INLET')
        ALTER TABLE [dbo].[DataLog] ADD [WATER_INLET] FLOAT NULL;
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[DataLog]') AND name = N'WATER_OUTLET')
        ALTER TABLE [dbo].[DataLog] ADD [WATER_OUTLET] FLOAT NULL;
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[DataLog]') AND name = N'VACUUM_DE_AERATION')
        ALTER TABLE [dbo].[DataLog] ADD [VACUUM_DE_AERATION] FLOAT NULL;
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_DataLog_Batch_Time' AND object_id=OBJECT_ID(N'[dbo].[DataLog]'))
BEGIN
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'[dbo].[DataLog]') AND name=N'Batch_ID')
        CREATE INDEX [IX_DataLog_Batch_Time] ON [dbo].[DataLog] ([Batch_ID], [SampleTimeUtc]);
    ELSE IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'[dbo].[DataLog]') AND name=N'Batch_Name')
        CREATE INDEX [IX_DataLog_Batch_Time] ON [dbo].[DataLog] ([Batch_Name], [SampleTimeUtc]);
    ELSE IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'[dbo].[DataLog]') AND name=N'BatchName')
        CREATE INDEX [IX_DataLog_Batch_Time] ON [dbo].[DataLog] ([BatchName], [SampleTimeUtc]);
END;
GO

IF OBJECT_ID(N'[dbo].[Parameters]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Parameters] (
    [Id] BIGINT NOT NULL IDENTITY(1,1),
    [Machine] NVARCHAR(16) NOT NULL,
    [ParameterId] INT NOT NULL,
    [ParameterName] NVARCHAR(200) NOT NULL,
    [Unit] NVARCHAR(32) NULL,
    [Description] NVARCHAR(400) NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CreatedBy] NVARCHAR(64) NULL,
    CONSTRAINT [PK_Parameters] PRIMARY KEY ([Id])
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_Parameters_Machine_ParameterId' AND object_id=OBJECT_ID(N'[dbo].[Parameters]'))
    CREATE UNIQUE INDEX [IX_Parameters_Machine_ParameterId] ON [dbo].[Parameters] ([Machine], [ParameterId]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_Parameters_Machine_Name' AND object_id=OBJECT_ID(N'[dbo].[Parameters]'))
    CREATE UNIQUE INDEX [IX_Parameters_Machine_Name] ON [dbo].[Parameters] ([Machine], [ParameterName]);
GO

IF OBJECT_ID(N'[dbo].[ParameterMinMax]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[ParameterMinMax] (
    [Id] BIGINT NOT NULL IDENTITY(1,1),
    [Machine] NVARCHAR(16) NOT NULL,
    [Variable] NVARCHAR(200) NOT NULL,
    [SetpointParameterName] NVARCHAR(200) NULL,
    [MinParameterName] NVARCHAR(200) NULL,
    [MaxParameterName] NVARCHAR(200) NULL,
    [Unit] NVARCHAR(32) NULL,
    [MinValue] FLOAT NULL,
    [MaxValue] FLOAT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NOT NULL,
    [CreatedBy] NVARCHAR(64) NULL,
    CONSTRAINT [PK_ParameterMinMax] PRIMARY KEY ([Id])
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_ParameterMinMax_Machine_Variable' AND object_id=OBJECT_ID(N'[dbo].[ParameterMinMax]'))
    CREATE UNIQUE INDEX [IX_ParameterMinMax_Machine_Variable] ON [dbo].[ParameterMinMax] ([Machine], [Variable]);
GO

IF OBJECT_ID(N'[dbo].[EquipmentSettings]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[EquipmentSettings] (
    [Id] BIGINT NOT NULL IDENTITY(1,1),
    [DateAndTime] DATETIMEOFFSET NULL,
    [BatchName] NVARCHAR(128) NOT NULL,
    [Machine] NVARCHAR(16) NULL,
    [ParameterID] INT NOT NULL,
    [Value] NVARCHAR(100) NULL,
    [ValueType] NVARCHAR(20) NOT NULL,
    [CreatedAtUtc] DATETIMEOFFSET NULL,
    [CreatedBy] NVARCHAR(64) NULL,
    CONSTRAINT [PK_EquipmentSettings] PRIMARY KEY ([Id])
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_EquipmentSettings_Batch_Param_Type' AND object_id=OBJECT_ID(N'[dbo].[EquipmentSettings]'))
BEGIN
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'[dbo].[EquipmentSettings]') AND name=N'BatchName')
        CREATE INDEX [IX_EquipmentSettings_Batch_Param_Type] ON [dbo].[EquipmentSettings] ([BatchName], [ParameterId], [ValueType]);
    ELSE IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'[dbo].[EquipmentSettings]') AND name=N'BatchId')
        CREATE INDEX [IX_EquipmentSettings_Batch_Param_Type] ON [dbo].[EquipmentSettings] ([BatchId], [ParameterId], [ValueType]);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_EquipmentSettings_BatchName' AND object_id=OBJECT_ID(N'[dbo].[EquipmentSettings]'))
BEGIN
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'[dbo].[EquipmentSettings]') AND name=N'BatchName')
        CREATE INDEX [IX_EquipmentSettings_BatchName] ON [dbo].[EquipmentSettings] ([BatchName]);
    ELSE IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'[dbo].[EquipmentSettings]') AND name=N'BatchId')
        CREATE INDEX [IX_EquipmentSettings_BatchName] ON [dbo].[EquipmentSettings] ([BatchId]);
END;
GO

