# AI Project Modules — Complete Inventory (`e:\Maximus\src`)

All **27 source projects** (excluding `bin`, `obj`, `node_modules`) mapped by responsibility, key classes, and inter-module relationships.

---

## 1. Platform Core & Infrastructure (`net8.0` / `net8.0-windows`)

| Project | Role | Key Types & Entry Points |
|---|---|---|
| `Maximus.Core` | Domain entities, interfaces, security contracts, notifications | `EntityBase`, 30+ entities (`ServerConfiguration`, `DeviceMaster`, `TagMaster`, `TagConfiguration`, `AlarmConfiguration`, `AlarmHistory`, `AuditHistory`, `BatchHistory`, `BatchSummary`, `MeterMaster`, `ShiftMaster`, `ReportTemplate*`, `SiteConfiguration`, `EquipmentProfile`), `IAuditService`, `IReportService`, `IReportTemplateService`, `ICsvTagLogger`, `IRepository<T>`, `IUnitOfWork`, `CcsRoles`, `CcsPermissions`, `NotificationService` |
| `Maximus.Configuration` | Typed configuration options | `CcsOptions` (`ServiceOptions`, `DatabaseOptions`, `PipelineOptions`, `CsvOptions`, `OpcServerOptions`, `BatchSnapshotOptions`), `ConnectionAlarmOptions`, `MachineRecipeOptions`, `CcsSecurityOptions`, `CcsOptionsValidator` |
| `Maximus.Application` | Core application logic & security | `AuditService` (`RecordAsync`, `VerifyChainAsync`), `SecurityAuditService`, `AlarmEvaluator`, `DeadbandFilter`, `MonitoredTagResolver`, `IndustrialWriteAuthorizationService`, `SqlLogger`, `DiagnosticEvents` |
| `Maximus.Infrastructure` | OS/security cross-cutting services | `RbacAuthorizationService`, `SecretProtectionService` (DPAPI + redaction), `CertificateValidationService` |
| `Maximus.Infrastructure.Sql` | EF Core + Dapper SQL Server layer | `CcsDbContext` (31 `DbSet<T>`), `EfRepository<T>`, `SqlConfigurationStore`, `ReportService`, `ReportTemplateService`, `DynamicMappingSink`, `CommonRecipeService`, `AlarmSink`, `TargetTableProvisioner`, `WriteFailureNotifier` |
| `Maximus.Infrastructure.Opc` | Industrial protocol acquisition & writes | `OpcConnectionManager` (`StartAsync`, `ApplyOptionsDiffAsync`, `TryGetLatestValue`, `WriteAuthorizedAsync`, `StopAllAsync`), OPC UA, OPC DA, `S7Provider`, Modbus |
| `Maximus.Infrastructure.Csv` | CSV telemetry persistence | CSV tag writer implementing `ICsvTagLogger` |
| `Maximus.Infrastructure.Logging` | Serilog structured logging | Logging setup & diagnostics helpers |
| `Maximus.Licensing` | Offline license enforcement | `LicenseService` (`Refresh`, `EnsureValid`, `IsFeatureLicensed`) |
| `Maximus.Notifications` | In-process event bus | `NotificationService` (`Publish`) |

---

## 2. Background Runtime & Worker Services (`net8.0-windows`)

| Project | Role | Key Types |
|---|---|---|
| `Maximus.Services` | Reusable `BackgroundService` workers | `OpcCollectorHostedService`, `QueueWriterHostedService`, `StoreForwardHostedService`, `ConfigWatcherHostedService`, `HeartbeatHostedService`, `WatchdogHostedService`, `ConnectionAlarmHostedService`, `EnergyAlertAndReportHostedService` |
| `Maximus.Worker` | Windows Service host | `Program`, `DependencyInjection`, `HandshakeValidatorHostedService`, `IWorkerLeaseCoordinator` |

---

## 3. 21 CFR Part 11 Authentication Suite (`net8.0` / `net48`)

| Project | Role | Key Types |
|---|---|---|
| `Maximus.Auth.Core` | Auth models & policy validators | `UserAccount`, `GroupPermission`, `SecuritySettings`, `AuthenticationResult`, `PasswordHasher`, `PasswordPolicyValidator`, `AccountLockoutService`, `PasswordExpiryService` |
| `Maximus.Auth.Infrastructure` | SQL Auth & WinCC audit trail | `AuthenticationService` (`AuthenticateAsync`, `ChangePasswordAsync`), `UserManagementService` (CRUD users/groups/block/reset), `SecuritySettingsService`, `AuditLoggerService`, `SqlAuthRepository`, `WinCcAuditTrailRepository` |
| `Maximus.Auth.Wpf` | WPF login / e-sign / admin UI | Cross-targeted `net8.0-windows;net48` dialogs |
| `Maximus.Auth.WinCC` | Legacy COM WinCC auth UI | `net48` COM dialogs |

---

## 4. Universal Reporting, AI, Predictive & Digital Twin

