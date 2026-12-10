-- ============================================================================
-- Migration: Add_TriggerEdgeMode_To_TagWriteMapping.sql
-- Description: Adds TriggerEdgeMode column to dbo.TagWriteMapping to support
--              Rising (0 -> 1), Falling (1 -> 0), RisingAndFalling (0 <-> 1),
--              and AnyChange trigger modes.
-- Idempotent & Non-Destructive: Safe to execute multiple times.
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'[dbo].[TagWriteMapping]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('dbo.TagWriteMapping', 'TriggerEdgeMode') IS NULL
    BEGIN
        ALTER TABLE [dbo].[TagWriteMapping]
            ADD [TriggerEdgeMode] NVARCHAR(24) NOT NULL
            CONSTRAINT [DF_TagWriteMapping_TriggerEdgeMode] DEFAULT 'Rising';
        PRINT 'Added column [TriggerEdgeMode] to [dbo].[TagWriteMapping].';
    END
    ELSE
    BEGIN
        PRINT 'Column [TriggerEdgeMode] already exists on [dbo].[TagWriteMapping].';
    END
END
ELSE
BEGIN
    PRINT 'Table [dbo].[TagWriteMapping] does not exist. Nothing to alter.';
END
GO
