-- ============================================================================
-- 11_seed_blender_sample_data.sql
-- Idempotent Sample Data for Both Customer Blender Report Formats:
--   1) ProductionReport (Octagonal Blender - Batch 'TRAIL', 5 cycles)
--   2) IbcBlender       (IBC Blender - Batch '30D0281', 3 stages)
-- Target Database: CCS_Blender
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

-- ============================================================================
-- SAMPLE 1: ProductionReport (Octagonal Blender - WO_74 / 5 Cycle Format)
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Batch_Summary WHERE Machine = N'WO_74_6KL_OB_24_25' AND Batch_ID = N'TRAIL')
BEGIN
    INSERT INTO dbo.Batch_Summary (
        Machine, Recipe_Name, RecipeType, Batch_ID, Batch_Number,
        Product_Name, ProductCode, EquipmentId, EquipmentName,
        PrintIntervalMin, NoOfStages, LotNo,
        B_Start_Sec_Name, B_End_Sec_Name,
        Batch_Start, Batch_End, Batch_Total_Time,
        Checked_By, Approved_By, CreatedAtUtc, CreatedBy
    )
    VALUES (
        N'WO_74_6KL_OB_24_25', N'TRAIL', N'Production', N'TRAIL', N'TRAIL',
        N'TEST-1', N'PRD-001', N'WO_74_6KL_OB_24_25', N'OCTAGONAL BLENDER',
        N'1', 5, N'LOT-2025-001',
        N'admin', N'admin',
        N'2025-02-14 17:46:28', N'2025-02-14 18:03:51', N'00:17:23',
        N'Pending', N'Pending', SYSDATETIMEOFFSET(), N'seed'
    );
    PRINT 'Inserted Batch_Summary sample: TRAIL (ProductionReport)';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Blender_Stages WHERE Machine = N'WO_74_6KL_OB_24_25' AND Batch_ID = N'TRAIL')
BEGIN
    INSERT INTO dbo.Blender_Stages (
        Machine, Batch_ID, LotNo, StageNumber, StageName,
        SetSpeed, ActualSpeed, SetTime, ActualTime, SetTimeMin, ActualTimeMin,
        SortOrder, CreatedBy
    )
    VALUES
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'1', N'PRE LUBRICATION',   3, 3, N'00:02:00', N'00:02:00', 2, 2, 1, N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'2', N'LUBRICATION',       4, 4, N'00:02:00', N'00:02:00', 2, 2, 2, N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'3', N'MIXING 2',          6, 6, N'00:02:00', N'00:02:00', 2, 2, 3, N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'4', N'PRE LUBRICATION 3', 7, 7, N'00:02:00', N'00:02:00', 2, 2, 4, N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'5', N'LUBRICATION',       8, 8, N'00:02:00', N'00:02:00', 2, 2, 5, N'seed');
    PRINT 'Inserted 5 Blender_Stages rows for TRAIL';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.DataLog_Blender WHERE Machine = N'WO_74_6KL_OB_24_25' AND Batch_ID = N'TRAIL')
BEGIN
    INSERT INTO dbo.DataLog_Blender (
        Machine, Batch_ID, LotNo, Batch_Name, Date_DT, Time_TM, SampleTimeUtc,
        ActualRpm, ActualTimeMin, StageName, EventDescription, CreatedBy
    )
    VALUES
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'TRAIL', N'14-02-2025', N'17:46:32', '2025-02-14T12:16:32+00:00', 0, 0, N'Pre Lubrication', N'Process Started',   N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'TRAIL', N'14-02-2025', N'17:46:47', '2025-02-14T12:16:47+00:00', 0, 0, N'Pre Lubrication', N'CYCLE PAUSED',      N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'TRAIL', N'14-02-2025', N'17:47:24', '2025-02-14T12:17:24+00:00', 0, 0, N'Pre Lubrication', N'Process Continued', N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'TRAIL', N'14-02-2025', N'17:48:24', '2025-02-14T12:18:24+00:00', 3, 1, N'Pre Lubrication', N'Process Running',   N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'TRAIL', N'14-02-2025', N'17:49:23', '2025-02-14T12:19:23+00:00', 3, 2, N'Pre Lubrication', N'Process Over',      N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'TRAIL', N'14-02-2025', N'17:49:41', '2025-02-14T12:19:41+00:00', 4, 0, N'Lubrication',     N'Process Started',   N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'TRAIL', N'14-02-2025', N'17:52:26', '2025-02-14T12:22:26+00:00', 4, 2, N'Lubrication',     N'Process Over',      N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'TRAIL', N'14-02-2025', N'17:53:17', '2025-02-14T12:23:17+00:00', 6, 0, N'Mixing 2',        N'Process Started',   N'seed'),
        (N'WO_74_6KL_OB_24_25', N'TRAIL', N'LOT-2025-001', N'TRAIL', N'14-02-2025', N'17:56:21', '2025-02-14T12:26:21+00:00', 6, 2, N'Mixing 2',        N'Process Over',      N'seed');
    PRINT 'Inserted 9 DataLog_Blender rows for TRAIL';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.AlarmHistory WHERE Machine = N'WO_74_6KL_OB_24_25' AND CreatedBy = N'seed')
