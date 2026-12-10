-- CCS.DataService — CCS320 — batch write mappings + post-actions
-- Part of the machine-wise SQL tree. See this folder's README.md for run order.

-- ============================================================ CCS320
-- DataLog: per-interval process snapshot (RowGroup 'datalog_ccs320', keyed on Batch_ID)
INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — Machine', '', 'Constant', 'CCS320', NULL, 'DataLog', 'Machine', 'Insert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'Tag', NULL, NULL, 'DataLog', 'Batch_ID', 'Insert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — SampleTime', '', 'Now', NULL, 'yyyy-MM-dd HH:mm:ss', 'DataLog', 'SampleTimeUtc', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — HFS_CURRENT', 'CCS320_S7.HFS.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'HFS_CURRENT', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — VFS_CURRENT', 'CCS320_S7.VFS.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'VFS_CURRENT', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

-- TODO CCS320.IFS_CURRENT: no confident tag. candidates: ['DI_IFS_HOPPER_HIGH_LEVEL']
-- TODO CCS320.SB_CURRENT: no confident tag. candidates: []
INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — ROLLS_CURRENT', 'CCS320_S7.Rolls.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_CURRENT', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — MILL_CURENT', 'CCS320_S7.Mills.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'MILL_CURENT', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — HFS_SPEED', 'CCS320_S7.HFS.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'HFS_SPEED', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — VFS_SPEED', 'CCS320_S7.VFS.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'VFS_SPEED', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

-- TODO CCS320.IFS_SPEED: no confident tag. candidates: ['DI_IFS_HOPPER_HIGH_LEVEL']
-- TODO CCS320.SB_SPEED: no confident tag. candidates: []
INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — ROLLS_SPEED', 'CCS320_S7.Rolls.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_SPEED', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — MILL_SPEED', 'CCS320_S7.Mills.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'MILL_SPEED', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — ROLLS_PRESSURE', 'CCS320_S7.Rolls_Force.Actual_Rolls_Pressure', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_PRESSURE', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — ROLLS_FORCE', 'CCS320_S7.Rolls_Force.Actual_Force_Button', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_FORCE', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 datalog — ROLLS_GAP', 'CCS320_S7.Rolls_Gap.ACTUAL_PV', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_GAP', 'Insert', NULL, NULL, 'datalog_ccs320', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');


-- Batch_Summary header (Upsert on Batch_ID) for CCS320
INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 summary — Machine', '', 'Constant', 'CCS320', NULL, 'Batch_Summary', 'Machine', 'Upsert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'summary_ccs320', 'OnTrigger', 'CCS320_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 summary — Batch_ID (start)', 'CCS320_S7.PLC_BATCH_NAME', 'Tag', NULL, NULL, 'Batch_Summary', 'Batch_ID', 'Upsert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'summary_ccs320', 'OnTrigger', 'CCS320_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 summary — Recipe_Name', 'CCS320_S7.PLC_RECIPE_NAME', 'Tag', NULL, NULL, 'Batch_Summary', 'Recipe_Name', 'Upsert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'summary_ccs320', 'OnTrigger', 'CCS320_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 summary — Product_Name', 'CCS320_S7.PLC_PRODUCT_NAME', 'Tag', NULL, NULL, 'Batch_Summary', 'Product_Name', 'Upsert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'summary_ccs320', 'OnTrigger', 'CCS320_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 summary — Batch_Start', '', 'Now', NULL, 'yyyy-MM-dd HH:mm:ss', 'Batch_Summary', 'Batch_Start', 'Upsert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'summary_ccs320', 'OnTrigger', 'CCS320_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 summary — Checked_By', '', 'Constant', 'Pending', NULL, 'Batch_Summary', 'Checked_By', 'Upsert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'summary_ccs320', 'OnTrigger', 'CCS320_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 summary — Approved_By', '', 'Constant', 'Pending', NULL, 'Batch_Summary', 'Approved_By', 'Upsert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'summary_ccs320', 'OnTrigger', 'CCS320_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 summary — Batch_End', '', 'Now', NULL, 'yyyy-MM-dd HH:mm:ss', 'Batch_Summary', 'Batch_End', 'Upsert', 'Batch_ID', 'CCS320_S7.PLC_BATCH_NAME', 'summary_ccs320', 'OnBatchEnd', 'CCS320_S7.END_BATCH', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO MappingPostAction (Name, TargetTable, RowGroup, TagKey, Value, ValueType, [Order], Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS320 — reset END_BATCH', 'Batch_Summary', 'summary_ccs320', 'CCS320_S7.END_BATCH', '0', 'Bool', 0, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');
