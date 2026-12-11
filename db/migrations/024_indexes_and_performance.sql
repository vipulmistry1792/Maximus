-- ============================================================================
-- 024_indexes_and_performance.sql
-- High-Volume Reporting, Energy & Telemetry Performance Indexes
-- Safe & guarded: creates indexes only when target table & columns exist
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Batch_Summary' AND schema_id = SCHEMA_ID('dbo'))
   AND COL_LENGTH('dbo.Batch_Summary', 'Batch_ID') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Batch_Summary_Batch_Lot_Perf' AND object_id = OBJECT_ID('dbo.Batch_Summary'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Batch_Summary_Batch_Lot_Perf
        ON dbo.Batch_Summary (Batch_ID, LotNo, Machine);
END
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'DataLog' AND schema_id = SCHEMA_ID('dbo'))
   AND COL_LENGTH('dbo.DataLog', 'Batch_ID') IS NOT NULL
   AND COL_LENGTH('dbo.DataLog', 'SampleTimeUtc') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_DataLog_Batch_SampleTime_Perf' AND object_id = OBJECT_ID('dbo.DataLog'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_DataLog_Batch_SampleTime_Perf
        ON dbo.DataLog (Batch_ID, LotNo, SampleTimeUtc);
END
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'EnergyReadings' AND schema_id = SCHEMA_ID('dbo'))
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_EnergyReadings_Site_Time_Perf' AND object_id = OBJECT_ID('dbo.EnergyReadings'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_EnergyReadings_Site_Time_Perf
        ON dbo.EnergyReadings (SiteConfigurationId, MeterCode, TimestampUtc DESC)
        INCLUDE (KwhCumulative, Kw, PowerFactor);
END
GO

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'AuditHistory' AND schema_id = SCHEMA_ID('dbo'))
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AuditHistory_Time_Perf' AND object_id = OBJECT_ID('dbo.AuditHistory'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_AuditHistory_Time_Perf
        ON dbo.AuditHistory (TimestampUtc DESC)
        INCLUDE (SignatureHash, PreviousHash);
END
GO
