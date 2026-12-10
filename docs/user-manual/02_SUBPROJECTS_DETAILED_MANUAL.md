# Maximus — Complete Software User Manual
## Part 2: Sub-Project & Module Wise Detailed Documentation

---

## 5. Sub-Project Wise Detailed Documentation

Each of the 20 sub-projects is documented below across its purpose, users, features, modules, connections, data, inputs/outputs, and workflow.

---

### Sub-Project 01: `Maximus.Core` (.NET 8 Class Library)
1. **What is it?** The central domain and contract library with zero external infrastructure dependencies.
2. **Why is it used?** Keeps business entities, RBAC definitions, and interfaces clean and shared across Worker, ConfigUI, and Infrastructure.
3. **Main Purpose:** Define domain entities (`ServerConfiguration`, `TagMaster`, `TagWriteMapping`, `MappingPostAction`, `AlarmConfiguration`, `MeterMaster`, `ShiftMaster`, `MeterParameterProfile`, etc.), `TagReading`, `CcsRoles`, `CcsPermissions`, and abstractions (`IConfigurationStore`, `ITagDataSink`, `ITagWriter`, `IWorkerLeaseCoordinator`).
4. **Who uses it?** Referenced internally by all .NET 8 projects.
5. **Features:** Domain entities, RBAC role/permission constants (`CcsRoles`, `CcsPermissions`), multi-condition models (`MappingCondition`, `TriggerDiagnosticSnapshot`), notification contracts.
6. **Modules/Sub-Modules:** `Abstractions`, `Domain/Entities`, `Enums`, `Notifications`, `Security`.
7. **Connections:** Bottom-most dependency of `Maximus.Application`, `Maximus.Infrastructure*`, `Maximus.Services`, `Maximus.Worker`, and `Maximus.ConfigUI`.
8. **Data Managed:** In-memory representations of all configuration and telemetry records.
9. **Inputs/Outputs:** Takes no external I/O; outputs strongly typed models and contracts.
10. **Workflow:** Instantiated whenever any service, UI controller, or driver creates or passes tag readings, mappings, or security contexts.

---

### Sub-Project 02: `Maximus.Configuration` (.NET 8 Class Library)
1. **What is it?** Strongly typed configuration options library.
2. **Why is it used?** Binds `appsettings.json` `"Ccs"` section safely on startup.
3. **Main Purpose:** Configure service identity, database provider, pipeline batching/retry/store-and-forward, High Availability (`EnableLeaderElection`), and Energy Management (`EnableEnergyManagement`).
4. **Who uses it?** System administrators during deployment; `Maximus.Worker` and `Maximus.ConfigUI` at runtime.
5. **Features:** `ServiceOptions`, `DatabaseOptions`, `PipelineOptions`, `CsvOptions`, `OpcServerOptions`, `DeviceOptions`, `TagOptions`.
6. **Modules:** `CcsOptions.cs`, `OpcServerOptions.cs`, validation helpers.
7. **Connections:** Injected via `IOptions<CcsOptions>` / `CcsOptions` into `Maximus.Worker`, `Maximus.ConfigUI`, `Maximus.Services`, and `Maximus.Infrastructure*`.
8. **Data Managed:** Runtime settings (`HealthPort`, `BatchSize`, `BatchFlushIntervalMs`, `EnableEnergyManagement`, `EnableLeaderElection`, `ConnectionString`).
9. **Inputs/Outputs:** Reads `appsettings.json` / environment variables; outputs validated options objects.
10. **Workflow:** Loaded at application startup before DB connections or OPC drivers start.

---

### Sub-Project 03: `Maximus.Application` (.NET 8 Class Library)
1. **What is it?** The core application processing pipeline.
2. **Why is it used?** Coordinates batch dispatching, alarm evaluation, audit logging, and reporting services independent of SQL/OPC specifics.
3. **Main Purpose:** Route incoming `TagReading` batches from `QueueWriterHostedService` to every registered `ITagDataSink` (`CsvTagLogger`, `AlarmSink`, `DynamicMappingSink`, `CommonRecipeService`).
4. **Who uses it?** `Maximus.Services` and `Maximus.Worker`.
5. **Features:** `BatchDispatcher` (with `IReplayExcludedSink` replay safety), `AlarmEvaluator`, `AuditService`, `ReportService`.
6. **Modules:** `Pipeline`, `Alarms`, `Audit`, `Reporting`.
7. **Connections:** Calls `ITagDataSink`, `IMetrics`, `ResiliencePolicyFactory`, and `IStoreForwardStore`.
8. **Data Managed:** Batches of `TagReading`, evaluated alarm transitions, audit events.
9. **Inputs/Outputs:** Input: arrays of `TagReading`; Output: SQL/CSV sink writes and offline store-and-forward buffering on failure.
10. **Workflow:** `QueueWriterHostedService` dequeues readings -> calls `BatchDispatcher.DispatchAsync(...)` -> executes sinks under Polly resilience; if a durable SQL sink fails, queues the batch to `StoreForwardStore`.

