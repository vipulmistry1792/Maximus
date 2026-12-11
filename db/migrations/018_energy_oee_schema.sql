-- ============================================================================
-- 018_energy_oee_schema.sql
-- Energy Readings, OEE Production Runs & Versioned KPI Formula Definitions
-- Guarded & idempotent for SQL Server
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Central Normalized EnergyReadings (complements per-meter tables)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'EnergyReadings' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.EnergyReadings (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_EnergyReadings PRIMARY KEY,
        MeterCode NVARCHAR(64) NOT NULL,
        TimestampUtc DATETIMEOFFSET NOT NULL,
        KwhCumulative FLOAT NOT NULL,
        Kw FLOAT NOT NULL,
        Kva FLOAT NULL,
        PowerFactor FLOAT NOT NULL CONSTRAINT DF_EnergyReadings_PF DEFAULT 1.0,
        VoltageAvg FLOAT NULL,
        CurrentAvg FLOAT NULL,
        SiteConfigurationId BIGINT NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_EnergyReadings_Created DEFAULT SYSDATETIMEOFFSET()
    );

    CREATE NONCLUSTERED INDEX IX_EnergyReadings_Meter_Time
        ON dbo.EnergyReadings (MeterCode, TimestampUtc DESC);
    PRINT 'Created table dbo.EnergyReadings';
END
GO

-- 2. OEE Production Runs & Downtime Tracking
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'OeeProductionRun' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.OeeProductionRun (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OeeProductionRun PRIMARY KEY,
        EquipmentCode NVARCHAR(64) NOT NULL,
        BatchId NVARCHAR(128) NULL,
        ShiftCode NVARCHAR(16) NULL,
        RunStartUtc DATETIMEOFFSET NOT NULL,
        RunEndUtc DATETIMEOFFSET NOT NULL,
        PlannedProductionMinutes FLOAT NOT NULL,
        DowntimeMinutes FLOAT NOT NULL CONSTRAINT DF_OeeProductionRun_Down DEFAULT 0,
        IdealCycleTimeSeconds FLOAT NOT NULL,
        TotalCount BIGINT NOT NULL,
        GoodCount BIGINT NOT NULL,
        RejectCount BIGINT NOT NULL CONSTRAINT DF_OeeProductionRun_Rej DEFAULT 0,
        DowntimeReason NVARCHAR(256) NULL,
        SiteConfigurationId BIGINT NULL,
        CreatedAtUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_OeeProductionRun_Created DEFAULT SYSDATETIMEOFFSET()
    );

    CREATE NONCLUSTERED INDEX IX_OeeProductionRun_Equip_Time
        ON dbo.OeeProductionRun (EquipmentCode, RunStartUtc DESC);
    PRINT 'Created table dbo.OeeProductionRun';
END
GO

-- 3. Versioned KPI Formula Definitions (GAMP 5 Traceability)
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'KpiFormulaRevision' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE dbo.KpiFormulaRevision (
        Id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_KpiFormulaRevision PRIMARY KEY,
        KpiKey NVARCHAR(64) NOT NULL,           -- OEE | AVAILABILITY | PERFORMANCE | QUALITY | BATCH_ENERGY_KWH_KG
        Revision INT NOT NULL CONSTRAINT DF_KpiFormulaRevision_Rev DEFAULT 1,
        FormulaExpression NVARCHAR(512) NOT NULL,
        Description NVARCHAR(512) NULL,
        TargetValue FLOAT NULL,
        WarningThreshold FLOAT NULL,
        EffectiveFromUtc DATETIMEOFFSET NOT NULL CONSTRAINT DF_KpiFormulaRevision_Eff DEFAULT SYSDATETIMEOFFSET(),
        IsActive BIT NOT NULL CONSTRAINT DF_KpiFormulaRevision_Active DEFAULT 1,
        CreatedBy NVARCHAR(128) NULL
    );

    CREATE UNIQUE NONCLUSTERED INDEX UQ_KpiFormulaRevision_Key_Rev
        ON dbo.KpiFormulaRevision (KpiKey, Revision);
    PRINT 'Created table dbo.KpiFormulaRevision';
END
GO
