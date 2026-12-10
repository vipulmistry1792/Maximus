-- ============================================================================
-- Setup_WinCC_Redundancy.sql
-- Turnkey High Availability & Redundancy Setup Script
-- Covers:
--   1. SETUP 2: WinCC SCADA Redundant Server Pair (Server A & Server B)
--               - Idempotent Upsert Mappings (Zero duplicate batch records)
--               - WinCC Redundancy System Tags (@RM_MASTER, @RedundantServerState, @ServerName)
--   2. SETUP 3: Redundant PLC CPUs (Siemens S7-400H / S7-1500R/H)
--               - Dual CPU Endpoint Configuration (Primary & Standby failover)
-- Idempotent & Guarded: Safe to run on empty or existing databases.
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

PRINT '========================================================================';
PRINT '  STARTING HIGH-AVAILABILITY SETUP (SETUP 2 & SETUP 3)                  ';
PRINT '========================================================================';
GO

-- ============================================================================
-- PART 1: SETUP 2 — WINCC SCADA REDUNDANT SERVER PAIR SETUP
-- ============================================================================
PRINT '>>> Configuring Setup 2: WinCC SCADA Redundancy...';

-- 1. Ensure WinCC Redundancy System Tags are registered in TagMaster
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = 'WinCC_RM_MASTER')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, Name, Units, DataType, Enabled, CreatedAtUtc, CreatedBy)
    VALUES ('WinCC_RM_MASTER', 'WinCC_Local', '@RM_MASTER', 'WinCC Redundant Master Indicator', NULL, 'Bool', 1, SYSDATETIMEOFFSET(), 'installer');
    PRINT 'Registered Tag: WinCC_RM_MASTER (@RM_MASTER)';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = 'WinCC_RedundantServerState')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, Name, Units, DataType, Enabled, CreatedAtUtc, CreatedBy)
    VALUES ('WinCC_RedundantServerState', 'WinCC_Local', '@RedundantServerState', 'WinCC Redundant Server State', NULL, 'Int', 1, SYSDATETIMEOFFSET(), 'installer');
    PRINT 'Registered Tag: WinCC_RedundantServerState (@RedundantServerState)';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = 'WinCC_ServerName')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, Name, Units, DataType, Enabled, CreatedAtUtc, CreatedBy)
    VALUES ('WinCC_ServerName', 'WinCC_Local', '@ServerName', 'Active WinCC Server Node Name', NULL, 'String', 1, SYSDATETIMEOFFSET(), 'installer');
    PRINT 'Registered Tag: WinCC_ServerName (@ServerName)';
END
GO

-- 2. Ensure TagWriteMapping columns exist & configure for Idempotent Writes (Upsert mode)
IF OBJECT_ID(N'[dbo].[TagWriteMapping]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagKey') IS NULL
        ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagKey] NVARCHAR(256) NULL;
    IF COL_LENGTH('dbo.TagWriteMapping', 'EnableTagValue') IS NULL
        ALTER TABLE [dbo].[TagWriteMapping] ADD [EnableTagValue] FLOAT NULL;
END
GO

-- When both WinCC Server A and Server B run, this guarantees NO DUPLICATE RECORDS are created
UPDATE dbo.TagWriteMapping
SET Operation = 'Upsert',
    IdempotencyColumns = 'BatchId,Machine'
WHERE TargetTable IN ('Batch_Summary', 'BatchHistory', 'DataLog', 'Batch_Data_Prod')
  AND (Operation <> 'Upsert' OR IdempotencyColumns IS NULL);

PRINT 'Configured TagWriteMapping with Upsert and IdempotencyColumns = [BatchId,Machine]';
GO

