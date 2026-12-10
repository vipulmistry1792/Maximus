# 11 · Database Scripts, Tests & Local Harnesses (`db/`, `tests/`, `*TestHost`)

This guide covers the SQL Server database schema/seed lifecycle, automated test projects, and standalone WinForms/WPF debug hosts.

---

## 1. Database Schema & Seed Scripts (`db\blender\`)

For a brand-new database without a `.bak` restore, run scripts in numeric order (or execute the consolidated `Blank_Database_Setup.sql`):

| Order | Script | Purpose |
| :--- | :--- | :--- |
| 0 | `Blank_Database_Setup.sql` | Full clean database DDL + stored procedures + baseline seed in one file (no sample batches). |
| 1 | `01_core_schema_sqlserver.sql` | Core operational log tables (`TagHistory`, `AlarmHistory`, `AuditHistory`, `BatchHistory`, etc.). |
| 2 | `02_config_schema.sql` | Configuration tables (`ServerConfiguration`, `DeviceMaster`, `TagMaster`, `TagConfiguration`, `TagWriteMapping`, `MappingPostAction`, `LoggingConfiguration`). |
| 3 | `03_ccs_userarchive.sql` | WinCC user archive compatibility tables. |
| 4 | `07_report_signoff_columns.sql` | Adds `Checked_By`, `Approved_By`, timestamps for 21 CFR Part 11 sign-offs. |
| 5 | `08_global_pharma_dynamic_reporting_schema.sql` | Dynamic template tables (`ReportTemplate`, sections, fields, charts). |
| 6 | `09_seed_global_pharma_and_ccs_templates.sql` | Default Global Pharma & CCS report templates. |
| 7 | `10_blender_report_tables.sql` | Blender-specific tables (`Batch_Summary`, `Blender_Stages`, `DataLog_Blender`, `EquipmentSettings`). |
| 8 | `11_seed_blender_sample_data.sql` | Optional sample batches for local report testing. |
| 9 | `12_seed_blender_wincc_tags.sql` | Generated seed of Blender WinCC connections and tags (`BLENDER SCADA TAGExport`). |
| + | `Auth_Schema_And_Procedures_CCS720.sql` | Authentication tables & stored procedures for `Maximus.Auth.*`. |
| + | `Setup_WinCC_Redundancy.sql` | Helper script for redundant WinCC partner configuration. |

*Incremental column patches (`Add_EnableTag_To_TagWriteMapping.sql`, `Add_TriggerEdgeMode_To_TagWriteMapping.sql`, `Add_DataSource_To_ReportTemplateChart.sql`) are included for upgrading older sites.*

---

## 2. Automated Test Suites (`tests\`)

| Test Project | Scope | Run Command |
| :--- | :--- | :--- |
| `tests\Maximus.ProtocolTests` | `OpcProviderFactory` + wire-level TCP/UDP loopback integration tests for `ModbusTcp`, `ModbusRtu`, `EtherNetIp`, `Mqtt`, `Bacnet`, `OpcUa`, `OpcDa`, and `Simulation`. | `dotnet test tests\Maximus.ProtocolTests\Maximus.ProtocolTests.csproj` |
| `tests\Maximus.Auth.Tests` | Auth password policy, hashing, lockout, expiry, repository tests. | `dotnet test tests\Maximus.Auth.Tests\Maximus.Auth.Tests.csproj` |
| `tests\Maximus.UnitTests` | Core & multi-DB unit tests (Pipeline, Deadband, S7Address, Licensing, Audit, DynamicReporting, MultiConditionTriggers, EnergyManagement, MultiDatabaseProviderTests). | `dotnet test tests\Maximus.UnitTests\Maximus.UnitTests.csproj -c Release` |
| `tests\Maximus.IntegrationTests` | SQL / end-to-end integration tests. | `dotnet test tests\Maximus.IntegrationTests\Maximus.IntegrationTests.csproj` |

---

## 3. Standalone Debug Test Hosts

Use these hosts to debug `.NET Framework 4.8` COM controls in Visual Studio without launching WinCC Graphics Designer / WinCC Runtime every edit:
- `Maximus.Reporting.BlenderTestHost` -> Hosts `Maximus.Reporting.BlenderWinCC.CcsReportControl`.
- `Maximus.Reporting.TestHost` -> Hosts `Maximus.Reporting.WinCC.CcsReportControl`.
- `Maximus.Auth.TestHost` -> Hosts `Maximus.Auth.WinCC.CcsAuthControl`.

---

## Developer Quick-Start Workflow

1. **Restore/Prepare DB:** Restore `CCS_Blender.bak` (or run `Blank_Database_Setup.sql`).
2. **Test Protocols Locally Without Hardware:** Run `dotnet test tests\Maximus.ProtocolTests\Maximus.ProtocolTests.csproj` or set `Ccs:Service:SimulationMode = true` in `Maximus.Worker\appsettings.json`.
3. **Run Worker + ConfigUI Side-by-Side:** Start `Maximus.Worker` (`Maximus.DataService.exe`) and `Maximus.ConfigUI`, browse `http://localhost:5000`, and verify hot-reload within 15s via console logs or `:8080/health`.
4. **Package Release Deployment:** Publish `Maximus.Worker` & `Maximus.ConfigUI` (`win-x64 --self-contained true`) and build `Maximus.Reporting.BlenderWinCC` in `Release`.
