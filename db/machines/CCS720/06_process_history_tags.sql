-- CCS.DataService — CCS720 — Process_values archive (TagHistory) selection
-- Marks the cyclically-logged process tags (from the WinCC Process_values archive) so the SQL
-- history sink writes them to TagHistory. Run after 02_devices_tags_alarms_da.sql.
-- The history sink should log only tags where Historize = 1 (see docs/11).

UPDATE TagConfiguration SET Historize = 1
WHERE TagKey IN (
  'CCS720_DA.HFS.Calibrated_Speed_RPM',
  'CCS720_DA.HFS.Output_Current',
  'CCS720_DA.IFS.Calibrated_Speed_RPM',
  'CCS720_DA.IFS.Output_Current',
  'CCS720_DA.Mills.Calibrated_Speed_RPM',
  'CCS720_DA.Mills.Output_Current',
  'CCS720_DA.Roll_Cool_Inlet_Temp',
  'CCS720_DA.Roll_Cool_Outlet_Temp',
  'CCS720_DA.Rolls.Calibrated_Speed_RPM',
  'CCS720_DA.Rolls.Output_Current',
  'CCS720_DA.Rolls_Force.Actual_Rolls_Pressure',
  'CCS720_DA.Rolls_Gap.ACTUAL_PV',
  'CCS720_DA.Rolls_Gap.CONTROL_VALUE',
  'CCS720_DA.Rolls_Gap.SETPOINT',
  'CCS720_DA.VACUUM_DE_AERATION.CONTROL_VALUE',
  'CCS720_DA.VACUUM_DE_AERATION.PROCESS_VALUE',
  'CCS720_DA.VACUUM_DE_AERATION.SETPOINT',
  'CCS720_DA.VFS.Calibrated_Speed_RPM',
  'CCS720_DA.VFS.Output_Current'
);
