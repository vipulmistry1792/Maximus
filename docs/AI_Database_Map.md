# AI Database Map — Schema & Data Access Inventory (`e:\Maximus`)

> **Discovery Basis**: `CcsDbContext.cs`, `db\shared\`, `db\blender\`, `db\migrations\013..024*.sql`, `db\migrations\Auth_Schema_And_Procedures_CCS720.sql`, `Reporting.Engine` providers.

---

## 1. EF Core `CcsDbContext` Tables (`Maximus.Infrastructure.Sql`)

31 mapped `DbSet<T>` tables:

### A. Acquisition, Mapping & Telemetry Core (`01_core_schema_sqlserver.sql`, `02_config_schema.sql`)
- `ServerConfiguration` (`ServerConfiguration`): OPC UA/DA, S7, Modbus endpoints.
- `DeviceMaster` / `DeviceConfiguration`: logical devices and configuration records.
- `TagMaster` / `TagConfiguration`: tag inventory, engineering units, scaling, deadband.
- `TagWriteMapping`: trigger-driven OPC -> SQL table/column mapping rules (cached in `SqlConfigurationStore`).
- `MappingPostAction`: post-write handshake/reset actions.
- `WriteFailureAction`: dead-letter/retry/alarm actions on failed writes (`Acknowledge`).
- `LoggingConfiguration`: active CSV/SQL logging profile.
- `TagHistory`: time-series numeric/string tag history.
- `AlarmConfiguration` / `AlarmHistory`: configured thresholds (`HighHigh`, `High`, `Low`, `LowLow`, `Deviation`, `BadQuality`, `Bit`) and raised/cleared alarm records.
- `EventHistory` / `CommunicationLog` / `ServiceLog`: operational logs and worker telemetry.
- `AuditHistory`: hash-chained 21 CFR Part 11 audit trail (`AuditService.RecordAsync` / `VerifyChainAsync`).
- `BatchHistory` / `BatchSummary`: batch execution headers (`CheckedBy`, `ApprovedBy`, `LotNo`, `ExecStatus`) and per-device aggregates (`Min`/`Max`/`Avg`).
- `StoreForwardQueue` / `DeadLetterQueue`: offline buffering and failed batch dispatch storage.

### B. Reporting, Multi-Site & Energy (`08_global_pharma_dynamic_reporting_schema.sql`, Energy entities)
- `SiteConfiguration` / `EquipmentProfile`: site & machine metadata, logos, format bindings.
- `ReportTemplate` / `ReportTemplateSection` / `ReportTemplateField` / `ReportTemplateChart` / `ReportTemplateChartSeries`: revisioned dynamic report definitions.
- `ReportSignatureWorkflow`: configurable multi-step approval roles.
- `MeterMaster` / `MeterParameterProfile` / `ShiftMaster`: EMS energy meters, parameter profiles, and factory shifts.

---

## 2. Operational & Process Archive Tables (`03_ccs_userarchive.sql`, `10_blender_report_tables.sql`)

Accessed via Dapper / `SqlClient` (`ReportService`, `BatchReportReader`, `DynamicMappingSink`, `CommonRecipeService`, `EnergyAnalyticsService`):
- `Batch_Summary`, `DataLog`, `DataLog_Blender`, `Blender_Stages`
- `Parameters`, `ParameterMinMax`, `EquipmentSettings`

---

## 3. Enterprise Universal Reporting Migrations (`db\migrations\013..024*.sql`)

| Migration | Tables Added |
|---|---|
| `013_multi_report_and_datasource_schema.sql` | `ReportDataSource`, `ReportDefinition`, `DashboardDefinition`, `LogbookEntries` |
| `014_organization_multisite_schema.sql` | `Organization`, `Company`, `Department`, `UserSiteAccess` |
| `015_security_and_compliance_schema.sql` | `ReportApprovedSnapshot`, `ValidationEvidence` |
| `016_workflow_and_signature_schema.sql` | `ReportApprovalInstance`, `ReportSignatureRecord` |
| `017_scheduler_schema.sql` | `ReportSchedule`, `ReportScheduleRunLog` |
| `018_energy_oee_schema.sql` | `EnergyReadings`, `OeeProductionRun`, `KpiFormulaRevision` |
| `019_document_management_schema.sql` | `ControlledDocument`, `DocumentAccessAudit` |
| `020_digital_twin_schema.sql` | `DigitalTwinNode`, `DigitalTwinTagBinding` |
| `021_ai_and_predictive_schema.sql` | `AiProviderConfiguration`, `AiUsageAuditLog`, `PredictiveModelRegistry`, `PredictiveAdvisoryAlert` |
| `022_mobile_and_notification_schema.sql` | `MobileDeviceRegistration`, `NotificationDispatch` |
| `023_backup_package_schema.sql` | `ConfigPackageHistory` |
| `024_indexes_and_performance.sql` | Nonclustered query performance indexes |

---

## 4. 21 CFR Part 11 Auth Tables & Stored Procedures (`Auth_Schema_And_Procedures_CCS720.sql`)

Accessed strictly via `SqlAuthRepository` (`Maximus.Auth.Infrastructure`):
- **Tables**: `SecuritySettings`, `UserAccounts`, `PasswordHistory`, `AuditLog`
- **Stored Procedures**: `usp_GetSecuritySettings`, `usp_UpdateSecuritySettings`, `usp_LogAudit`, `usp_GetAuditLogs`, `usp_GetUserForAuthentication`, `usp_RecordLoginSuccess`, `usp_RecordLoginFailure`, `usp_UpgradePasswordHash`, `usp_ChangePassword`, `usp_GetPasswordHistory`, `usp_GetUsers`, `usp_CreateUser`, `usp_UpdateUser`, `usp_DeleteUser`, `usp_GetGroupPermissions`, `usp_CreateGroup`, `usp_UpdateGroup`, `usp_DeleteGroup`, `usp_ResetUserPassword`, `LOGIN_CHECK`.

---

## 5. Multi-DataSource Providers (`Maximus.Reporting.Engine\Data\Providers`)

- `SqlServerDataSourceProvider`: parameterized T-SQL + read-only validation (`ReadOnlySqlValidator`).
- `OdbcDataSourceProvider`: external ODBC RDBMS (PostgreSQL, MySQL, Oracle, SQLite via ODBC DSN/driver).
- `WinCcAlarmArchiveProvider` / `WinCcTagArchiveProvider`: WinCC archive tables.
- `CsvFolderDataSourceProvider` / `RestJsonDataSourceProvider`: file/REST tabular ingestion.
- **Agent Rule**: Every DB read/write initiated by the AI Agent **MUST** go through validated existing repositories, `CcsDbContext`, `IDataSourceRegistry` (`ReadOnlySqlValidator`), `SqlAuthRepository`, or `ReportService`/`IUnitOfWork` — **never** arbitrary raw SQL strings from LLM prompts.