---

### Sub-Project 04: `Maximus.Infrastructure` (.NET 8 Class Library)
1. **What is it?** Cross-cutting infrastructure utilities.
2. **Why is it used?** Provides bounded queuing, Polly retry/circuit-breaker policies, metrics (`CcsMetrics`), DPAPI/secret protection, certificate validation, and write authorization.
3. **Main Purpose:** Keep the ingestion pipeline fast, resilient, and secure under load or DB outages.
4. **Who uses it?** `Maximus.Worker`, `Maximus.ConfigUI`, `Maximus.Application`.
5. **Features:** `BackgroundTaskQueue`, `ResiliencePolicyFactory`, `PipelineHealthCheck`, `RbacAuthorizationService`, `IndustrialWriteAuthorizationService`, `CertificateValidationService`, `SecretProtectionService`.
6. **Modules:** `Queueing`, `Resilience`, `Metrics`, `Security`.
7. **Connections:** Shared by `Maximus.Application`, `Maximus.Infrastructure.Opc`, `Maximus.Worker`, `Maximus.ConfigUI`.
8. **Data Managed:** Bounded memory queue of readings, Prometheus counters/histograms, certificate trust checks.
9. **Inputs/Outputs:** Enqueues/dequeues `TagReading`; outputs Prometheus metrics and authorization allow/deny decisions.
10. **Workflow:** `OpcConnectionManager` pushes readings into `BackgroundTaskQueue`; `QueueWriterHostedService` drains batches using `ResiliencePolicyFactory`.

---

### Sub-Project 05: `Maximus.Infrastructure.Csv` (.NET 8 Windows)
1. **What is it?** High-speed CSV tag data logger.
2. **Why is it used?** Writes local CSV backups of tag readings when configured (`Csv:Enabled = true`).
3. **Main Purpose:** Provide lightweight file-based historization with daily rotation and CSV formula-injection neutralization.
4. **Who uses it?** `Maximus.Worker` (`BatchDispatcher` fan-out).
5. **Features:** `CsvTagLogger` (`ITagDataSink`, `IReplayExcludedSink`), date-stamped files, formula sanitization (`=`, `+`, `-`, `@`).
6. **Inputs/Outputs:** Input: `TagReading` batches; Output: `.csv` files in configured directory.

---

### Sub-Project 06: `Maximus.Infrastructure.Logging` (.NET 8 Windows)
1. **What is it?** Centralized Serilog logging and secret-redaction library.
2. **Why is it used?** Captures diagnostic logs cleanly while preventing passwords, tokens, or connection strings from leaking into log files.
3. **Main Purpose:** Configure rolling file + console logging with redaction enrichers.

---

### Sub-Project 07: `Maximus.Infrastructure.Opc` (.NET 8 Windows)
1. **What is it?** The industrial protocol acquisition & write engine.
2. **Why is it used?** Connects to shop-floor hardware and exposes unified read/subscribe/write/browse APIs.
3. **Main Purpose:** Manage **9 industrial protocols** concurrently via `OpcConnectionManager`:
   - **Siemens S7** (`s7://ip?rack=0&slot=2`)
   - **OPC UA** (`opc.tcp://host:4840`)
   - **OPC DA** (COM/DCOM ProgID on Windows STA thread)
   - **Modbus TCP** (`modbustcp://host:502`)
   - **Modbus RTU & RTU-over-TCP** (`modbusrtu://COM3` or `rtutcp://ip:502`)
   - **EtherNet/IP** (`enip://ip:44818`)
   - **MQTT v3.1.1** (`mqtt://` or `mqtts://`)
   - **BACnet/IP** (`bacnet://ip:47808`)
   - **Simulation** (`sim://...`)
