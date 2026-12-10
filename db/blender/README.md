# CCS.DataService — Blender Core & Database SQL

Self-contained collection of all core schema, configuration, reporting, migration, and database setup SQL scripts for Blender deployments.

## Contents

### Turnkey Blank Database Setup
- `Blank_Database_Setup.sql` — Creates the `[OmniBatch_DataService]` database (customizable at the top of the script) with all 28 core platform, configuration, UserArchive-equivalent, and dynamic reporting tables without Fitzpatrick-specific hardware seeds.

### Step-by-Step Core & Reporting Schema (run in order on an existing database)
1. `01_core_schema_sqlserver.sql` — Core master, history, audit, and report-template tables.
2. `02_config_schema.sql` — Configuration tables used by `CCS.ConfigUI`.
3. `03_ccs_userarchive.sql` — `Batch_Summary`, `DataLog`, `Parameters`, `ParameterMinMax`, and `EquipmentSettings` tables.
4. `07_report_signoff_columns.sql` — Optional batch sign-off date columns (`CheckedDateUtc`, `ApprovedDateUtc` on `BatchHistory`).
5. `08_global_pharma_dynamic_reporting_schema.sql` — Multi-site, equipment profile (`EquipmentProfile`), and dynamic reporting template tables.
6. `09_seed_global_pharma_and_ccs_templates.sql` — Seeds site configuration, equipment profiles (including `BLND-01` Bin Blender), and dynamic report templates.
7. `10_blender_report_tables.sql` — Extends `Batch_Summary` with Blender header fields and creates `Blender_Stages` and `DataLog_Blender`.
8. `11_seed_blender_sample_data.sql` — Optional idempotent sample data for both `ProductionReport` (batch `TRAIL`) and `IbcBlender` (batch `30D0281`).

### Migrations, Auth & Redundancy
- `Add_DataSource_To_ReportTemplateChart.sql` — Adds `DataSource` column to `dbo.ReportTemplateChart`.
- `Add_EnableTag_To_TagWriteMapping.sql` — Adds `EnableTagKey` and `EnableTagValue` columns to `dbo.TagWriteMapping`.
- `Auth_Schema_And_Procedures_CCS720.sql` — User authentication, password policy, lockout, and audit trail tables/stored procedures (update the `USE [...]` database name at the top if targeting a different database).
- `Setup_WinCC_Redundancy.sql` — Configures WinCC SCADA redundant server pair tags/mappings and dual-CPU failover settings.
