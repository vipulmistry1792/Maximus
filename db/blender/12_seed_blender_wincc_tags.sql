/* ============================================================================
   Idempotent Blender SCADA Connection & Tags Seed
   Generated from WinCC Explorer Export (BLENDER SCADA TAGExport.txt / 26094blender scada tagExport.xlsx)
   Connection: Blender (S7 -> s7://192.168.0.1?rack=0&slot=1) | 361 Valid S7 PLC Tags
   ============================================================================ */
SET XACT_ABORT ON;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.ServerConfiguration WHERE ServerId = N'Blender')
BEGIN
    INSERT INTO dbo.ServerConfiguration (ServerId, [Name], [Description], Protocol, EndpointUrl, UseSecurity, ReconnectDelayMs, PollIntervalMs, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender', N'Blender', N'Imported from WinCC Explorer Export (SIMATIC S7-1200, S7-1500 Channel / OMS+)', N'S7', N's7://192.168.0.1?rack=0&slot=1', 0, 5000, 1000, 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.DeviceMaster WHERE DeviceKey = N'Blender')
BEGIN
    INSERT INTO dbo.DeviceMaster (DeviceKey, [Name], [Description], ServerId, [Enabled], [Status], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender', N'Blender', N'WinCC Blender PLC Device', N'Blender', 1, N'Unknown', SYSUTCDATETIME(), N'wincc_export_seed');
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'1.Blender_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'1.Blender_MM', N'Blender', N'DB51.DBD0', N'1.Blender_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'1.Blender_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'1.Blender_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'1.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'1.Blender_RPM', N'Blender', N'DB51.DBD0', N'1.Blender_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'1.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'1.Blender_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'1.Blender_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'1.Blender_SS', N'Blender', N'DB51.DBD0', N'1.Blender_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'1.Blender_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'1.Blender_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'1.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'1.Intensifier_MM', N'Blender', N'DB51.DBD0', N'1.Intensifier_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'1.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'1.Intensifier_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'1.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'1.Intensifier_OnDelay', N'Blender', N'DB51.DBD0', N'1.Intensifier_OnDelay', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'1.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'1.Intensifier_OnDelay', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'1.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'1.Intensifier_RPM', N'Blender', N'DB51.DBD0', N'1.Intensifier_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'1.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'1.Intensifier_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'1.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'1.Intensifier_SS', N'Blender', N'DB51.DBD0', N'1.Intensifier_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'1.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'1.Intensifier_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'1.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'1.IntensifierY/N', N'Blender', N'DB51.DBD0', N'1.IntensifierY/N', NULL, N'Long', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'1.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'1.IntensifierY/N', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'1.NumOfStages')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'1.NumOfStages', N'Blender', N'DB51.DBW0', N'1.NumOfStages', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'1.NumOfStages')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'1.NumOfStages', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'2.Blender_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'2.Blender_MM', N'Blender', N'DB52.DBD0', N'2.Blender_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'2.Blender_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'2.Blender_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'2.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'2.Blender_RPM', N'Blender', N'DB52.DBD0', N'2.Blender_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'2.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'2.Blender_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'2.Blender_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'2.Blender_SS', N'Blender', N'DB52.DBD0', N'2.Blender_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'2.Blender_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'2.Blender_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'2.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'2.Intensifier_MM', N'Blender', N'DB52.DBD0', N'2.Intensifier_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'2.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'2.Intensifier_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'2.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'2.Intensifier_OnDelay', N'Blender', N'DB52.DBD0', N'2.Intensifier_OnDelay', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'2.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'2.Intensifier_OnDelay', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'2.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'2.Intensifier_RPM', N'Blender', N'DB52.DBD0', N'2.Intensifier_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'2.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'2.Intensifier_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'2.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'2.Intensifier_SS', N'Blender', N'DB52.DBD0', N'2.Intensifier_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'2.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'2.Intensifier_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'2.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'2.IntensifierY/N', N'Blender', N'DB52.DBD0', N'2.IntensifierY/N', NULL, N'Long', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'2.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'2.IntensifierY/N', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'2.NumOfStages')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'2.NumOfStages', N'Blender', N'DB52.DBW0', N'2.NumOfStages', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'2.NumOfStages')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'2.NumOfStages', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3.Blender_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3.Blender_MM', N'Blender', N'DB53.DBD0', N'3.Blender_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3.Blender_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3.Blender_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3.Blender_RPM', N'Blender', N'DB53.DBD0', N'3.Blender_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3.Blender_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3.Blender_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3.Blender_SS', N'Blender', N'DB53.DBD0', N'3.Blender_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3.Blender_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3.Blender_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3.Intensifier_MM', N'Blender', N'DB53.DBD0', N'3.Intensifier_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3.Intensifier_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3.Intensifier_OnDelay', N'Blender', N'DB53.DBD0', N'3.Intensifier_OnDelay', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3.Intensifier_OnDelay', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3.Intensifier_RPM', N'Blender', N'DB53.DBD0', N'3.Intensifier_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3.Intensifier_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3.Intensifier_SS', N'Blender', N'DB53.DBD0', N'3.Intensifier_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3.Intensifier_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3.IntensifierY/N', N'Blender', N'DB53.DBD0', N'3.IntensifierY/N', NULL, N'Long', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3.IntensifierY/N', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3.NumOfStages')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3.NumOfStages', N'Blender', N'DB53.DBW0', N'3.NumOfStages', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3.NumOfStages')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3.NumOfStages', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3_Phase_Detection.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3_Phase_Detection.Effective_IP', N'Blender', N'DB41.DBX7.0', N'3_Phase_Detection.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3_Phase_Detection.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3_Phase_Detection.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3_Phase_Detection.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3_Phase_Detection.Simulation_Enable', N'Blender', N'DB41.DBX7.2', N'3_Phase_Detection.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3_Phase_Detection.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3_Phase_Detection.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'3_Phase_Detection.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'3_Phase_Detection.Simulation_Value', N'Blender', N'DB41.DBX7.1', N'3_Phase_Detection.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'3_Phase_Detection.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'3_Phase_Detection.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'4.Blender_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'4.Blender_MM', N'Blender', N'DB54.DBD0', N'4.Blender_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'4.Blender_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'4.Blender_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'4.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'4.Blender_RPM', N'Blender', N'DB54.DBD0', N'4.Blender_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'4.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'4.Blender_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'4.Blender_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'4.Blender_SS', N'Blender', N'DB54.DBD0', N'4.Blender_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'4.Blender_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'4.Blender_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'4.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'4.Intensifier_MM', N'Blender', N'DB54.DBD0', N'4.Intensifier_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'4.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'4.Intensifier_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'4.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'4.Intensifier_OnDelay', N'Blender', N'DB54.DBD0', N'4.Intensifier_OnDelay', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'4.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'4.Intensifier_OnDelay', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'4.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'4.Intensifier_RPM', N'Blender', N'DB54.DBD0', N'4.Intensifier_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'4.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'4.Intensifier_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'4.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'4.Intensifier_SS', N'Blender', N'DB54.DBD0', N'4.Intensifier_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'4.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'4.Intensifier_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'4.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'4.IntensifierY/N', N'Blender', N'DB54.DBD0', N'4.IntensifierY/N', NULL, N'Long', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'4.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'4.IntensifierY/N', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'4.NumOfStages')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'4.NumOfStages', N'Blender', N'DB54.DBW0', N'4.NumOfStages', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'4.NumOfStages')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'4.NumOfStages', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'5.Blender_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'5.Blender_MM', N'Blender', N'DB55.DBD0', N'5.Blender_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'5.Blender_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'5.Blender_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'5.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'5.Blender_RPM', N'Blender', N'DB55.DBD0', N'5.Blender_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'5.Blender_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'5.Blender_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'5.Blender_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'5.Blender_SS', N'Blender', N'DB55.DBD0', N'5.Blender_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'5.Blender_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'5.Blender_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'5.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'5.Intensifier_MM', N'Blender', N'DB55.DBD0', N'5.Intensifier_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'5.Intensifier_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'5.Intensifier_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'5.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'5.Intensifier_OnDelay', N'Blender', N'DB55.DBD0', N'5.Intensifier_OnDelay', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'5.Intensifier_OnDelay')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'5.Intensifier_OnDelay', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'5.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'5.Intensifier_RPM', N'Blender', N'DB55.DBD0', N'5.Intensifier_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'5.Intensifier_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'5.Intensifier_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'5.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'5.Intensifier_SS', N'Blender', N'DB55.DBD0', N'5.Intensifier_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'5.Intensifier_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'5.Intensifier_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'5.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'5.IntensifierY/N', N'Blender', N'DB55.DBD0', N'5.IntensifierY/N', NULL, N'Long', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'5.IntensifierY/N')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'5.IntensifierY/N', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'5.NumOfStages')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'5.NumOfStages', N'Blender', N'DB55.DBW0', N'5.NumOfStages', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'5.NumOfStages')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'5.NumOfStages', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'101K3_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'101K3_Contactor_Healthy', N'Blender', N'DB72.DBX34.0', N'101K3_Contactor_Healthy', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'101K3_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'101K3_Contactor_Healthy', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'101K4_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'101K4_Contactor_Healthy', N'Blender', N'DB72.DBX34.1', N'101K4_Contactor_Healthy', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'101K4_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'101K4_Contactor_Healthy', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'101K5_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'101K5_Contactor_Healthy', N'Blender', N'DB72.DBX34.3', N'101K5_Contactor_Healthy', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'101K5_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'101K5_Contactor_Healthy', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'150K1_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'150K1_Contactor_Healthy', N'Blender', N'DB72.DBX34.4', N'150K1_Contactor_Healthy', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'150K1_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'150K1_Contactor_Healthy', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'150K4_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'150K4_Contactor_Healthy', N'Blender', N'DB72.DBX34.2', N'150K4_Contactor_Healthy', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'150K4_Contactor_Healthy')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'150K4_Contactor_Healthy', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Air_Supply_to_Cage_OFF.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_OFF.Effective_OP', N'Blender', N'DB2.DBX4.0', N'Air_Supply_to_Cage_OFF.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Air_Supply_to_Cage_OFF.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_OFF.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Air_Supply_to_Cage_OFF.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_OFF.Simulation_Enable', N'Blender', N'DB2.DBX4.2', N'Air_Supply_to_Cage_OFF.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Air_Supply_to_Cage_OFF.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_OFF.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Air_Supply_to_Cage_OFF.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_OFF.Simulation_Value', N'Blender', N'DB2.DBX4.1', N'Air_Supply_to_Cage_OFF.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Air_Supply_to_Cage_OFF.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_OFF.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Air_Supply_to_Cage_ON.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_ON.Effective_OP', N'Blender', N'DB2.DBX3.0', N'Air_Supply_to_Cage_ON.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Air_Supply_to_Cage_ON.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_ON.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Air_Supply_to_Cage_ON.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_ON.Simulation_Enable', N'Blender', N'DB2.DBX3.2', N'Air_Supply_to_Cage_ON.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Air_Supply_to_Cage_ON.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_ON.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Air_Supply_to_Cage_ON.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_ON.Simulation_Value', N'Blender', N'DB2.DBX3.1', N'Air_Supply_to_Cage_ON.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Air_Supply_to_Cage_ON.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Air_Supply_to_Cage_ON.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'AlarmW0')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'AlarmW0', N'Blender', N'DB61.DBW0', N'AlarmW0', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'AlarmW0')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'AlarmW0', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'AlarmW2')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'AlarmW2', N'Blender', N'DB61.DBW2', N'AlarmW2', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'AlarmW2')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'AlarmW2', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'AlarmW4')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'AlarmW4', N'Blender', N'DB61.DBW4', N'AlarmW4', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'AlarmW4')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'AlarmW4', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Cmnds_Abort')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Abort', N'Blender', N'DB80.DBX0.3', N'Batch_Cmnds_Abort', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Cmnds_Abort')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Abort', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Cmnds_End')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_End', N'Blender', N'DB80.DBX1.0', N'Batch_Cmnds_End', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Cmnds_End')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_End', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Cmnds_Hold')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Hold', N'Blender', N'DB80.DBX0.1', N'Batch_Cmnds_Hold', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Cmnds_Hold')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Hold', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Cmnds_Makeup')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Makeup', N'Blender', N'DB80.DBX0.7', N'Batch_Cmnds_Makeup', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Cmnds_Makeup')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Makeup', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Cmnds_Pause')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Pause', N'Blender', N'DB80.DBX0.5', N'Batch_Cmnds_Pause', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Cmnds_Pause')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Pause', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Cmnds_Reset')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Reset', N'Blender', N'DB80.DBX0.4', N'Batch_Cmnds_Reset', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Cmnds_Reset')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Reset', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Cmnds_Restart')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Restart', N'Blender', N'DB80.DBX0.2', N'Batch_Cmnds_Restart', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Cmnds_Restart')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Restart', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Cmnds_Resume')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Resume', N'Blender', N'DB80.DBX0.6', N'Batch_Cmnds_Resume', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Cmnds_Resume')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Resume', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Cmnds_Start')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Start', N'Blender', N'DB80.DBX0.0', N'Batch_Cmnds_Start', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Cmnds_Start')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Cmnds_Start', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Batch_Name')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Name', N'Blender', N'DB90.DBB748', N'Batch_Name', NULL, N'String', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Batch_Name')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Batch_Name', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blender_Brake_fuse.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Brake_fuse.Effective_IP', N'Blender', N'DB41.DBX11.0', N'Blender_Brake_fuse.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blender_Brake_fuse.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Brake_fuse.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blender_Brake_fuse.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Brake_fuse.Simulation_Enable', N'Blender', N'DB41.DBX11.2', N'Blender_Brake_fuse.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blender_Brake_fuse.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Brake_fuse.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blender_Brake_fuse.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Brake_fuse.Simulation_Value', N'Blender', N'DB41.DBX11.1', N'Blender_Brake_fuse.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blender_Brake_fuse.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Brake_fuse.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blender_Inverter_Fuse.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Inverter_Fuse.Effective_IP', N'Blender', N'DB41.DBX4.0', N'Blender_Inverter_Fuse.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blender_Inverter_Fuse.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Inverter_Fuse.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blender_Inverter_Fuse.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Inverter_Fuse.Simulation_Enable', N'Blender', N'DB41.DBX4.2', N'Blender_Inverter_Fuse.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blender_Inverter_Fuse.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Inverter_Fuse.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blender_Inverter_Fuse.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Inverter_Fuse.Simulation_Value', N'Blender', N'DB41.DBX4.1', N'Blender_Inverter_Fuse.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blender_Inverter_Fuse.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_Inverter_Fuse.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blender_MM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_MM', N'Blender', N'DB50.DBD0', N'Blender_MM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blender_MM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_MM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blender_RPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_RPM', N'Blender', N'DB50.DBD6', N'Blender_RPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blender_RPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_RPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blender_SS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_SS', N'Blender', N'DB50.DBD4', N'Blender_SS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blender_SS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blender_SS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blending_Act_Speed')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Act_Speed', N'Blender', N'DB72.DBD26', N'Blending_Act_Speed', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blending_Act_Speed')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Act_Speed', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blending_Time_Min')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Time_Min', N'Blender', N'DB72.DBD10', N'Blending_Time_Min', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blending_Time_Min')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Time_Min', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blending_Time_Min_Rev')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Time_Min_Rev', N'Blender', N'DB201.DBD12', N'Blending_Time_Min_Rev', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blending_Time_Min_Rev')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Time_Min_Rev', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blending_Time_Sec')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Time_Sec', N'Blender', N'DB72.DBD14', N'Blending_Time_Sec', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blending_Time_Sec')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Time_Sec', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Blending_Time_Sec_Rev')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Time_Sec_Rev', N'Blender', N'DB201.DBD16', N'Blending_Time_Sec_Rev', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Blending_Time_Sec_Rev')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Blending_Time_Sec_Rev', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Cabinet_Temperature_High.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Cabinet_Temperature_High.Effective_IP', N'Blender', N'DB41.DBX20.0', N'Cabinet_Temperature_High.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Cabinet_Temperature_High.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Cabinet_Temperature_High.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Cabinet_Temperature_High.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Cabinet_Temperature_High.Simulation_Enable', N'Blender', N'DB41.DBX20.2', N'Cabinet_Temperature_High.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Cabinet_Temperature_High.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Cabinet_Temperature_High.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Cabinet_Temperature_High.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Cabinet_Temperature_High.Simulation_Value', N'Blender', N'DB41.DBX20.1', N'Cabinet_Temperature_High.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Cabinet_Temperature_High.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Cabinet_Temperature_High.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Cage_Vertical_Signal.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Cage_Vertical_Signal.Effective_IP', N'Blender', N'DB41.DBX23.0', N'Cage_Vertical_Signal.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Cage_Vertical_Signal.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Cage_Vertical_Signal.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Cage_Vertical_Signal.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Cage_Vertical_Signal.Simulation_Enable', N'Blender', N'DB41.DBX23.2', N'Cage_Vertical_Signal.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Cage_Vertical_Signal.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Cage_Vertical_Signal.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Cage_Vertical_Signal.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Cage_Vertical_Signal.Simulation_Value', N'Blender', N'DB41.DBX23.1', N'Cage_Vertical_Signal.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Cage_Vertical_Signal.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Cage_Vertical_Signal.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Clamp_IBC.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Clamp_IBC.Effective_OP', N'Blender', N'DB2.DBX6.0', N'Clamp_IBC.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Clamp_IBC.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Clamp_IBC.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Clamp_IBC.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Clamp_IBC.Simulation_Enable', N'Blender', N'DB2.DBX6.2', N'Clamp_IBC.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Clamp_IBC.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Clamp_IBC.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Clamp_IBC.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Clamp_IBC.Simulation_Value', N'Blender', N'DB2.DBX6.1', N'Clamp_IBC.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Clamp_IBC.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Clamp_IBC.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Clamp_IBC_Ind')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Clamp_IBC_Ind', N'Blender', N'MB49', N'Clamp_IBC_Ind', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Clamp_IBC_Ind')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Clamp_IBC_Ind', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'ClampIBC_Manual')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'ClampIBC_Manual', N'Blender', N'DB21.DBX0.4', N'ClampIBC_Manual', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'ClampIBC_Manual')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'ClampIBC_Manual', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Clamping_Pressure_SP1')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Clamping_Pressure_SP1', N'Blender', N'DB30.DBD18', N'Clamping_Pressure_SP1', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Clamping_Pressure_SP1')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Clamping_Pressure_SP1', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Clamping_Pressure_SP2')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Clamping_Pressure_SP2', N'Blender', N'DB30.DBD22', N'Clamping_Pressure_SP2', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Clamping_Pressure_SP2')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Clamping_Pressure_SP2', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Client_Name')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Client_Name', N'Blender', N'DB90.DBB1262', N'Client_Name', NULL, N'String', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Client_Name')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Client_Name', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Cone_Lock_Manual')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Cone_Lock_Manual', N'Blender', N'DB21.DBX1.4', N'Cone_Lock_Manual', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Cone_Lock_Manual')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Cone_Lock_Manual', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Cone_Unlock_Manual')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Cone_Unlock_Manual', N'Blender', N'DB21.DBX1.5', N'Cone_Unlock_Manual', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Cone_Unlock_Manual')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Cone_Unlock_Manual', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'ConeClampManual')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'ConeClampManual', N'Blender', N'DB21.DBX0.2', N'ConeClampManual', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'ConeClampManual')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'ConeClampManual', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'ConeUnclampManual')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'ConeUnclampManual', N'Blender', N'DB21.DBX0.3', N'ConeUnclampManual', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'ConeUnclampManual')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'ConeUnclampManual', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Data_Log_Interval')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Data_Log_Interval', N'Blender', N'DB72.DBD6', N'Data_Log_Interval', NULL, N'Long', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Data_Log_Interval')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Data_Log_Interval', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DataLog_Script')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DataLog_Script', N'Blender', N'DB30.DBX0.2', N'DataLog_Script', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DataLog_Script')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DataLog_Script', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DIB0')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DIB0', N'Blender', N'IB0', N'DIB0', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DIB0')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DIB0', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DIB1')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DIB1', N'Blender', N'IB1', N'DIB1', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DIB1')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DIB1', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DIB2')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DIB2', N'Blender', N'IB2', N'DIB2', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DIB2')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DIB2', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DIB3')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DIB3', N'Blender', N'IB3', N'DIB3', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DIB3')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DIB3', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DIB4')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DIB4', N'Blender', N'IB4', N'DIB4', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DIB4')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DIB4', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DIB5')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DIB5', N'Blender', N'IB5', N'DIB5', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DIB5')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DIB5', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_Abort')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Abort', N'Blender', N'DB72.DBX2.3', N'Disable_Seq_Cmnds_Abort', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_Abort')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Abort', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_End')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_End', N'Blender', N'DB72.DBX3.0', N'Disable_Seq_Cmnds_End', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_End')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_End', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_Hold')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Hold', N'Blender', N'DB72.DBX2.1', N'Disable_Seq_Cmnds_Hold', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_Hold')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Hold', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_Makeup')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Makeup', N'Blender', N'DB72.DBX2.7', N'Disable_Seq_Cmnds_Makeup', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_Makeup')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Makeup', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_Next_Stage_Start')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Next_Stage_Start', N'Blender', N'DB72.DBX3.1', N'Disable_Seq_Cmnds_Next_Stage_Start', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_Next_Stage_Start')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Next_Stage_Start', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_Pause')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Pause', N'Blender', N'DB72.DBX2.5', N'Disable_Seq_Cmnds_Pause', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_Pause')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Pause', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_Reset')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Reset', N'Blender', N'DB72.DBX2.4', N'Disable_Seq_Cmnds_Reset', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_Reset')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Reset', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_Restart')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Restart', N'Blender', N'DB72.DBX2.2', N'Disable_Seq_Cmnds_Restart', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_Restart')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Restart', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_Resume')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Resume', N'Blender', N'DB72.DBX2.6', N'Disable_Seq_Cmnds_Resume', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_Resume')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Resume', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Disable_Seq_Cmnds_Start')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Start', N'Blender', N'DB72.DBX2.0', N'Disable_Seq_Cmnds_Start', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Disable_Seq_Cmnds_Start')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Disable_Seq_Cmnds_Start', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DOB0')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DOB0', N'Blender', N'QB0', N'DOB0', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DOB0')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DOB0', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DOB1')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DOB1', N'Blender', N'QB1', N'DOB1', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DOB1')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DOB1', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DOB2')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DOB2', N'Blender', N'QB2', N'DOB2', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DOB2')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DOB2', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DOB3')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DOB3', N'Blender', N'QB3', N'DOB3', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DOB3')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DOB3', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DOB4')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DOB4', N'Blender', N'QB4', N'DOB4', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DOB4')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DOB4', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DOB5')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DOB5', N'Blender', N'QB5', N'DOB5', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DOB5')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DOB5', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'DOB6')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'DOB6', N'Blender', N'QB6', N'DOB6', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'DOB6')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'DOB6', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Emergency_Stop.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Emergency_Stop.Effective_IP', N'Blender', N'DB41.DBX2.0', N'Emergency_Stop.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Emergency_Stop.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Emergency_Stop.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Emergency_Stop.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Emergency_Stop.Simulation_Enable', N'Blender', N'DB41.DBX2.2', N'Emergency_Stop.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Emergency_Stop.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Emergency_Stop.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Emergency_Stop.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Emergency_Stop.Simulation_Value', N'Blender', N'DB41.DBX2.1', N'Emergency_Stop.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Emergency_Stop.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Emergency_Stop.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Encoder_Degree')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Encoder_Degree', N'Blender', N'DB30.DBD10', N'Encoder_Degree', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Encoder_Degree')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Encoder_Degree', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Encoder_Degree_Real')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Encoder_Degree_Real', N'Blender', N'DB30.DBD10', N'Encoder_Degree_Real', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Encoder_Degree_Real')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Encoder_Degree_Real', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'EncoderActCount')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'EncoderActCount', N'Blender', N'ID150', N'EncoderActCount', NULL, N'Long', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'EncoderActCount')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'EncoderActCount', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'EndTime_Log')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'EndTime_Log', N'Blender', N'DB30.DBX26.5', N'EndTime_Log', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'EndTime_Log')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'EndTime_Log', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Gear_Ratio')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Gear_Ratio', N'Blender', N'DB30.DBD14', N'Gear_Ratio', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Gear_Ratio')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Gear_Ratio', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Grease_Run_Hour_Reset')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Grease_Run_Hour_Reset', N'Blender', N'DB30.DBX26.1', N'Grease_Run_Hour_Reset', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Grease_Run_Hour_Reset')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Grease_Run_Hour_Reset', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'GS-1B.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'GS-1B.Effective_IP', N'Blender', N'DB41.DBX21.0', N'GS-1B.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'GS-1B.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'GS-1B.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'GS-1B.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'GS-1B.Simulation_Enable', N'Blender', N'DB41.DBX21.2', N'GS-1B.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'GS-1B.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'GS-1B.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'GS-1B.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'GS-1B.Simulation_Value', N'Blender', N'DB41.DBX21.1', N'GS-1B.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'GS-1B.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'GS-1B.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'HPOL.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'HPOL.Effective_IP', N'Blender', N'DB41.DBX22.0', N'HPOL.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'HPOL.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'HPOL.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'HPOL.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'HPOL.Simulation_Enable', N'Blender', N'DB41.DBX22.2', N'HPOL.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'HPOL.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'HPOL.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'HPOL.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'HPOL.Simulation_Value', N'Blender', N'DB41.DBX22.1', N'HPOL.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'HPOL.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'HPOL.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'HydPump_Run_Hour_Reset')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'HydPump_Run_Hour_Reset', N'Blender', N'DB30.DBX26.2', N'HydPump_Run_Hour_Reset', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'HydPump_Run_Hour_Reset')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'HydPump_Run_Hour_Reset', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Hydraulic_Pump_Fuse.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Hydraulic_Pump_Fuse.Effective_IP', N'Blender', N'DB41.DBX10.0', N'Hydraulic_Pump_Fuse.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Hydraulic_Pump_Fuse.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Hydraulic_Pump_Fuse.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Hydraulic_Pump_Fuse.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Hydraulic_Pump_Fuse.Simulation_Enable', N'Blender', N'DB41.DBX10.2', N'Hydraulic_Pump_Fuse.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Hydraulic_Pump_Fuse.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Hydraulic_Pump_Fuse.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Hydraulic_Pump_Fuse.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Hydraulic_Pump_Fuse.Simulation_Value', N'Blender', N'DB41.DBX10.1', N'Hydraulic_Pump_Fuse.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Hydraulic_Pump_Fuse.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Hydraulic_Pump_Fuse.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IBC_Clamped.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Clamped.Effective_IP', N'Blender', N'DB41.DBX16.0', N'IBC_Clamped.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IBC_Clamped.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Clamped.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IBC_Clamped.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Clamped.Simulation_Enable', N'Blender', N'DB41.DBX16.2', N'IBC_Clamped.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IBC_Clamped.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Clamped.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IBC_Clamped.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Clamped.Simulation_Value', N'Blender', N'DB41.DBX16.1', N'IBC_Clamped.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IBC_Clamped.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Clamped.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IBC_Condition_Flag')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Condition_Flag', N'Blender', N'DB21.DBX0.5', N'IBC_Condition_Flag', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IBC_Condition_Flag')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Condition_Flag', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IBC_POP_UP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_POP_UP', N'Blender', N'DB30.DBX27.0', N'IBC_POP_UP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IBC_POP_UP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_POP_UP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IBC_UNCLAMP_FLAG')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_UNCLAMP_FLAG', N'Blender', N'DB21.DBX1.3', N'IBC_UNCLAMP_FLAG', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IBC_UNCLAMP_FLAG')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_UNCLAMP_FLAG', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IBC_Unclamped.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Unclamped.Effective_IP', N'Blender', N'DB41.DBX18.0', N'IBC_Unclamped.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IBC_Unclamped.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Unclamped.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IBC_Unclamped.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Unclamped.Simulation_Enable', N'Blender', N'DB41.DBX18.2', N'IBC_Unclamped.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IBC_Unclamped.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Unclamped.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IBC_Unclamped.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Unclamped.Simulation_Value', N'Blender', N'DB41.DBX18.1', N'IBC_Unclamped.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IBC_Unclamped.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IBC_Unclamped.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inflate_Pneumaseal.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inflate_Pneumaseal.Effective_OP', N'Blender', N'DB2.DBX5.0', N'Inflate_Pneumaseal.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inflate_Pneumaseal.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inflate_Pneumaseal.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inflate_Pneumaseal.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inflate_Pneumaseal.Simulation_Enable', N'Blender', N'DB2.DBX5.2', N'Inflate_Pneumaseal.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inflate_Pneumaseal.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inflate_Pneumaseal.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inflate_Pneumaseal.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inflate_Pneumaseal.Simulation_Value', N'Blender', N'DB2.DBX5.1', N'Inflate_Pneumaseal.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inflate_Pneumaseal.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inflate_Pneumaseal.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST1.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.ActualRPM', N'Blender', N'DB90.DBD284', N'Inst_ST1.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST1.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST1.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.EndTimeDate', N'Blender', N'DB90.DBB272', N'Inst_ST1.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST1.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST1.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.RemTimeMM', N'Blender', N'DB90.DBD252', N'Inst_ST1.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST1.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST1.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.RemTimeSS', N'Blender', N'DB90.DBD256', N'Inst_ST1.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST1.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST1.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.StartTimeDate', N'Blender', N'DB90.DBB260', N'Inst_ST1.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST1.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST1.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.TargetRPM', N'Blender', N'DB90.DBD240', N'Inst_ST1.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST1.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST1.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.TargetTimeMM', N'Blender', N'DB90.DBD244', N'Inst_ST1.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST1.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST1.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.TargetTimeSS', N'Blender', N'DB90.DBD248', N'Inst_ST1.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST1.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST1.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST2.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.ActualRPM', N'Blender', N'DB90.DBD332', N'Inst_ST2.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST2.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST2.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.EndTimeDate', N'Blender', N'DB90.DBB320', N'Inst_ST2.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST2.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST2.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.RemTimeMM', N'Blender', N'DB90.DBD300', N'Inst_ST2.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST2.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST2.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.RemTimeSS', N'Blender', N'DB90.DBD304', N'Inst_ST2.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST2.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST2.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.StartTimeDate', N'Blender', N'DB90.DBB308', N'Inst_ST2.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST2.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST2.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.TargetRPM', N'Blender', N'DB90.DBD288', N'Inst_ST2.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST2.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST2.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.TargetTimeMM', N'Blender', N'DB90.DBD292', N'Inst_ST2.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST2.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST2.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.TargetTimeSS', N'Blender', N'DB90.DBD296', N'Inst_ST2.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST2.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST2.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST3.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.ActualRPM', N'Blender', N'DB90.DBD380', N'Inst_ST3.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST3.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST3.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.EndTimeDate', N'Blender', N'DB90.DBB368', N'Inst_ST3.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST3.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST3.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.RemTimeMM', N'Blender', N'DB90.DBD348', N'Inst_ST3.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST3.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST3.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.RemTimeSS', N'Blender', N'DB90.DBD352', N'Inst_ST3.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST3.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST3.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.StartTimeDate', N'Blender', N'DB90.DBB356', N'Inst_ST3.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST3.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST3.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.TargetRPM', N'Blender', N'DB90.DBD336', N'Inst_ST3.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST3.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST3.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.TargetTimeMM', N'Blender', N'DB90.DBD340', N'Inst_ST3.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST3.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST3.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.TargetTimeSS', N'Blender', N'DB90.DBD344', N'Inst_ST3.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST3.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST3.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST4.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.ActualRPM', N'Blender', N'DB90.DBD428', N'Inst_ST4.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST4.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST4.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.EndTimeDate', N'Blender', N'DB90.DBB416', N'Inst_ST4.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST4.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST4.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.RemTimeMM', N'Blender', N'DB90.DBD396', N'Inst_ST4.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST4.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST4.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.RemTimeSS', N'Blender', N'DB90.DBD400', N'Inst_ST4.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST4.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST4.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.StartTimeDate', N'Blender', N'DB90.DBB404', N'Inst_ST4.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST4.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST4.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.TargetRPM', N'Blender', N'DB90.DBD384', N'Inst_ST4.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST4.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST4.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.TargetTimeMM', N'Blender', N'DB90.DBD388', N'Inst_ST4.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST4.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST4.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.TargetTimeSS', N'Blender', N'DB90.DBD392', N'Inst_ST4.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST4.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST4.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST5.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.ActualRPM', N'Blender', N'DB90.DBD476', N'Inst_ST5.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST5.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST5.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.EndTimeDate', N'Blender', N'DB90.DBB464', N'Inst_ST5.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST5.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST5.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.RemTimeMM', N'Blender', N'DB90.DBD444', N'Inst_ST5.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST5.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST5.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.RemTimeSS', N'Blender', N'DB90.DBD448', N'Inst_ST5.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST5.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST5.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.StartTimeDate', N'Blender', N'DB90.DBB452', N'Inst_ST5.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST5.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST5.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.TargetRPM', N'Blender', N'DB90.DBD432', N'Inst_ST5.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST5.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST5.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.TargetTimeMM', N'Blender', N'DB90.DBD436', N'Inst_ST5.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST5.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Inst_ST5.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.TargetTimeSS', N'Blender', N'DB90.DBD440', N'Inst_ST5.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Inst_ST5.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Inst_ST5.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'IntActSpeed')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'IntActSpeed', N'Blender', N'MD40', N'IntActSpeed', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'IntActSpeed')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'IntActSpeed', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intense_Rem_MM_1')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Rem_MM_1', N'Blender', N'DB90.DBW488', N'Intense_Rem_MM_1', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intense_Rem_MM_1')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Rem_MM_1', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intense_Rem_SS_1')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Rem_SS_1', N'Blender', N'DB90.DBW490', N'Intense_Rem_SS_1', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intense_Rem_SS_1')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Rem_SS_1', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intense_Set_MM_1')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Set_MM_1', N'Blender', N'DB90.DBW480', N'Intense_Set_MM_1', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intense_Set_MM_1')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Set_MM_1', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intense_Set_RPM_1')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Set_RPM_1', N'Blender', N'DB90.DBD484', N'Intense_Set_RPM_1', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intense_Set_RPM_1')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Set_RPM_1', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intense_Set_SS_1')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Set_SS_1', N'Blender', N'DB90.DBW482', N'Intense_Set_SS_1', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intense_Set_SS_1')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intense_Set_SS_1', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Act_Speed')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Act_Speed', N'Blender', N'DB72.DBD27', N'Intensifier_Act_Speed', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Act_Speed')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Act_Speed', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Engaged.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged.Effective_IP', N'Blender', N'DB41.DBX17.0', N'Intensifier_Engaged.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Engaged.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Engaged.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged.Simulation_Enable', N'Blender', N'DB41.DBX17.2', N'Intensifier_Engaged.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Engaged.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Engaged.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged.Simulation_Value', N'Blender', N'DB41.DBX17.1', N'Intensifier_Engaged.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Engaged.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Engaged_CMD.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged_CMD.Effective_OP', N'Blender', N'DB46.DBX16.0', N'Intensifier_Engaged_CMD.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Engaged_CMD.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged_CMD.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Engaged_CMD.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged_CMD.Simulation_Enable', N'Blender', N'DB2.DBX9.2', N'Intensifier_Engaged_CMD.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Engaged_CMD.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged_CMD.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Engaged_CMD.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged_CMD.Simulation_Value', N'Blender', N'DB2.DBX9.1', N'Intensifier_Engaged_CMD.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Engaged_CMD.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Engaged_CMD.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Inverter_Fuse.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Inverter_Fuse.Effective_IP', N'Blender', N'DB41.DBX5.0', N'Intensifier_Inverter_Fuse.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Inverter_Fuse.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Inverter_Fuse.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Inverter_Fuse.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Inverter_Fuse.Simulation_Enable', N'Blender', N'DB41.DBX5.2', N'Intensifier_Inverter_Fuse.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Inverter_Fuse.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Inverter_Fuse.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Inverter_Fuse.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Inverter_Fuse.Simulation_Value', N'Blender', N'DB41.DBX5.1', N'Intensifier_Inverter_Fuse.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Inverter_Fuse.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Inverter_Fuse.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Run_Hour_Reset')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Run_Hour_Reset', N'Blender', N'DB30.DBX26.3', N'Intensifier_Run_Hour_Reset', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Run_Hour_Reset')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Run_Hour_Reset', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Select')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Select', N'Blender', N'DB72.DBX4.0', N'Intensifier_Select', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Select')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Select', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Selected')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Selected', N'Blender', N'DB30.DBX26.7', N'Intensifier_Selected', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Selected')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Selected', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Time_Min')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Time_Min', N'Blender', N'DB72.DBD18', N'Intensifier_Time_Min', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Time_Min')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Time_Min', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Intensifier_Time_Sec')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Time_Sec', N'Blender', N'DB72.DBD22', N'Intensifier_Time_Sec', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Intensifier_Time_Sec')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Intensifier_Time_Sec', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'JOG_Blender_CCW')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'JOG_Blender_CCW', N'Blender', N'DB21.DBX0.7', N'JOG_Blender_CCW', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'JOG_Blender_CCW')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'JOG_Blender_CCW', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'JOG_Blender_CW')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'JOG_Blender_CW', N'Blender', N'DB21.DBX0.6', N'JOG_Blender_CW', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'JOG_Blender_CW')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'JOG_Blender_CW', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Key_Interlock_Status.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Key_Interlock_Status.Effective_IP', N'Blender', N'DB41.DBX9.0', N'Key_Interlock_Status.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Key_Interlock_Status.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Key_Interlock_Status.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Key_Interlock_Status.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Key_Interlock_Status.Simulation_Enable', N'Blender', N'DB41.DBX9.2', N'Key_Interlock_Status.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Key_Interlock_Status.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Key_Interlock_Status.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Key_Interlock_Status.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Key_Interlock_Status.Simulation_Value', N'Blender', N'DB41.DBX9.1', N'Key_Interlock_Status.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Key_Interlock_Status.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Key_Interlock_Status.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Lock_Cone_Ind')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Lock_Cone_Ind', N'Blender', N'MB8', N'Lock_Cone_Ind', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Lock_Cone_Ind')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Lock_Cone_Ind', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Log_Out_Cmnd')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Log_Out_Cmnd', N'Blender', N'DB30.DBX0.5', N'Log_Out_Cmnd', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Log_Out_Cmnd')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Log_Out_Cmnd', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'LogOff_Home')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'LogOff_Home', N'Blender', N'DB30.DBX0.6', N'LogOff_Home', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'LogOff_Home')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'LogOff_Home', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Lot_No')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Lot_No', N'Blender', N'DB90.DBB1518', N'Lot_No', NULL, N'String', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Lot_No')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Lot_No', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Low_Grease_Level.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Low_Grease_Level.Effective_IP', N'Blender', N'DB41.DBX6.0', N'Low_Grease_Level.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Low_Grease_Level.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Low_Grease_Level.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Low_Grease_Level.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Low_Grease_Level.Simulation_Enable', N'Blender', N'DB41.DBX6.2', N'Low_Grease_Level.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Low_Grease_Level.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Low_Grease_Level.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Low_Grease_Level.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Low_Grease_Level.Simulation_Value', N'Blender', N'DB41.DBX6.1', N'Low_Grease_Level.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Low_Grease_Level.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Low_Grease_Level.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'MachineAlarm')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'MachineAlarm', N'Blender', N'DB180.DBW0', N'MachineAlarm', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'MachineAlarm')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'MachineAlarm', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Main_Air_Pressure.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Main_Air_Pressure.Effective_IP', N'Blender', N'DB41.DBX12.0', N'Main_Air_Pressure.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Main_Air_Pressure.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Main_Air_Pressure.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Main_Air_Pressure.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Main_Air_Pressure.Simulation_Enable', N'Blender', N'DB41.DBX12.2', N'Main_Air_Pressure.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Main_Air_Pressure.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Main_Air_Pressure.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Main_Air_Pressure.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Main_Air_Pressure.Simulation_Value', N'Blender', N'DB41.DBX12.1', N'Main_Air_Pressure.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Main_Air_Pressure.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Main_Air_Pressure.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Manual_Button_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Manual_Button_Enable', N'Blender', N'DB21.DBX0.1', N'Manual_Button_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Manual_Button_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Manual_Button_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Manual_Mode')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Manual_Mode', N'Blender', N'DB21.DBX0.0', N'Manual_Mode', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Manual_Mode')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Manual_Mode', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Map_Analog_Input_PT_1_AnalogInput_Output_PV_IMG_AI')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Map_Analog_Input_PT_1_AnalogInput_Output_PV_IMG_AI', N'Blender', N'DB3.DBD24', N'Map_Analog_Input_PT_1_AnalogInput_Output_PV_IMG_AI', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Map_Analog_Input_PT_1_AnalogInput_Output_PV_IMG_AI')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Map_Analog_Input_PT_1_AnalogInput_Output_PV_IMG_AI', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Map_Analog_Input_PT_2_AnalogInput_Output_PV_IMG_AI')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Map_Analog_Input_PT_2_AnalogInput_Output_PV_IMG_AI', N'Blender', N'DB3.DBD86', N'Map_Analog_Input_PT_2_AnalogInput_Output_PV_IMG_AI', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Map_Analog_Input_PT_2_AnalogInput_Output_PV_IMG_AI')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Map_Analog_Input_PT_2_AnalogInput_Output_PV_IMG_AI', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Product_Code')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Product_Code', N'Blender', N'DB90.DBB1774', N'Product_Code', NULL, N'String', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Product_Code')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Product_Code', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Product_Name')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Product_Name', N'Blender', N'DB90.DBB1006', N'Product_Name', NULL, N'String', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Product_Name')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Product_Name', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'PT_1.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'PT_1.Effective_IP', N'Blender', N'DB71.DBX58.0', N'PT_1.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'PT_1.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'PT_1.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'PT_1.Raw_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'PT_1.Raw_Value', N'Blender', N'DB71.DBW0', N'PT_1.Raw_Value', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'PT_1.Raw_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'PT_1.Raw_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'PT_1.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'PT_1.Simulation_Enable', N'Blender', N'DB71.DBX7.0', N'PT_1.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'PT_1.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'PT_1.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'PT_1.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'PT_1.Simulation_Value', N'Blender', N'DB71.DBX39.1', N'PT_1.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'PT_1.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'PT_1.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'PT_2.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'PT_2.Effective_IP', N'Blender', N'DB71.DBX85.0', N'PT_2.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'PT_2.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'PT_2.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'PT_2.Raw_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'PT_2.Raw_Value', N'Blender', N'DB71.DBW27', N'PT_2.Raw_Value', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'PT_2.Raw_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'PT_2.Raw_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'PT_2.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'PT_2.Simulation_Enable', N'Blender', N'DB71.DBX34.0', N'PT_2.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'PT_2.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'PT_2.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'PT_2.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'PT_2.Simulation_Value', N'Blender', N'DB71.DBX66.1', N'PT_2.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'PT_2.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'PT_2.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Re_orientate_start')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Re_orientate_start', N'Blender', N'DB21.DBX1.2', N'Re_orientate_start', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Re_orientate_start')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Re_orientate_start', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Recipe_Name')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Recipe_Name', N'Blender', N'DB90.DBB492', N'Recipe_Name', NULL, N'String', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Recipe_Name')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Recipe_Name', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Report_Generate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Report_Generate', N'Blender', N'DB30.DBX0.1', N'Report_Generate', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Report_Generate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Report_Generate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Reset')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Reset', N'Blender', N'DB30.DBX0.3', N'Reset', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Reset')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Reset', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Reset_Alarm_Button.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Alarm_Button.Effective_IP', N'Blender', N'DB41.DBX19.0', N'Reset_Alarm_Button.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Reset_Alarm_Button.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Alarm_Button.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Reset_Alarm_Button.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Alarm_Button.Simulation_Enable', N'Blender', N'DB41.DBX19.2', N'Reset_Alarm_Button.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Reset_Alarm_Button.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Alarm_Button.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Reset_Alarm_Button.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Alarm_Button.Simulation_Value', N'Blender', N'DB41.DBX19.1', N'Reset_Alarm_Button.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Reset_Alarm_Button.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Alarm_Button.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Reset_Healthy')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Healthy', N'Blender', N'DB72.DBX34.5', N'Reset_Healthy', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Reset_Healthy')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Healthy', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Reset_Indication_light.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Indication_light.Effective_OP', N'Blender', N'DB2.DBX1.0', N'Reset_Indication_light.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Reset_Indication_light.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Indication_light.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Reset_Indication_light.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Indication_light.Simulation_Enable', N'Blender', N'DB2.DBX1.2', N'Reset_Indication_light.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Reset_Indication_light.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Indication_light.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Reset_Indication_light.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Indication_light.Simulation_Value', N'Blender', N'DB2.DBX1.1', N'Reset_Indication_light.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Reset_Indication_light.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Reset_Indication_light.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Run_Grease_Lubrication_Pump.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Grease_Lubrication_Pump.Effective_OP', N'Blender', N'DB2.DBX8.0', N'Run_Grease_Lubrication_Pump.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Run_Grease_Lubrication_Pump.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Grease_Lubrication_Pump.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Run_Grease_Lubrication_Pump.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Grease_Lubrication_Pump.Simulation_Enable', N'Blender', N'DB2.DBX8.2', N'Run_Grease_Lubrication_Pump.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Run_Grease_Lubrication_Pump.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Grease_Lubrication_Pump.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Run_Grease_Lubrication_Pump.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Grease_Lubrication_Pump.Simulation_Value', N'Blender', N'DB2.DBX8.1', N'Run_Grease_Lubrication_Pump.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Run_Grease_Lubrication_Pump.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Grease_Lubrication_Pump.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Run_Grease_Pump')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Grease_Pump', N'Blender', N'DB21.DBX1.6', N'Run_Grease_Pump', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Run_Grease_Pump')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Grease_Pump', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Run_Hour_Reset')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Hour_Reset', N'Blender', N'DB30.DBX26.0', N'Run_Hour_Reset', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Run_Hour_Reset')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Hour_Reset', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Run_Intensifier_Manually')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Intensifier_Manually', N'Blender', N'DB21.DBX1.0', N'Run_Intensifier_Manually', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Run_Intensifier_Manually')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Run_Intensifier_Manually', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'SCADA_comm')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'SCADA_comm', N'Blender', N'DB95.DBX0.0', N'SCADA_comm', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'SCADA_comm')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'SCADA_comm', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Screen_Lock')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Screen_Lock', N'Blender', N'DB30.DBX0.4', N'Screen_Lock', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Screen_Lock')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Screen_Lock', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_Abort')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Abort', N'Blender', N'DB72.DBX0.3', N'Seq_Cmnds_Abort', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_Abort')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Abort', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_End')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_End', N'Blender', N'DB72.DBX1.0', N'Seq_Cmnds_End', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_End')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_End', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_Hold')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Hold', N'Blender', N'DB72.DBX0.1', N'Seq_Cmnds_Hold', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_Hold')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Hold', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_Makeup')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Makeup', N'Blender', N'DB72.DBX0.7', N'Seq_Cmnds_Makeup', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_Makeup')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Makeup', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_Next_Stage_Start')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Next_Stage_Start', N'Blender', N'DB72.DBX1.1', N'Seq_Cmnds_Next_Stage_Start', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_Next_Stage_Start')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Next_Stage_Start', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_Pause')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Pause', N'Blender', N'DB72.DBX0.5', N'Seq_Cmnds_Pause', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_Pause')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Pause', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_Reset')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Reset', N'Blender', N'DB72.DBX0.4', N'Seq_Cmnds_Reset', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_Reset')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Reset', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_Restart')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Restart', N'Blender', N'DB72.DBX0.2', N'Seq_Cmnds_Restart', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_Restart')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Restart', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_Resume')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Resume', N'Blender', N'DB72.DBX0.6', N'Seq_Cmnds_Resume', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_Resume')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Resume', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Cmnds_Start')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Start', N'Blender', N'DB72.DBX0.0', N'Seq_Cmnds_Start', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Cmnds_Start')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Cmnds_Start', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Seq_Completed')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Completed', N'Blender', N'DB30.DBX26.6', N'Seq_Completed', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Seq_Completed')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Seq_Completed', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Spare_DI_1.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_1.Effective_IP', N'Blender', N'DB41.DBX14.0', N'Spare_DI_1.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Spare_DI_1.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_1.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Spare_DI_1.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_1.Simulation_Enable', N'Blender', N'DB41.DBX14.2', N'Spare_DI_1.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Spare_DI_1.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_1.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Spare_DI_1.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_1.Simulation_Value', N'Blender', N'DB41.DBX14.1', N'Spare_DI_1.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Spare_DI_1.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_1.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Spare_DI_2.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_2.Effective_IP', N'Blender', N'DB41.DBX15.0', N'Spare_DI_2.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Spare_DI_2.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_2.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Spare_DI_2.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_2.Simulation_Enable', N'Blender', N'DB41.DBX15.2', N'Spare_DI_2.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Spare_DI_2.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_2.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Spare_DI_2.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_2.Simulation_Value', N'Blender', N'DB41.DBX15.1', N'Spare_DI_2.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Spare_DI_2.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Spare_DI_2.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'SpeedRef_Blender_JOG_Mode')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'SpeedRef_Blender_JOG_Mode', N'Blender', N'DB21.DBD6', N'SpeedRef_Blender_JOG_Mode', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'SpeedRef_Blender_JOG_Mode')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'SpeedRef_Blender_JOG_Mode', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'STAGE_COUNTER')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'STAGE_COUNTER', N'Blender', N'DB30.DBW6', N'STAGE_COUNTER', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'STAGE_COUNTER')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'STAGE_COUNTER', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage_Counter_CV')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage_Counter_CV', N'Blender', N'DB80.DBW8', N'Stage_Counter_CV', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage_Counter_CV')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage_Counter_CV', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage1.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.ActualRPM', N'Blender', N'DB90.DBD44', N'Stage1.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage1.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage1.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.EndTimeDate', N'Blender', N'DB90.DBB32', N'Stage1.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage1.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage1.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.RemTimeMM', N'Blender', N'DB90.DBD12', N'Stage1.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage1.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage1.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.RemTimeSS', N'Blender', N'DB90.DBD16', N'Stage1.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage1.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage1.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.StartTimeDate', N'Blender', N'DB90.DBB20', N'Stage1.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage1.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage1.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.TargetRPM', N'Blender', N'DB90.DBD0', N'Stage1.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage1.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage1.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.TargetTimeMM', N'Blender', N'DB90.DBD4', N'Stage1.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage1.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage1.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.TargetTimeSS', N'Blender', N'DB90.DBD8', N'Stage1.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage1.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage1.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage2.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.ActualRPM', N'Blender', N'DB90.DBD92', N'Stage2.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage2.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage2.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.EndTimeDate', N'Blender', N'DB90.DBB80', N'Stage2.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage2.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage2.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.RemTimeMM', N'Blender', N'DB90.DBD60', N'Stage2.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage2.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage2.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.RemTimeSS', N'Blender', N'DB90.DBD64', N'Stage2.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage2.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage2.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.StartTimeDate', N'Blender', N'DB90.DBB68', N'Stage2.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage2.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage2.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.TargetRPM', N'Blender', N'DB90.DBD48', N'Stage2.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage2.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage2.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.TargetTimeMM', N'Blender', N'DB90.DBD52', N'Stage2.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage2.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage2.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.TargetTimeSS', N'Blender', N'DB90.DBD56', N'Stage2.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage2.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage2.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage3.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.ActualRPM', N'Blender', N'DB90.DBD140', N'Stage3.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage3.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage3.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.EndTimeDate', N'Blender', N'DB90.DBB128', N'Stage3.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage3.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage3.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.RemTimeMM', N'Blender', N'DB90.DBD108', N'Stage3.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage3.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage3.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.RemTimeSS', N'Blender', N'DB90.DBD112', N'Stage3.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage3.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage3.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.StartTimeDate', N'Blender', N'DB90.DBB116', N'Stage3.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage3.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage3.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.TargetRPM', N'Blender', N'DB90.DBD96', N'Stage3.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage3.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage3.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.TargetTimeMM', N'Blender', N'DB90.DBD100', N'Stage3.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage3.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage3.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.TargetTimeSS', N'Blender', N'DB90.DBD104', N'Stage3.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage3.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage3.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage4.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.ActualRPM', N'Blender', N'DB90.DBD188', N'Stage4.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage4.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage4.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.EndTimeDate', N'Blender', N'DB90.DBB176', N'Stage4.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage4.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage4.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.RemTimeMM', N'Blender', N'DB90.DBD156', N'Stage4.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage4.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage4.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.RemTimeSS', N'Blender', N'DB90.DBD160', N'Stage4.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage4.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage4.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.StartTimeDate', N'Blender', N'DB90.DBB164', N'Stage4.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage4.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage4.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.TargetRPM', N'Blender', N'DB90.DBD144', N'Stage4.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage4.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage4.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.TargetTimeMM', N'Blender', N'DB90.DBD148', N'Stage4.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage4.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage4.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.TargetTimeSS', N'Blender', N'DB90.DBD152', N'Stage4.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage4.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage4.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage5.ActualRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.ActualRPM', N'Blender', N'DB90.DBD236', N'Stage5.ActualRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage5.ActualRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.ActualRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage5.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.EndTimeDate', N'Blender', N'DB90.DBB224', N'Stage5.EndTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage5.EndTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.EndTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage5.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.RemTimeMM', N'Blender', N'DB90.DBD204', N'Stage5.RemTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage5.RemTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.RemTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage5.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.RemTimeSS', N'Blender', N'DB90.DBD208', N'Stage5.RemTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage5.RemTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.RemTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage5.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.StartTimeDate', N'Blender', N'DB90.DBB212', N'Stage5.StartTimeDate', NULL, N'DateTime', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage5.StartTimeDate')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.StartTimeDate', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage5.TargetRPM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.TargetRPM', N'Blender', N'DB90.DBD192', N'Stage5.TargetRPM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage5.TargetRPM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.TargetRPM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage5.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.TargetTimeMM', N'Blender', N'DB90.DBD196', N'Stage5.TargetTimeMM', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage5.TargetTimeMM')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.TargetTimeMM', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Stage5.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.TargetTimeSS', N'Blender', N'DB90.DBD200', N'Stage5.TargetTimeSS', NULL, N'Float', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Stage5.TargetTimeSS')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Stage5.TargetTimeSS', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Start_Hydraulic_Pump.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Start_Hydraulic_Pump.Effective_OP', N'Blender', N'DB2.DBX2.0', N'Start_Hydraulic_Pump.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Start_Hydraulic_Pump.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Start_Hydraulic_Pump.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Start_Hydraulic_Pump.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Start_Hydraulic_Pump.Simulation_Enable', N'Blender', N'DB2.DBX2.2', N'Start_Hydraulic_Pump.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Start_Hydraulic_Pump.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Start_Hydraulic_Pump.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Start_Hydraulic_Pump.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Start_Hydraulic_Pump.Simulation_Value', N'Blender', N'DB2.DBX2.1', N'Start_Hydraulic_Pump.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Start_Hydraulic_Pump.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Start_Hydraulic_Pump.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Starttime_Log')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Starttime_Log', N'Blender', N'DB30.DBX26.4', N'Starttime_Log', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Starttime_Log')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Starttime_Log', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'StatusByte')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'StatusByte', N'Blender', N'DB73.DBW12', N'StatusByte', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'StatusByte')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'StatusByte', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'StepNo')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'StepNo', N'Blender', N'DB73.DBW0', N'StepNo', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'StepNo')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'StepNo', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'System_Healthy')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'System_Healthy', N'Blender', N'DB30.DBX0.0', N'System_Healthy', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'System_Healthy')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'System_Healthy', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'System_in_Alarm.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'System_in_Alarm.Effective_OP', N'Blender', N'DB2.DBX0.0', N'System_in_Alarm.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'System_in_Alarm.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'System_in_Alarm.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'System_in_Alarm.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'System_in_Alarm.Simulation_Enable', N'Blender', N'DB2.DBX0.2', N'System_in_Alarm.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'System_in_Alarm.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'System_in_Alarm.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'System_in_Alarm.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'System_in_Alarm.Simulation_Value', N'Blender', N'DB2.DBX0.1', N'System_in_Alarm.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'System_in_Alarm.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'System_in_Alarm.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Unclamp_IBC.Effective_OP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Unclamp_IBC.Effective_OP', N'Blender', N'DB2.DBX7.0', N'Unclamp_IBC.Effective_OP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Unclamp_IBC.Effective_OP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Unclamp_IBC.Effective_OP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Unclamp_IBC.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Unclamp_IBC.Simulation_Enable', N'Blender', N'DB2.DBX7.2', N'Unclamp_IBC.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Unclamp_IBC.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Unclamp_IBC.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Unclamp_IBC.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Unclamp_IBC.Simulation_Value', N'Blender', N'DB2.DBX7.1', N'Unclamp_IBC.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Unclamp_IBC.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Unclamp_IBC.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Unclamp_IBC_Ind')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Unclamp_IBC_Ind', N'Blender', N'MB51', N'Unclamp_IBC_Ind', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Unclamp_IBC_Ind')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Unclamp_IBC_Ind', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UnClampIBC_Manual')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UnClampIBC_Manual', N'Blender', N'DB21.DBX1.1', N'UnClampIBC_Manual', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UnClampIBC_Manual')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UnClampIBC_Manual', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Unlock_Cone_Ind')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Unlock_Cone_Ind', N'Blender', N'MB9', N'Unlock_Cone_Ind', NULL, N'Int', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Unlock_Cone_Ind')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Unlock_Cone_Ind', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UPS_in_Alarm.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Alarm.Effective_IP', N'Blender', N'DB41.DBX0.0', N'UPS_in_Alarm.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UPS_in_Alarm.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Alarm.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UPS_in_Alarm.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Alarm.Simulation_Enable', N'Blender', N'DB41.DBX0.2', N'UPS_in_Alarm.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UPS_in_Alarm.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Alarm.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UPS_in_Alarm.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Alarm.Simulation_Value', N'Blender', N'DB41.DBX0.1', N'UPS_in_Alarm.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UPS_in_Alarm.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Alarm.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UPS_in_battery_mode.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_battery_mode.Effective_IP', N'Blender', N'DB41.DBX8.0', N'UPS_in_battery_mode.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UPS_in_battery_mode.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_battery_mode.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UPS_in_battery_mode.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_battery_mode.Simulation_Enable', N'Blender', N'DB41.DBX8.2', N'UPS_in_battery_mode.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UPS_in_battery_mode.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_battery_mode.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UPS_in_battery_mode.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_battery_mode.Simulation_Value', N'Blender', N'DB41.DBX8.1', N'UPS_in_battery_mode.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UPS_in_battery_mode.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_battery_mode.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UPS_in_Charging_Mode.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Charging_Mode.Effective_IP', N'Blender', N'DB41.DBX1.0', N'UPS_in_Charging_Mode.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UPS_in_Charging_Mode.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Charging_Mode.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UPS_in_Charging_Mode.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Charging_Mode.Simulation_Enable', N'Blender', N'DB41.DBX1.2', N'UPS_in_Charging_Mode.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UPS_in_Charging_Mode.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Charging_Mode.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'UPS_in_Charging_Mode.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Charging_Mode.Simulation_Value', N'Blender', N'DB41.DBX1.1', N'UPS_in_Charging_Mode.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'UPS_in_Charging_Mode.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'UPS_in_Charging_Mode.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Vacuum_Detection.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Vacuum_Detection.Effective_IP', N'Blender', N'DB41.DBX13.0', N'Vacuum_Detection.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Vacuum_Detection.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Vacuum_Detection.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Vacuum_Detection.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Vacuum_Detection.Simulation_Enable', N'Blender', N'DB41.DBX13.2', N'Vacuum_Detection.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Vacuum_Detection.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Vacuum_Detection.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'Vacuum_Detection.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'Vacuum_Detection.Simulation_Value', N'Blender', N'DB41.DBX13.1', N'Vacuum_Detection.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'Vacuum_Detection.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'Vacuum_Detection.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'VFD_Supply_Healthy.Effective_IP')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'VFD_Supply_Healthy.Effective_IP', N'Blender', N'DB41.DBX3.0', N'VFD_Supply_Healthy.Effective_IP', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'VFD_Supply_Healthy.Effective_IP')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'VFD_Supply_Healthy.Effective_IP', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'VFD_Supply_Healthy.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'VFD_Supply_Healthy.Simulation_Enable', N'Blender', N'DB41.DBX3.2', N'VFD_Supply_Healthy.Simulation_Enable', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'VFD_Supply_Healthy.Simulation_Enable')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'VFD_Supply_Healthy.Simulation_Enable', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagMaster WHERE TagKey = N'VFD_Supply_Healthy.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagMaster (TagKey, DeviceKey, NodeId, [Name], Units, DataType, [Enabled], CreatedAtUtc, CreatedBy)
    VALUES (N'VFD_Supply_Healthy.Simulation_Value', N'Blender', N'DB41.DBX3.1', N'VFD_Supply_Healthy.Simulation_Value', NULL, N'Bool', 1, SYSUTCDATETIME(), N'wincc_export_seed');
END;
IF NOT EXISTS (SELECT 1 FROM dbo.TagConfiguration WHERE TagKey = N'VFD_Supply_Healthy.Simulation_Value')
BEGIN
    INSERT INTO dbo.TagConfiguration (TagKey, Mode, SamplingIntervalMs, PublishingIntervalMs, Deadband, QueueSize, HasAlarm, [Enabled], Historize, CreatedAtUtc, CreatedBy)
    VALUES (N'VFD_Supply_Healthy.Simulation_Value', N'Polling', 1000, 1000, 0, 10, 0, 1, 0, SYSUTCDATETIME(), N'wincc_export_seed');
END;
GO