BEGIN
    INSERT INTO dbo.AlarmHistory (
        Machine, TagName, AlarmClass, Message, State, Priority,
        RaisedUtc, ClearedUtc, AckedBy, AckedUtc, CreatedAtUtc, CreatedBy
    )
    VALUES
        (N'WO_74_6KL_OB_24_25', N'PROXY_POS_ALM',    N'Alarm', N'POSITION PROXY FAILED', 2, 1, '2025-02-14T12:17:17+00:00', '2025-02-14T12:17:21+00:00', N'admin', '2025-02-14T12:17:21+00:00', SYSDATETIMEOFFSET(), N'seed'),
        (N'WO_74_6KL_OB_24_25', N'SAFETY_GUARD_ALM', N'Alarm', N'SAFETY GUARD REMOVED',  2, 1, '2025-02-14T12:18:45+00:00', '2025-02-14T12:18:51+00:00', N'admin', '2025-02-14T12:18:51+00:00', SYSDATETIMEOFFSET(), N'seed'),
        (N'WO_74_6KL_OB_24_25', N'PROCESS_OVER_ALM', N'Event', N'PROCESS OVER',          2, 3, '2025-02-14T12:19:33+00:00', '2025-02-14T12:19:38+00:00', N'admin', '2025-02-14T12:19:38+00:00', SYSDATETIMEOFFSET(), N'seed');
    PRINT 'Inserted 3 AlarmHistory rows for TRAIL';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.AuditHistory WHERE SignatureHash = N'SEED_TRAIL_01')
BEGIN
    INSERT INTO dbo.AuditHistory (
        UserName, Action, Reason, OldValue, NewValue, Comment,
        SignatureHash, TimestampUtc, CreatedAtUtc, CreatedBy
    )
    VALUES
        (N'admin', N'Auto blending start',        N'Change: (1)',                          N'0', N'1', N'TRAIL', N'SEED_TRAIL_01', '2025-02-14T12:16:32+00:00', SYSDATETIMEOFFSET(), N'seed'),
        (N'admin', N'Auto blending stop',         N'Change: (1)',                          N'1', N'0', N'TRAIL', N'SEED_TRAIL_02', '2025-02-14T12:16:47+00:00', SYSDATETIMEOFFSET(), N'seed'),
        (N'admin', N'POSITION PROXY',             N'Change: Old: (1) New: (0)',            N'1', N'0', N'TRAIL', N'SEED_TRAIL_03', '2025-02-14T12:16:49+00:00', SYSDATETIMEOFFSET(), N'seed'),
        (N'',      N'Position proxy failed alarm', N'POSITION PROXY FAILED',               NULL, NULL, N'TRAIL', N'SEED_TRAIL_04', '2025-02-14T12:17:17+00:00', SYSDATETIMEOFFSET(), N'seed'),
        (N'admin', N'Position proxy failed alarm', N'acknowledged (POSITION PROXY FAILED)', NULL, NULL, N'TRAIL', N'SEED_TRAIL_05', '2025-02-14T12:17:21+00:00', SYSDATETIMEOFFSET(), N'seed');
    PRINT 'Inserted 5 AuditHistory rows for TRAIL';
END
GO

-- ============================================================================
-- SAMPLE 2: IbcBlender (IBC Blender - batch report.pdf Format)
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Batch_Summary WHERE Machine = N'PRE-157' AND Batch_ID = N'30D0281')
BEGIN
    INSERT INTO dbo.Batch_Summary (
        Machine, Recipe_Name, RecipeType, Batch_ID, Batch_Number,
        Product_Name, ProductCode, EquipmentId, EquipmentName,
        PrintIntervalMin, NoOfStages, LotNo,
        B_Start_Sec_Name, B_End_Sec_Name,
        Batch_Start, Batch_End, Batch_Total_Time,
        Checked_By, Approved_By, CreatedAtUtc, CreatedBy
    )
    VALUES (
        N'PRE-157', N'METFORMIN HCL ER TABLETS USP 1000 MG', N'Batch', N'30D0281', N'30D0281',
        N'METFORMIN HCL ER TABLETS USP', N'31000082', N'PRE-157', N'IBC BLENDER',
        N'1', 3, N'NA',
        N'DKG4484', N'DKG4484',
        N'2024-08-10 01:13:40', N'2024-08-10 02:20:27', N'01:06:47',
        N'Pending', N'Pending', SYSDATETIMEOFFSET(), N'seed'
    );
    PRINT 'Inserted Batch_Summary sample: 30D0281 (IbcBlender)';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Blender_Stages WHERE Machine = N'PRE-157' AND Batch_ID = N'30D0281')
