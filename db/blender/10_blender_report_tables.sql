-- ============================================================================
-- 10_blender_report_tables.sql
-- Blender Batch & Process Report Schema (IbcBlender + ProductionReport)
-- Idempotent & Guarded for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

-- 1. Extend or create dbo.Batch_Summary with Blender report header fields
IF OBJECT_ID(N'[dbo].[Batch_Summary]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Batch_Summary] (
        [Id]                BIGINT IDENTITY(1,1) NOT NULL,
        [Machine]           NVARCHAR(32)   NOT NULL,
        [Recipe_Name]       NVARCHAR(100)  NULL,
        [Receipe_Name]      NVARCHAR(100)  NULL,
        [RecipeType]        NVARCHAR(32)   NULL,
        [Batch_ID]          NVARCHAR(50)   NOT NULL,
        [Batch_Number]      NVARCHAR(50)   NULL,
        [Product_Name]      NVARCHAR(100)  NULL,
        [ProductCode]       NVARCHAR(50)   NULL,
        [EquipmentId]       NVARCHAR(64)   NULL,
        [EquipmentName]     NVARCHAR(100)  NULL,
        [PrintIntervalMin]  NVARCHAR(16)   NULL,
        [NoOfStages]        INT            NULL,
        [B_Start_Sec_Name]  NVARCHAR(64)   NULL,
        [B_End_Sec_Name]    NVARCHAR(64)   NULL,
        [Batch_Start]       NVARCHAR(70)   NULL,
        [Batch_End]         NVARCHAR(70)   NULL,
        [Batch_Total_Time]  NVARCHAR(50)   NULL,
        [BMR_No]            NVARCHAR(50)   NULL,
        [Area]              NVARCHAR(50)   NULL,
        [Batch_Size]        NVARCHAR(50)   NULL,
        [LotNo]             NVARCHAR(70)   NULL,
        [Checked_By]        NVARCHAR(70)   NULL,
        [Approved_By]       NVARCHAR(70)   NULL,
        [Checked_By_Date]   NVARCHAR(70)   NULL,
        [Approved_By_Date]  NVARCHAR(70)   NULL,
        [Fingerprint]       NVARCHAR(64)   NULL,
        [CreatedAtUtc]      DATETIMEOFFSET NULL CONSTRAINT [DF_Batch_Summary_CreatedAtUtc] DEFAULT SYSDATETIMEOFFSET(),
        [CreatedBy]         NVARCHAR(64)   NULL,
        CONSTRAINT [PK_Batch_Summary] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[Batch_Summary]';
END
ELSE
BEGIN
    IF EXISTS (
        SELECT 1 FROM sys.columns
        WHERE object_id = OBJECT_ID(N'[dbo].[Batch_Summary]') AND name = N'Machine' AND max_length < 128
    )
    BEGIN
        IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Batch_Summary_Machine_BatchId' AND object_id = OBJECT_ID(N'[dbo].[Batch_Summary]'))
            DROP INDEX [IX_Batch_Summary_Machine_BatchId] ON [dbo].[Batch_Summary];
        ALTER TABLE [dbo].[Batch_Summary] ALTER COLUMN [Machine] NVARCHAR(64) NOT NULL;
    END
    IF COL_LENGTH('dbo.Batch_Summary', 'Recipe_Name') IS NULL
        ALTER TABLE [dbo].[Batch_Summary] ADD [Recipe_Name] NVARCHAR(100) NULL;
    IF COL_LENGTH('dbo.Batch_Summary', 'RecipeType') IS NULL
        ALTER TABLE [dbo].[Batch_Summary] ADD [RecipeType] NVARCHAR(32) NULL;
    IF COL_LENGTH('dbo.Batch_Summary', 'ProductCode') IS NULL
        ALTER TABLE [dbo].[Batch_Summary] ADD [ProductCode] NVARCHAR(50) NULL;
    IF COL_LENGTH('dbo.Batch_Summary', 'EquipmentId') IS NULL
        ALTER TABLE [dbo].[Batch_Summary] ADD [EquipmentId] NVARCHAR(64) NULL;
    IF COL_LENGTH('dbo.Batch_Summary', 'EquipmentName') IS NULL
        ALTER TABLE [dbo].[Batch_Summary] ADD [EquipmentName] NVARCHAR(100) NULL;
    IF COL_LENGTH('dbo.Batch_Summary', 'PrintIntervalMin') IS NULL
        ALTER TABLE [dbo].[Batch_Summary] ADD [PrintIntervalMin] NVARCHAR(16) NULL;
    IF COL_LENGTH('dbo.Batch_Summary', 'NoOfStages') IS NULL
        ALTER TABLE [dbo].[Batch_Summary] ADD [NoOfStages] INT NULL;
    PRINT 'Verified/extended [dbo].[Batch_Summary] with Blender report columns';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Batch_Summary_Machine_BatchId' AND object_id = OBJECT_ID(N'[dbo].[Batch_Summary]'))
    CREATE UNIQUE INDEX [IX_Batch_Summary_Machine_BatchId] ON [dbo].[Batch_Summary] ([Machine], [Batch_ID]);
GO

-- 2. dbo.Blender_Stages (Recipe Details / Parameter Details for IbcBlender & ProductionReport)
IF OBJECT_ID(N'[dbo].[Blender_Stages]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Blender_Stages] (
        [Id]             BIGINT IDENTITY(1,1) NOT NULL,
        [Machine]        NVARCHAR(32)   NOT NULL,
        [Batch_ID]       NVARCHAR(50)   NOT NULL,
        [LotNo]          NVARCHAR(70)   NULL,
        [StageNumber]    NVARCHAR(16)   NOT NULL,
        [StageName]      NVARCHAR(100)  NULL,
        [SetSpeed]       FLOAT          NULL,
        [ActualSpeed]    FLOAT          NULL,
        [SetTime]        NVARCHAR(20)   NULL,
        [ActualTime]     NVARCHAR(20)   NULL,
        [SetTimeMin]     FLOAT          NULL,
        [ActualTimeMin]  FLOAT          NULL,
        [SortOrder]      INT            NOT NULL CONSTRAINT [DF_Blender_Stages_SortOrder] DEFAULT (0),
        [CreatedAtUtc]   DATETIMEOFFSET NOT NULL CONSTRAINT [DF_Blender_Stages_CreatedAtUtc] DEFAULT SYSDATETIMEOFFSET(),
        [CreatedBy]      NVARCHAR(64)   NULL,
        CONSTRAINT [PK_Blender_Stages] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[Blender_Stages]';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Blender_Stages_Batch' AND object_id = OBJECT_ID(N'[dbo].[Blender_Stages]'))
    CREATE INDEX [IX_Blender_Stages_Batch] ON [dbo].[Blender_Stages] ([Machine], [Batch_ID], [LotNo], [SortOrder]);
GO

-- 3. dbo.DataLog_Blender (Process DataLog / Process Detail for IbcBlender & ProductionReport)
IF OBJECT_ID(N'[dbo].[DataLog_Blender]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DataLog_Blender] (
        [Id]                BIGINT IDENTITY(1,1) NOT NULL,
        [Machine]           NVARCHAR(32)   NOT NULL,
        [Batch_ID]          NVARCHAR(50)   NOT NULL,
        [LotNo]             NVARCHAR(70)   NULL,
        [Batch_Name]        NVARCHAR(50)   NULL,
        [Date_DT]           NVARCHAR(20)   NULL,
        [Time_TM]           NVARCHAR(20)   NULL,
        [SampleTimeUtc]     DATETIMEOFFSET NOT NULL,
        [SetBlenderSpeed]   FLOAT          NULL,
        [ActualRpm]         FLOAT          NULL,
        [BlendingTime]      NVARCHAR(20)   NULL,
        [ActualTimeMin]     FLOAT          NULL,
        [ProcessStatus]     NVARCHAR(50)   NULL,
        [StageName]         NVARCHAR(100)  NULL,
        [EventDescription]  NVARCHAR(256)  NULL,
        [CreatedAtUtc]      DATETIMEOFFSET NOT NULL CONSTRAINT [DF_DataLog_Blender_CreatedAtUtc] DEFAULT SYSDATETIMEOFFSET(),
        [CreatedBy]         NVARCHAR(64)   NULL,
        CONSTRAINT [PK_DataLog_Blender] PRIMARY KEY ([Id])
    );
    PRINT 'Created table [dbo].[DataLog_Blender]';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DataLog_Blender_Batch_Time' AND object_id = OBJECT_ID(N'[dbo].[DataLog_Blender]'))
    CREATE INDEX [IX_DataLog_Blender_Batch_Time] ON [dbo].[DataLog_Blender] ([Batch_ID], [LotNo], [SampleTimeUtc]);
GO

-- 4. Ensure EquipmentSettings supports BatchId/LotNo join columns if present
IF OBJECT_ID(N'[dbo].[EquipmentSettings]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('dbo.EquipmentSettings', 'BatchId') IS NULL
        ALTER TABLE [dbo].[EquipmentSettings] ADD [BatchId] NVARCHAR(128) NULL;
    IF COL_LENGTH('dbo.EquipmentSettings', 'LotNo') IS NULL
        ALTER TABLE [dbo].[EquipmentSettings] ADD [LotNo] NVARCHAR(70) NULL;
END
GO