| Project | Target(s) | Role | Key Types |
|---|---|---|---|
| `Maximus.Reporting.Engine` | `net8.0-windows;net48` | Shared reporting kernel | `DataSourceRegistry` (`SqlServer`, `Odbc`, `WinCcAlarm`, `WinCcTag`, `Csv`, `RestJson`), `CatalogLoader`, `UniversalReportExecutor`, `DashboardDataExecutor`, `UniversalReportFactory`, `UniversalDynamicReportDocument`, `TemplateImportService`, `AuditChainService`, `SignatureAndSnapshotService`, `LogbookService`, `EnergyAndOeeCalculator`, `DocumentManagementService`, `ReportSchedulerEngine`, `TenantIsolationService`, `PackageBundleService` |
| `Maximus.AI` | `net8.0-windows` | Advisory AI & Vision blueprint | `AiReportingAssistantService` (`SearchReportsByNaturalLanguage`, `SummarizePayloadAsync`, `MarkHumanReviewed`, `GetAuditLog`), `HttpOpenAiCompatibleClient` (`IAiCompletionClient`), `SensitiveDataRedactor`, `VisionTemplateBlueprintExtractor` |
| `Maximus.Predictive` | `net8.0-windows` | Advisory ML/statistical risk engine | `PredictiveAnalyticsEngine` (`DetectSeriesAnomaly`, `EvaluateFailureRisk`, `ForecastProduction`, `MarkReviewed`), `PredictiveModelRegistryService` (`RegisterVersion`, `ValidateModel`, `EvaluateDrift`) |
| `Maximus.DigitalTwin` | `net8.0-windows` | Read-only equipment digital twin | `DigitalTwinService` (`RegisterNode`, `RecordObservedTelemetry`, `UpdateAuxiliaryState`, `GetLiveSnapshot`) |

---

## 5. User Interfaces (Web, Desktop, WinCC)

| Project | Target | Controllers / Entry Points |
|---|---|---|
| `Maximus.ConfigUI` | `net8.0-windows` | **17 MVC Controllers**: `Account`, `Agent`, `Home`, `LiveMonitor`, `Servers`, `Tags`, `Alarms`, `Mappings`, `MappingPostActions`, `WriteFailures`, `Logging`, `Energy`, `Equipment`, `Templates`, `Reporting`, `Snapshot`, `Licensing` + services (`ConfigUiAuthService`, `ConfigUiAgentTools`, `EnergyAnalyticsService`, `TableSchemaService`, `DynamicTableCatalog`, `DesktopSettingsService`, `SfcExcelParserService`, `WinCcTagExportParserService`, `MappingValidator`) |
| `Maximus.Reporting.Web` | `net8.0-windows` | **10 MVC Controllers**: `Reports`, `Dashboards`, `Logbooks`, `Approvals`, `Documents`, `Insights`, `Twin`, `Studio`, `Mobile`, `Admin` + **`ReportingApiController`** + **`AgentApiController`** |
| `Maximus.Reporting.Universal.Desktop` | `net8.0-windows` | `MainForm` + `AiAssistantPanel` (DevExpress Ribbon + `AccordionControl` + `XtraTabControl` + `DocumentViewer` + `.repx` Designer + `.maxpkg` Packager + Embedded AI Chat) |
| `Maximus.Reporting.Desktop` | `net8.0-windows` | Legacy WinForms Batch/Alarm/Audit Viewer (`MainForm`, `ReportFactory`, `BatchReportReader`) |
| `Maximus.Reporting.Universal.WinCC` | `net48` | Unified COM ActiveX control for WinCC `pdlrt.exe` |
| `Maximus.Reporting.WinCC` | `net48` | Legacy Batch COM ActiveX control |
| `Maximus.Reporting.BlenderWinCC` | `net48` | Legacy Blender COM ActiveX control (slated for retirement/compatibility shim) |

---

## 6. Module Dependency Flow for Agent Orchestration

- `Maximus.AI` references `Maximus.Core`, `Maximus.Reporting.Engine`, `Maximus.Predictive`, and `Maximus.DigitalTwin`, providing both the modular `Agent/` runtime (`AutonomousAiAgentService`, `AgentToolRegistry`, `AgentPlanner`, `PromptInjectionGuard`, `AgentConversationStore`, `PendingConfirmationStore`) and the **13 Shared Reporting/Predictive/Twin tools** (`SharedReportingToolFactory`), without polluting `.NET Framework 4.8` WinCC controls.
- `Maximus.ConfigUI` adds its **10 Plant Engineering tools** (`ConfigUiAgentToolFactory`) bound via `IServiceScopeFactory` to `CcsDbContext`, `EnergyAnalyticsService`, `MappingValidator`, `ISecretProtectionService`, and `ILicenseService`, protected by `RbacAuthorizationService` and `SecurityAuditService`.
- `Maximus.Reporting.Web` (`AgentApiController`, `Views/Insights/Index.cshtml`, `Views/Shared/_Layout.cshtml`) and `Maximus.Reporting.Universal.Desktop` (`AiAssistantPanel.cs`, `MainForm.cs`) share `SharedReportingToolFactory` and `AutonomousAiAgentService` in DI.
