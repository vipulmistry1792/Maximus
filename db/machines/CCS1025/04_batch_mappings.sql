-- CCS.DataService — CCS1025 — batch write mappings + post-actions
-- Part of the machine-wise SQL tree. See this folder's README.md for run order.

-- ============================================================ CCS1025
-- DataLog: per-interval process snapshot (RowGroup 'datalog_ccs1025', keyed on Batch_ID)
INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — Machine', '', 'Constant', 'CCS1025', NULL, 'DataLog', 'Machine', 'Insert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'Tag', NULL, NULL, 'DataLog', 'Batch_ID', 'Insert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — SampleTime', '', 'Now', NULL, 'yyyy-MM-dd HH:mm:ss', 'DataLog', 'SampleTimeUtc', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — HFS_CURRENT', 'CCS1025_S7.HFS.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'HFS_CURRENT', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — VFS_CURRENT', 'CCS1025_S7.VFS.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'VFS_CURRENT', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — IFS_CURRENT', 'CCS1025_S7.IFS.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'IFS_CURRENT', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — SB_CURRENT', 'CCS1025_S7.SHEET_BREAKER.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'SB_CURRENT', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — ROLLS_CURRENT', 'CCS1025_S7.ROLLS.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_CURRENT', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — MILL_CURENT', 'CCS1025_S7.MILLS.Output_Current', 'Tag', NULL, NULL, 'DataLog', 'MILL_CURENT', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — HFS_SPEED', 'CCS1025_S7.HFS.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'HFS_SPEED', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — VFS_SPEED', 'CCS1025_S7.VFS.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'VFS_SPEED', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — IFS_SPEED', 'CCS1025_S7.IFS.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'IFS_SPEED', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — SB_SPEED', 'CCS1025_S7.SHEET_BREAKER.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'SB_SPEED', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — ROLLS_SPEED', 'CCS1025_S7.ROLLS.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_SPEED', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — MILL_SPEED', 'CCS1025_S7.MILLS.Calibrated_Speed_RPM', 'Tag', NULL, NULL, 'DataLog', 'MILL_SPEED', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — ROLLS_PRESSURE', 'CCS1025_S7.ROLLS_FORCE.Actual_Rolls_Pressure', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_PRESSURE', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — ROLLS_FORCE', 'CCS1025_S7.ROLLS_FORCE.Actual_Rolls_Pressure', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_FORCE', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 datalog — ROLLS_GAP', 'CCS1025_S7.ROLLS_GAPS.ACTUAL_PV', 'Tag', NULL, NULL, 'DataLog', 'ROLLS_GAP', 'Insert', NULL, NULL, 'datalog_ccs1025', 'OnInterval', NULL, 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');


-- Batch_Summary header (Upsert on Batch_ID) for CCS1025
INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 summary — Machine', '', 'Constant', 'CCS1025', NULL, 'Batch_Summary', 'Machine', 'Upsert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'summary_ccs1025', 'OnTrigger', 'CCS1025_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 summary — Batch_ID (start)', 'CCS1025_S7.PLC_BATCH_NAME', 'Tag', NULL, NULL, 'Batch_Summary', 'Batch_ID', 'Upsert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'summary_ccs1025', 'OnTrigger', 'CCS1025_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 summary — Recipe_Name', 'CCS1025_S7.PLC_RECIPE_NAME', 'Tag', NULL, NULL, 'Batch_Summary', 'Recipe_Name', 'Upsert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'summary_ccs1025', 'OnTrigger', 'CCS1025_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 summary — Product_Name', 'CCS1025_S7.PLC_PRODUCT_NAME', 'Tag', NULL, NULL, 'Batch_Summary', 'Product_Name', 'Upsert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'summary_ccs1025', 'OnTrigger', 'CCS1025_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 summary — Batch_Start', '', 'Now', NULL, 'yyyy-MM-dd HH:mm:ss', 'Batch_Summary', 'Batch_Start', 'Upsert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'summary_ccs1025', 'OnTrigger', 'CCS1025_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 summary — Checked_By', '', 'Constant', 'Pending', NULL, 'Batch_Summary', 'Checked_By', 'Upsert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'summary_ccs1025', 'OnTrigger', 'CCS1025_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 summary — Approved_By', '', 'Constant', 'Pending', NULL, 'Batch_Summary', 'Approved_By', 'Upsert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'summary_ccs1025', 'OnTrigger', 'CCS1025_S7.Batch_Running', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO TagWriteMapping (Name, TagKey, SourceType, ConstantValue, TimestampFormat, TargetTable, TargetColumn, Operation, KeyColumn, KeyTagKey, RowGroup, Trigger, TriggerTagKey, IntervalMs, IntervalTagUnit, Aggregate, Scale, Offset, GoodQualityOnly, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 summary — Batch_End', '', 'Now', NULL, 'yyyy-MM-dd HH:mm:ss', 'Batch_Summary', 'Batch_End', 'Upsert', 'Batch_ID', 'CCS1025_S7.PLC_BATCH_NAME', 'summary_ccs1025', 'OnBatchEnd', 'CCS1025_S7.END_BATCH', 60000, 'Seconds', 'Last', 1.0, 0, 1, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO MappingPostAction (Name, TargetTable, RowGroup, TagKey, Value, ValueType, [Order], Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 — reset END_BATCH', 'Batch_Summary', 'summary_ccs1025', 'CCS1025_S7.END_BATCH', '0', 'Bool', 0, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');
