-- ============================================================================
-- Migration: Add_DataSource_To_ReportTemplateChart.sql
-- Description: Adds DataSource column to dbo.ReportTemplateChart for dynamic
--              telemetry source selection (Auto | DataLog | WinCcArchive | Sql).
-- Idempotent & Non-Destructive: Safe to execute on existing databases.
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'[dbo].[ReportTemplateChart]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('dbo.ReportTemplateChart', 'DataSource') IS NULL
    BEGIN
        ALTER TABLE [dbo].[ReportTemplateChart]
            ADD [DataSource] NVARCHAR(32) NOT NULL
            CONSTRAINT DF_ReportTemplateChart_DataSource DEFAULT 'Auto';
        PRINT 'Added column [DataSource] to [dbo].[ReportTemplateChart].';
    END
    ELSE
    BEGIN
        PRINT 'Column [DataSource] already exists on [dbo].[ReportTemplateChart].';
    END
END
ELSE
BEGIN
    PRINT 'Table [dbo].[ReportTemplateChart] does not exist. Nothing to alter.';
END
GO