BEGIN
    INSERT INTO dbo.Blender_Stages (
        Machine, Batch_ID, LotNo, StageNumber, StageName,
        SetSpeed, ActualSpeed, SetTime, ActualTime, SetTimeMin, ActualTimeMin,
        SortOrder, CreatedBy
    )
    VALUES
        (N'PRE-157', N'30D0281', N'NA', N'1.00', N'Stage 1', 7.00, 7.00, N'00:02:00', N'00:02:00', 2,  2,  1, N'seed'),
        (N'PRE-157', N'30D0281', N'NA', N'2.00', N'Stage 2', 7.00, 7.00, N'00:25:00', N'00:25:00', 25, 25, 2, N'seed'),
        (N'PRE-157', N'30D0281', N'NA', N'3.00', N'Stage 3', 7.00, 7.00, N'00:05:00', N'00:05:00', 5,  5,  3, N'seed');
    PRINT 'Inserted 3 Blender_Stages rows for 30D0281';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.DataLog_Blender WHERE Machine = N'PRE-157' AND Batch_ID = N'30D0281')
BEGIN
    INSERT INTO dbo.DataLog_Blender (
        Machine, Batch_ID, LotNo, Batch_Name, Date_DT, Time_TM, SampleTimeUtc,
        SetBlenderSpeed, ActualRpm, BlendingTime, ActualTimeMin, ProcessStatus, StageName, CreatedBy
    )
    VALUES
        (N'PRE-157', N'30D0281', N'NA', N'30D0281', N'10/08/2024', N'01:13:40', '2024-08-09T19:43:40+00:00', 0.00, 0.00, N'00:00:00', 0.00, N'Clamping',   N'Stage 1', N'seed'),
        (N'PRE-157', N'30D0281', N'NA', N'30D0281', N'10/08/2024', N'01:14:15', '2024-08-09T19:44:15+00:00', 7.00, 7.00, N'00:00:00', 0.00, N'Blending',   N'Stage 1', N'seed'),
        (N'PRE-157', N'30D0281', N'NA', N'30D0281', N'10/08/2024', N'01:14:40', '2024-08-09T19:44:40+00:00', 7.00, 7.00, N'00:00:25', 0.42, N'Blending',   N'Stage 1', N'seed'),
        (N'PRE-157', N'30D0281', N'NA', N'30D0281', N'10/08/2024', N'01:16:17', '2024-08-09T19:46:17+00:00', 0.00, 0.00, N'00:02:00', 2.00, N'Levelling',  N'Stage 1', N'seed'),
        (N'PRE-157', N'30D0281', N'NA', N'30D0281', N'10/08/2024', N'01:17:06', '2024-08-09T19:47:06+00:00', 0.00, 0.00, N'00:02:00', 2.00, N'Unclamping', N'Stage 1', N'seed'),
        (N'PRE-157', N'30D0281', N'NA', N'30D0281', N'10/08/2024', N'01:17:46', '2024-08-09T19:47:46+00:00', 0.00, 0.00, N'00:02:00', 2.00, N'Idle',       N'Stage 1', N'seed');
    PRINT 'Inserted 6 DataLog_Blender rows for 30D0281';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.AlarmHistory WHERE Machine = N'PRE-157' AND CreatedBy = N'seed')
BEGIN
    INSERT INTO dbo.AlarmHistory (
        Machine, TagName, AlarmClass, Message, State, Priority,
        RaisedUtc, ClearedUtc, AckedBy, AckedUtc, CreatedAtUtc, CreatedBy
    )
    VALUES
        (N'PRE-157', N'SAFETY_KEY', N'C',  N'Safety Key Removed', 1, 1, '2024-08-09T19:47:48+00:00', NULL,                        N'Dhammadip', NULL,                        SYSDATETIMEOFFSET(), N'seed'),
        (N'PRE-157', N'SAFETY_KEY', N'G',  N'Safety Key Removed', 2, 1, '2024-08-09T20:06:06+00:00', '2024-08-09T20:24:24+00:00', NULL,         NULL,                        SYSDATETIMEOFFSET(), N'seed'),
        (N'PRE-157', N'SAFETY_KEY', N'QS', N'Safety Key Removed', 4, 1, '2024-08-09T20:06:38+00:00', '2024-08-09T20:25:27+00:00', N'Dhammadip', '2024-08-09T20:06:38+00:00', SYSDATETIMEOFFSET(), N'seed');
    PRINT 'Inserted 3 AlarmHistory rows for 30D0281';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.AuditHistory WHERE SignatureHash = N'SEED_IBC_01')
BEGIN
    INSERT INTO dbo.AuditHistory (
        UserName, Action, Reason, OldValue, NewValue, Comment,
        SignatureHash, TimestampUtc, CreatedAtUtc, CreatedBy
    )
    VALUES
        (N'',        N'User Login', N'Authorizations : Monitoring,Start,Abort,Report Viewer,Audit Trail', N'',  N'DKG4484', N'30D0281', N'SEED_IBC_01', '2024-08-09T19:42:56+00:00', SYSDATETIMEOFFSET(), N'seed'),
        (N'DKG4484', N'Start_Stop', N'Operation_Started',                                               N'0', N'1',       N'30D0281', N'SEED_IBC_02', '2024-08-09T19:43:40+00:00', SYSDATETIMEOFFSET(), N'seed');
    PRINT 'Inserted 2 AuditHistory rows for 30D0281';
END
GO