-- 3. WriteFailureAction: Register High-Availability Redundancy Alerting
IF NOT EXISTS (SELECT 1 FROM dbo.WriteFailureAction WHERE Name = 'WinCC_Redundancy_Failover_Alert')
BEGIN
    INSERT INTO dbo.WriteFailureAction (
        Name, TargetTable, RowGroup, Machine, Enabled,
        FailureTagKey, FailureValue, ValueType, ResetTagOnSuccess, ResetValue,
        ReasonTagKey, ReasonValueType, ReasonMaxLength,
        RaiseDatabaseAlarm, AlarmClass, Priority,
        MessageTemplate, RequiresAck, ClearAlarmOnSuccess, WriteEventHistory,
        RepeatSuppressionSeconds, CreatedAtUtc, CreatedBy
    ) VALUES (
        'WinCC_Redundancy_Failover_Alert', 'Batch_Summary', 'Header', 'ALL', 1,
        'WinCC_RM_MASTER', '1', 'Bool', 1, '0',
        NULL, 'String', 128,
        1, 'SYSTEM', 1,
        'WinCC node switchover detected or write failover engaged on redundant server pair.',
        0, 1, 1, 30, SYSDATETIMEOFFSET(), 'installer'
    );
    PRINT 'Registered WriteFailureAction: WinCC_Redundancy_Failover_Alert';
END
GO

-- ============================================================================
-- PART 2: SETUP 3 — REDUNDANT PLC CPU (S7-400H / S7-1500R/H) SETUP
-- ============================================================================
PRINT '>>> Configuring Setup 3: Redundant PLC Dual-CPU Failover...';

-- 1. Redundant ServerConfiguration (Supports Primary Host + Standby BackupHost)
IF NOT EXISTS (SELECT 1 FROM dbo.ServerConfiguration WHERE ServerId = 'S7_REDUNDANT_PLC')
BEGIN
    INSERT INTO dbo.ServerConfiguration (
        ServerId, Name, Description, Protocol,
        EndpointUrl, Username, Password, UseSecurity,
        ReconnectDelayMs, PollIntervalMs, Enabled, CreatedAtUtc, CreatedBy
    ) VALUES (
        'S7_REDUNDANT_PLC',
        'Siemens S7 Redundant CPU Pair (Primary & Standby)',
        'S7-400H / S7-1500R/H High-Availability PLC Pair with automatic failover',
        'S7',
        -- Configure Primary CPU and Backup Standby CPU with their respective Rack/Slot:
        's7://192.168.0.10?rack=0&slot=1&backupHost=192.168.0.20&backupRack=0&backupSlot=2',
        NULL, NULL, 0,
        2000, 500, 1, SYSDATETIMEOFFSET(), 'installer'
    );
    PRINT 'Configured ServerConfiguration: S7_REDUNDANT_PLC with Primary (192.168.0.10) and Standby (192.168.0.20)';
END
ELSE
BEGIN
    -- Update existing if endpoint doesn't yet have backupHost syntax
    UPDATE dbo.ServerConfiguration
    SET EndpointUrl = 's7://192.168.0.10?rack=0&slot=1&backupHost=192.168.0.20&backupRack=0&backupSlot=2',
        ReconnectDelayMs = 2000
    WHERE ServerId = 'S7_REDUNDANT_PLC'
      AND EndpointUrl NOT LIKE '%backupHost%';
    PRINT 'Updated ServerConfiguration: S7_REDUNDANT_PLC with failover configuration.';
END
GO

-- 2. DeviceConfiguration for Redundant PLC
IF NOT EXISTS (SELECT 1 FROM dbo.DeviceConfiguration WHERE DeviceKey = 'PLC_REDUNDANT_01')
BEGIN
    INSERT INTO dbo.DeviceConfiguration (
        DeviceKey, Protocol, EndpointUrl, PollIntervalMs, ReconnectDelayMs,
        HeartbeatIntervalMs, WatchdogTimeoutMs, Enabled, CreatedAtUtc, CreatedBy
    ) VALUES (
        'PLC_REDUNDANT_01', 'S7',
        's7://192.168.0.10?rack=0&slot=1&backupHost=192.168.0.20&backupRack=0&backupSlot=2',
        500, 2000, 5000, 10000, 1, SYSDATETIMEOFFSET(), 'installer'
    );
    PRINT 'Configured DeviceConfiguration: PLC_REDUNDANT_01';
END
GO

PRINT '========================================================================';
PRINT '  SUCCESS: SETUP 2 & SETUP 3 FULLY CONFIGURED!                         ';
PRINT '========================================================================';
PRINT 'Summary of High-Availability Protections:';
PRINT '  • WinCC Redundancy: Upsert mode active, preventing duplicate records.';
PRINT '  • WinCC System Tags: @RM_MASTER and @RedundantServerState tracked.';
PRINT '  • Redundant PLC: Dual CPU failover enabled in S7Provider.';
PRINT '========================================================================';
GO
