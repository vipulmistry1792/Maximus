# CCS720 — SQL setup (OPC DA)

CCS720 is configured for the **OPC DA** protocol (its batch mappings reference `CCS720_DA.*`
tags). Run **after** the shared schema in `../../shared/`. Order:

1. `01_server.sql` — the PLC/OPC-DA connection (set the real DA server + PLC IP)
2. `02_devices_tags_alarms_da.sql` — device, tags and alarms (OPC DA)
   *(an S7 variant, `02_devices_tags_alarms_s7.sql`, is provided if you switch to native S7)*
3. `03_parameters.sql` — recipe parameters + min/max (dictionary for EquipmentSettings)
4. `04_batch_mappings.sql` — script-accurate batch pipeline:
   - `EX_SV` → INSERT `Batch_Summary` (+ post-action `SV_Script_Executed = 1`)
   - `EX_EV` → UPDATE `Batch_Summary` (+ post-action `EV_Script_Executed = 1`)
   - `Datalog_Bit` → INSERT `DataLog` (+ post-action `Datalog_Bit = 0`)
5. `05_write_failure_actions.sql` — write-failure alerting
6. `06_process_history_tags.sql` — marks the Process_values archive tags for TagHistory

Or run everything at once with **`CCS720_complete_da.sql`**.

Notes:
- `EquipmentSettings` Start/End rows are written at runtime by `BatchParameterSnapshotSink`
  (EX_SV → `Start_Value.`, EX_EV → `End_Value.`), not by SQL here.
- Some `Batch_Summary` columns (Product_Name, BMR_No, Area, Batch_Size, Lot_No, the operator user
  names) come from WinCC **internal HMI tags** a headless collector cannot read — they appear as
  `-- TODO` in `04_batch_mappings.sql`. Supply PLC mirror tags or enter them at report sign-off.
