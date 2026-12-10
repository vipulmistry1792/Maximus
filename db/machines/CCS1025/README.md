# CCS1025 — SQL setup

Run **after** the shared schema in `../../shared/`. Order:

1. `01_server.sql` — the PLC connection (S7 enabled, DA disabled)
2. `02_devices_tags_alarms_s7.sql` — device, tags and alarms (native S7)
   *(use `02_devices_tags_alarms_da.sql` instead for an OPC-DA site)*
3. `03_parameters.sql` — recipe parameters, min/max, equipment-settings keys
4. `04_batch_mappings.sql` — batch write pipeline (DataLog + Batch_Summary)
5. `05_write_failure_actions.sql` — write-failure alerting

Or run everything for CCS1025 at once with **`CCS1025_complete_s7.sql`**.

Set the real PLC IP in `01_server.sql` and `02_devices_tags_alarms_*.sql` before go-live.
