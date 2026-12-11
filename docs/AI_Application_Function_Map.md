# AI Application Function Map — Dynamic Capability Registry (`e:\Maximus`)

> **Discovery Rule**: Every capability below maps directly to an observed C# class/method or controller action in `e:\Maximus\src`. Operations requiring write, config mutation, delete, PLC write, or Part 11 signature are tagged with mandatory **Permission** and **Confirmation Gate** requirements.

---

## 1. Monitoring, Diagnostics & Live Data

| Capability ID | Category | Real C# Entry Point | Permission / Policy | Confirmation |
|---|---|---|---|---|
| `monitor.dashboard_stats` | Read | `ConfigUI.Controllers.HomeController.Index()` | `CcsAuthPolicies.View` | No |
| `monitor.live_snapshot` | Read | `ConfigUI.Controllers.LiveMonitorController.Snapshot(q, serverId, quality)` | `CcsAuthPolicies.View` (`Tags.Read`) | No |
| `alarms.list_config` | Read | `ConfigUI.Controllers.AlarmsController.Index()` | `CcsAuthPolicies.View` (`Alarms.View`) | No |
| `alarms.active_feed` | Read | `ConfigUI.Controllers.AlarmsController.Active()` | `CcsAuthPolicies.View` (`Alarms.View`) | No |
| `write_failures.list` | Read | `ConfigUI.Controllers.WriteFailuresController.Index()` | `CcsAuthPolicies.View` | No |
| `write_failures.acknowledge` | Approve/Update | `ConfigUI.Controllers.WriteFailuresController.Acknowledge(id, reason)` | `CcsAuthPolicies.Engineering` | **Yes** |
| `twin.tree` | Read | `ReportingApiController.GetDigitalTwinTree(DigitalTwinService)` | Authenticated Viewer+ | No |
| `twin.live_state` | Read | `DigitalTwinService.GetLiveSnapshot(twinKey, utcNow)` / `GET /api/twin/{twinKey}/state` | Authenticated Viewer+ | No |
| `twin.playback` | Read | `ReportingApiController.GetDigitalTwinPlayback(twinKey, ...)` | Authenticated Viewer+ | No |

---

## 2. Reports, DataSources, Dashboards & Logbooks

| Capability ID | Category | Real C# Entry Point | Permission / Policy | Confirmation |
|---|---|---|---|---|
| `reports.catalog_list` | Search/Read | `CatalogLoader` / `GET /api/reports/catalog` | `Reports.View` | No |
| `reports.nl_search` | Search | `AiReportingAssistantService.SearchReportsByNaturalLanguage(query, catalog, user)` / `GET /api/ai/search` | `Reports.View` | No |
| `reports.datasources_list` | Read | `IDataSourceRegistry` / `GET /api/datasources` | `Reports.View` + `TenantIsolationService` | No |
| `reports.datasource_test` | Process | `ReportingApiController.TestDataSource(key)` | `Configuration.View` | No |
| `reports.schema_tables` | Read | `ReportingApiController.DiscoverTables(key)` / `TableSchemaService` | `Configuration.View` | No |
| `reports.schema_columns` | Read | `ReportingApiController.DiscoverColumns(key, table)` | `Configuration.View` | No |
| `reports.query_list` | Search/Filter | `UniversalReportExecutor` / `POST /api/reports/{key}/query` | `Reports.View` + Tenant Check | No |
| `reports.generate_payload` | Generate Report | `UniversalReportExecutor` / `POST /api/reports/{key}/payload` (or legacy `ReportService.GenerateAsync`) | `Reports.View` + Tenant Check | No |
| `reports.export` | Export | `UniversalReportFactory` / `POST /api/reports/{key}/export` (PDF/A, Excel, `.repx`, `.xsd`) | `Reports.Export` + Tenant Check | No |
| `reports.summarize` | Calculate/AI | `AiReportingAssistantService.SummarizePayloadAsync(payload, user)` / `POST /api/ai/summarize/{key}` | `Reports.View` | No |
| `reports.sign_approve` | Approve | `SignatureAndSnapshotService.ApplySignature` + `LockApprovedSnapshot` / `POST /api/reports/{key}/sign` | `Reports.Export` + Explicit Signer Credentials | **Yes (Dual/Reason)** |
| `dashboards.list` | Read | `GET /api/dashboards` | `Reports.View` | No |
| `dashboards.execute` | Calculate | `DashboardDataExecutor` / `POST /api/dashboards/execute` | `Reports.View` | No |
| `logbooks.add_entry` | Create | `LogbookService` / `POST /api/logbooks/{key}/entries` | Engineering/Operator + Tenant Check | **Yes** |
| `templates.list` | Read | `ReportTemplateService.ListAsync(recipeType)` / `TemplatesController.Index()` | `CcsAuthPolicies.View` | No |
| `templates.save` | Create/Update | `ReportTemplateService.SaveAsync(dto, modifiedBy)` / `TemplatesController.Save(model)` | `CcsAuthPolicies.Engineering` | **Yes** |
| `templates.clone` | Create | `TemplatesController.Clone(id, newKey)` | `CcsAuthPolicies.Engineering` | **Yes** |
| `templates.import_sample` | Import | `TemplateImportService` / `POST /api/studio/import-sample` (Excel/PDF/Image) | Engineering / Studio | **Yes (Review Draft)** |

---

## 3. Energy, OEE, Predictive & Compliance