4. **Features:** Bounded parallel startup (`maxStartupConcurrency`), STA thread safety for OPC DA, primary/failover endpoints, deadband filtering (`DeadbandFilter`), zero-downtime differential hot-reload (`ApplyOptionsDiffAsync`), live in-memory snapshot (`GetLatestValuesSnapshot`), and `IIndustrialWriteAuthorizationService` write gating.
5. **Inputs/Outputs:** Reads PLC/device tags -> outputs `TagReading` into `BackgroundTaskQueue`; accepts `WriteTagAsync` requests for post-actions and failure bits.

---

### Sub-Project 08: `Maximus.Infrastructure.Sql` (.NET 8 Class Library)
1. **What is it?** The database persistence, dynamic table provisioning, and batch-mapping sink engine.
2. **Why is it used?** Persists configuration, historical logs, alarms, and dynamic batch/energy tables into SQL Server (and SQLite for tests/lightweight installs).
3. **Main Purpose:**
   - `CcsDbContext` + `CcsDbContextFactory` (EF Core with `EnableRetryOnFailure`).
   - `DynamicMappingSink`: Combines `TagWriteMapping` rows sharing `(TargetTable, RowGroup)` into single `INSERT`/`UPDATE`/`UPSERT` rows using `OnChange`, `OnInterval`, `OnTrigger`, or `OnBatchEnd`, multi-condition `AND`/`OR` gates, `DwellMs`, `CooldownMs`, `HeartbeatIntervalMs`, `SuppressStartupEdge`, `IdempotencyColumns`, `MappingPostAction` write-backs, and `WriteFailureAction` fault alarms.
   - `TargetTableProvisioner`: Dynamically creates and extends target tables (`Batch_Data_*`, `Meter_*`, `Daily_Meter_Summary`) from `TagWriteMapping`.
   - `DatabaseSchemaHealer`: Idempotently upgrades columns and creates optional `MeterMaster`, `ShiftMaster`, `MeterParameterProfile` tables when EMS is enabled.
   - `StoreForwardStore`: Buffers failed SQL batches locally and replays them cleanly.
   - `SqlWorkerLeaseCoordinator`: Optional SQL-lease leader election for Active/Standby Worker failover.

---

### Sub-Project 09: `Maximus.Licensing` (.NET 8 Class Library)
1. **What is it?** Cryptographic Ed25519 software licensing engine.
2. **Why is it used?** Protects software editions, machine binding, and expiry dates.
3. **Who uses it?** `Maximus.Worker` (enforces startup license check if `Enforce = true`) and `Maximus.ConfigUI` (`/Licensing` status page).

---

### Sub-Project 10: `Maximus.Notifications` (.NET 8 Class Library)
1. **What is it?** Notification hub (`INotificationService` / `NotificationHub`) dispatching system, write-failure, and EMS alerts.

---

### Sub-Project 11: `Maximus.Services` (.NET 8 Windows)
1. **What is it?** Collection of .NET `BackgroundService` hosts powering `Maximus.Worker`:
   - `OpcCollectorHostedService` (initial startup + HA leader lease loop + file hot-reload)
   - `ConfigWatcherHostedService` (polls DB change stamp every 15s and calls `ApplyOptionsDiffAsync`)
   - `QueueWriterHostedService` (drains `BackgroundTaskQueue` into `BatchDispatcher`)
   - `StoreForwardHostedService` (replays offline batches every 10s with `isReplay: true`)
   - `HeartbeatHostedService` & `WatchdogHostedService`
   - `ConnectionAlarmHostedService` (monitors device status and drives fault bits)
   - `EnergyAlertAndReportHostedService` (runs when `EnableEnergyManagement = true` for PF/Overload alerts and scheduled daily CSV reports)

---

### Sub-Project 12: `Maximus.Worker` (.NET 8 Windows Service)
1. **What is it?** The headless Windows Service (`Maximus.DataService.exe`) that runs 24/7 on the server.
2. **Main Purpose:** Hosts all `Maximus.Services` background workers plus an embedded HTTP diagnostics server exposing `/health/live`, `/health/ready`, `/metrics` (Prometheus), and `/live/snapshot` (loopback live device statuses, tag values, HA role, and trigger diagnostics).

---

