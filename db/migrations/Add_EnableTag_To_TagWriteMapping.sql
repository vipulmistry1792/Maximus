-- ============================================================================
-- Migration: Add_EnableTag_To_TagWriteMapping.sql
-- Description: Adds EnableTagKey and EnableTagValue columns to dbo.TagWriteMapping
--              for gating interval-based mapping writes by equipment state.
-- Idempotent & Non-Destructive: Safe to execute multiple times on any database.
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'[dbo].[TagWriteMapping]', N'U') IS NOT NULL
BEGIN
    -- 1. EnableTagKey: Tag whose value gates execution (e.g. CCS720_S7.Current_state)
    IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagKey') IS NULL
    BEGIN
        ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagKey] NVARCHAR(256) NULL;
        PRINT 'Added column [EnableTagKey] to [dbo].[TagWriteMapping].';
    END
    ELSE
    BEGIN
        PRINT 'Column [EnableTagKey] already exists on [dbo].[TagWriteMapping].';
    END

    -- 2. EnableTagValue: Numeric state value required to enable writing (e.g. 2 for Running)
    IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagValue') IS NULL
    BEGIN
        ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagValue] FLOAT NULL;
        PRINT 'Added column [EnableTagValue] to [dbo].[TagWriteMapping].';
    END
    ELSE
    BEGIN
        PRINT 'Column [EnableTagValue] already exists on [dbo].[TagWriteMapping].';
    END
END
ELSE
BEGIN
    PRINT 'Table [dbo].[TagWriteMapping] does not exist. Nothing to alter.';
END
GO