| Capability ID | Category | Real C# Entry Point | Permission / Policy | Confirmation |
|---|---|---|---|---|
| `energy.analytics_view` | Calculate/Read | `EnergyAnalyticsService` / `ConfigUI.Controllers.EnergyController.Analytics(...)` | `CcsAuthPolicies.View` | No |
| `energy.analytics_export` | Export | `EnergyController.ExportAnalyticsCsv(...)` | `Reports.Export` / View | No |
| `energy.meters_manage` | Create/Delete | `EnergyController.SaveMeter(...)`, `DeleteMeter(...)`, `AutoProvisionFleet(...)`, `ImportMetersCsv(...)` | `CcsAuthPolicies.Engineering` | **Yes** |
| `energy.shifts_manage` | Create/Delete | `EnergyController.SaveShift(...)`, `DeleteShift(...)` | `CcsAuthPolicies.Engineering` | **Yes** |
| `analytics.oee_calculate` | Calculate | `EnergyAndOeeCalculator` / `POST /api/analytics/oee` | `Reports.View` | No |
| `predictive.risk_eval` | Calculate | `PredictiveAnalyticsEngine.EvaluateFailureRisk` / `DetectSeriesAnomaly` / `ForecastProduction` / `POST /api/predictive/risk` | `Reports.View` | No |
| `compliance.verify_audit` | Verify | `AuditService.VerifyChainAsync` / `AuditChainService` / `GET /api/compliance/verify-audit` | `Audit.View` | No |
| `documents.list_download` | Read/Export | `DocumentManagementService` / `GET /api/documents`, `GET /api/documents/{key}/download` | Authenticated + Site Check | No |
| `documents.approve` | Approve | `DocumentManagementService.ApproveAndMakeEffective` / `POST /api/documents/{key}/approve` | Quality/Engineering/Admin | **Yes** |
| `scheduler.run_now` | Process | `ReportSchedulerEngine` / `POST /api/scheduler/run-now` | Engineering/Admin | **Yes** |

---

## 4. OPC / Acquisition Configuration & Security (ConfigUI + Auth)

| Capability ID | Category | Real C# Entry Point | Permission / Policy | Confirmation |
|---|---|---|---|---|
| `config.servers_manage` | Read/CRUD | `ServersController`: `Index`, `Save`, `Toggle`, `Delete` | View / `Engineering` | **Yes (Save/Toggle/Delete)** |
| `config.tags_search_export` | Search/Export | `TagsController`: `Index`, `ExportCsv`, `GetBrowseServers`, `BrowseNodes` | View / `Engineering` | No |
| `config.tags_mutate` | CRUD/Import | `TagsController`: `Save`, `Delete`, `Toggle`, `ImportCsv`, `BatchImportTags`, `ImportWinCcCommit` | `CcsAuthPolicies.Engineering` | **Yes** |
| `config.mappings_read_dryrun` | Read/Validate | `MappingsController`: `Index`, `Validate`, `GetTableColumns`, `LoadRowGroup`, `DryRunPreview` | `CcsAuthPolicies.View` | No |
| `config.mappings_save` | Create/Update/Delete | `MappingsController`: `Save`, `Delete`, `BatchSave` | `CcsAuthPolicies.Engineering` | **Yes** |
| `config.equipment_sites` | CRUD | `EquipmentController`: `Index`, `Save`, `SaveSite` | View / `Engineering` | **Yes (Save)** |
| `config.snapshot_export` | Export | `SnapshotController.Export()` / `GET /api/studio/package/export` | `Engineering` | No |
| `config.snapshot_import` | Import | `SnapshotController.Import(...)` / `POST /api/studio/package/import` | `Engineering` | **Yes** |
| `auth.users_read` | Read | `UserManagementService.GetUsersAsync(search)` / `GetGroupsAsync()` | `Users.View` | No |
| `auth.users_manage` | Create/Update/Delete | `UserManagementService`: `CreateUserAsync`, `UpdateUserAsync`, `ResetPasswordAsync`, `ToggleBlockUserAsync`, `DeleteUserAsync`, `CreateGroupAsync`, `UpdateGroupAsync` | `Users.Create/Update/Disable`, `Roles.Manage` | **Yes (High Risk)** |
| `opc.authorized_write` | Process (PLC) | `OpcConnectionManager.WriteAuthorizedAsync` via `IndustrialWriteAuthorizationService` | `Tags.Write` + `PLC.Write` + 10-gate check | **Strictly Out-of-Scope / Explicit Dual Confirmation** |

> **Critical Exclusion**: Direct PLC writes (`opc.authorized_write`), password/security policy edits (`auth.users_manage`), and GMP batch approvals (`reports.sign_approve`) must NEVER be auto-executed silently by the AI Agent; read/analysis operations run immediately once authorized, while any state-changing mutation requires explicit human confirmation (and GMP e-signatures require interactive user credential re-entry outside AI autonomy).

---

## 5. Registered Runtime AI Agent Tool Map (Implemented)

* **Shared Suite (`Maximus.AI.Tools.SharedReportingToolFactory`, 13 tools)**:
  * `reports.search`, `reports.query_records`, `reports.generate_and_summarize`, `reports.export_document`
  * `datasources.inspect_schema`, `dashboards.get_kpis`, `analytics.calculate_oee`
  * `predictive.evaluate_risk`, `twin.get_live_state`, `compliance.verify_audit_chain`, `documents.list_controlled`
  * Confirmed mutations: `logbooks.create_entry`, `scheduler.trigger_job`
* **ConfigUI Engineering Suite (`Maximus.ConfigUI.Services.ConfigUiAgentToolFactory`, 10 tools)**:
  * `config.list_servers`, `config.search_tags`, `alarms.get_active`, `write_failures.diagnose`
  * `monitor.live_tags`, `analytics.energy_summary`, `templates.list_configured`, `config.validate_mappings`
  * Confirmed mutations: `config.acknowledge_write_failure`, `config.toggle_tag_enabled`
