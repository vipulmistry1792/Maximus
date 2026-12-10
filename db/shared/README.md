# Shared schema (run once for the whole database)

Run these **once**, in order, before any machine folder — they create every table all
machines share:

1. `01_core_schema_sqlserver.sql` — master / history / audit / report-template tables
2. `02_config_schema.sql` — ConfigUI configuration tables
3. `03_ccs_userarchive.sql` — Batch_Summary, DataLog, Parameters, ParameterMinMax, EquipmentSettings
4. `07_report_signoff_columns.sql` — *optional* batch sign-off date columns
5. `08_global_pharma_dynamic_reporting_schema.sql` — SiteConfiguration, EquipmentProfile, dynamic ReportTemplate sections, charts & signatures
6. `09_seed_global_pharma_and_ccs_templates.sql` — Seeds sites, equipment profiles, and dynamic templates (CCS, Tablet Press, FBD, Blender)

Then run each machine's folder under `../machines/<MACHINE>/`.
