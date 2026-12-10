-- CCS.DataService — CCS1025 — write-failure actions
-- Part of the machine-wise SQL tree. See this folder's README.md for run order.

INSERT INTO WriteFailureAction (Name, TargetTable, RowGroup, Machine, Enabled, FailureTagKey, FailureValue, ValueType, ResetTagOnSuccess, ResetValue, ReasonTagKey, ReasonValueType, ReasonMaxLength, RaiseDatabaseAlarm, AlarmClass, Priority, MessageTemplate, RequiresAck, ClearAlarmOnSuccess, WriteEventHistory, RepeatSuppressionSeconds, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 batch header write failure', 'Batch_Summary', 'summary_ccs1025', 'CCS1025', 1, NULL, '1', 'Bool', 1, '0', NULL, 'String', 200, 1, 'Alarm', 16, 'CCS1025 batch header write to Batch_Summary failed for batch {BatchId} — record is missing', 1, 1, 1, 30, '2026-07-27T00:00:00+00:00', 'seed-gen');

INSERT INTO WriteFailureAction (Name, TargetTable, RowGroup, Machine, Enabled, FailureTagKey, FailureValue, ValueType, ResetTagOnSuccess, ResetValue, ReasonTagKey, ReasonValueType, ReasonMaxLength, RaiseDatabaseAlarm, AlarmClass, Priority, MessageTemplate, RequiresAck, ClearAlarmOnSuccess, WriteEventHistory, RepeatSuppressionSeconds, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025 process data write failure', 'DataLog', 'datalog_ccs1025', 'CCS1025', 1, NULL, '1', 'Bool', 1, '0', NULL, 'String', 200, 1, 'Alarm', 16, 'CCS1025 process data write to DataLog failed for batch {BatchId} — record is missing', 1, 1, 1, 30, '2026-07-27T00:00:00+00:00', 'seed-gen');