### Sub-Project 13: `Maximus.ConfigUI` (.NET 8 ASP.NET Core MVC)
1. **What is it?** The web-based Administration, Engineering, and Live Monitoring Portal.
2. **Who uses it?** `SuperAdmin`, `SystemAdmin`, `Engineer`, `Operator`, `Maintenance`, `Viewer`, `Auditor` (governed by RBAC policies).
3. **Main Purpose:** Provides 16 MVC controllers covering Dashboard, Live Monitor (SSE stream + Trigger Diagnostics), Protocol Servers, Tags (+ WinCC TXT/XLSX Import & OPC Browser), Alarms, Data Mapping (Single, Batch + Post Actions + Dry-Run Preview + Multi-Condition Rules, Validate), Logging, Write Failures, Equipment & Sites, Report Templates, Reporting Hub, Configuration Snapshot Export/Import, Energy EMS (feature-gated), and Licensing.

---

### Sub-Projects 14 & 15: `Maximus.Reporting.WinCC` & `Maximus.Reporting.BlenderWinCC` (.NET Framework 4.8)
1. **What are they?** DevExpress 22.2 ActiveX/COM UserControls (`CcsReportControl`) built specifically for embedding inside **Siemens WinCC Explorer V7.5 / V8** graphics screens (`System.Data.SqlClient`, `RegAsm.exe /codebase /tlb`).
2. **Who uses them?** Operators, Supervisors, QA Reviewers, and Engineers inside WinCC.
3. **Main Purpose:** View, filter, preview, sign off (electronic signature), print, and export **Batch Reports** (with Machine Serial Number in the repeating header), **Alarm Reports**, and **Audit Trail Reports**, customize `.repx` layouts in the password-protected Report Designer, and configure all settings via the **INI Config Editor Form** (`IniConfigEditorForm`, including showing/hiding Batch, Alarm, and Audit tabs).

---

### Sub-Project 16: `Maximus.Reporting.Desktop` (.NET 8 Windows Forms)
1. **What is it?** Standalone desktop reporting application (`MainForm`) with the same DevExpress Batch, Alarm, Audit, Dynamic Template, and E-Signature reporting capabilities without requiring WinCC Explorer.

---

### Sub-Projects 17–20: `Maximus.Auth.Core`, `Maximus.Auth.Infrastructure`, `Maximus.Auth.Wpf`, `Maximus.Auth.WinCC`
1. **What are they?** The 21 CFR Part 11-oriented User Authentication, Session, Group Permission, Password Policy, and Audit Trail suite.
2. **Who uses them?** Operators (Login/Logout/Change Password), Supervisors, and Security Administrators (User Management, Group Permissions, Security Settings, Active Sessions, Audit Log).
3. **`Maximus.Auth.Wpf`** targets .NET 8 WPF MVVM; **`Maximus.Auth.WinCC`** targets .NET Framework 4.8 DevExpress ActiveX/COM controls for WinCC Explorer.

---

## 6. Module Wise Documentation Summary

| Module # | Functional Area | Primary Projects |
|---|---|---|
| 01 | Domain & Security Contracts | `Maximus.Core` |
| 02 | Options & Validation | `Maximus.Configuration` |
| 03 | Pipeline, Alarms, Audit, Reporting App | `Maximus.Application` |
| 04 | Queue, Resilience, Licensing, CSV, Logging, Notifications | `Maximus.Infrastructure*`, `Maximus.Licensing`, `Maximus.Notifications` |
| 05 | 9 Industrial OT Protocol Drivers & Live Cache | `Maximus.Infrastructure.Opc` |
| 06 | SQL Persistence, Dynamic Mapping Sink, Schema Healer | `Maximus.Infrastructure.Sql` |
| 07 | 24/7 Background Service Host & HA Failover | `Maximus.Services`, `Maximus.Worker` |
| 08 | Web Admin & Engineering Portal (16 Controllers) | `Maximus.ConfigUI` |
| 09 | WinCC COM & Desktop DevExpress Reporting | `Maximus.Reporting.WinCC`, `Maximus.Reporting.BlenderWinCC`, `Maximus.Reporting.Desktop` |
| 10 | 21 CFR Part 11 Auth (WPF & WinCC COM) | `Maximus.Auth.Core`, `Maximus.Auth.Infrastructure`, `Maximus.Auth.Wpf`, `Maximus.Auth.WinCC` |
| 11 | Automated Quality & Security Verification | `tests/*` (5 test projects) |
