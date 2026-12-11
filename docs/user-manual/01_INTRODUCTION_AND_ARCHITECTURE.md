# Maximus — Complete Software User Manual
## Part 1: Introduction, Overview, Architecture & Project List

---

## 1. Software Introduction

**Maximus** is an enterprise industrial automation, data acquisition, historian, electronic-record reporting, and 21 CFR Part 11 user authentication platform built on Microsoft .NET 8 and .NET Framework 4.8.

It connects shop-floor control systems—including **Siemens S7 PLCs, OPC UA servers, legacy WinCC/Kepware OPC DA servers, Modbus TCP/RTU gateways, EtherNet/IP PLCs, MQTT brokers, and BACnet/IP controllers**—to **Microsoft SQL Server, PostgreSQL, MySQL/MariaDB, Oracle, or SQLite** across the data access, schema healing, HA lease, and ConfigUI layers while providing:

1. **Automated PLC-to-Database Data Acquisition & Batch Logging** (`Maximus.Worker` + `Maximus.Services`)
2. **Web-Based Engineering & Live Monitoring Portal** (`Maximus.ConfigUI`)
3. **Controlled Batch, Alarm, and Audit Trail Reporting** (`Maximus.Reporting.WinCC`, `Maximus.Reporting.BlenderWinCC`, `Maximus.Reporting.Desktop`)
4. **21 CFR Part 11-Oriented User Security & Audit Controls** (`Maximus.Auth.Core`, `Maximus.Auth.Infrastructure`, `Maximus.Auth.Wpf`, `Maximus.Auth.WinCC`)
5. **Feature-Gated Energy Management System (EMS)** (`MeterMaster`, `ShiftMaster`, Dynamic Parameter Profiles, Unlimited Meter Auto-Provisioning, Day/Shift Analytics)

> **Important Note on Verification:** Every feature, screen, role, and protocol described in this manual was verified directly against the actual `Maximus` source code. Features requiring live customer PLC hardware or external SMTP/Telegram credentials (e.g., physical RS-485 fieldbus wiring, live WinCC Explorer runtime embedding) are noted as requiring site-level commissioning confirmation.

---

## Visual System & Data-Flow Architecture

![Maximus — Enterprise Industrial Architecture](../images/maximus_system_architecture.jpg)

![Maximus — Real-Time Data Flow & Security Pipeline](../images/maximus_data_flow_pipeline.jpg)

---

## 2. Software Overview

### What Problem Does Maximus Solve?
In regulated manufacturing (pharmaceuticals, food, chemicals, packaging) and industrial utilities (power/energy monitoring), raw machine data sits inside PLCs or SCADA stations. Maximus provides a reliable, auditable bridge that:

- Continuously reads tags from multiple industrial protocols at the same time.
- Filters noise (deadband), buffers data locally if SQL Server goes offline (**Store-and-Forward**), and writes batch summaries, alarms, and process logs into SQL Server.
- Resets PLC handshake bits (**Post Actions**) or raises machine fault bits (**Write Failures**) when a write succeeds or fails.
- Lets engineers configure everything from a browser UI (`Maximus.ConfigUI`)—with **zero-downtime hot reload**—and inspect live values in real time.
- Lets QA, Supervisors, and Operators preview, sign off, print, and export controlled PDF/Excel Batch, Alarm, and Audit reports directly inside WinCC or Desktop.

---

## 3. Complete Project Architecture

```
+-------------------------------------------------------------------------+
|                        SHOP FLOOR / OT DEVICES                          |
|  Siemens S7 | OPC UA | OPC DA | Modbus TCP/RTU | EtherNet/IP | MQTT     |
|  BACnet/IP  | Simulation                                                |
+------------------------------------+------------------------------------+
                                     |
                                     v
+-------------------------------------------------------------------------+
|  Maximus.Worker (Windows Service / Console Host)                            |
|  - OpcConnectionManager (Acquisition, Deadband, Live Snapshot API)      |
|  - BackgroundTaskQueue -> BatchDispatcher -> DynamicMappingSink / Alarms|
|  - StoreForwardHostedService (Offline SQLite buffer & replay)           |
|  - ConfigWatcherHostedService (Zero-downtime differential hot-reload)    |
|  - SqlWorkerLeaseCoordinator (Active / Standby HA Failover, opt-in)     |
|  - EnergyAlertAndReportHostedService (PF/Overload alerts & daily CSV)   |
+------------------------------------+------------------------------------+
                                     |
                                     v
+-------------------------------------------------------------------------+
|                        CENTRAL SQL DATABASE                             |
|  ServerConfiguration, DeviceMaster, TagMaster, TagConfiguration,        |
|  AlarmConfiguration, TagWriteMapping, MappingPostAction,                |
|  WriteFailureAction, AlarmHistory, BatchHistory, AuditTrail,            |
|  Dynamic Batch_Data_* / Meter_* tables, MeterMaster, ShiftMaster        |
+------------------+---------------------------------+--------------------+
                   |                                 |
                   v                                 v
+----------------------------------+  +-----------------------------------+
|  Maximus.ConfigUI (ASP.NET Core MVC) |  |  REPORTING & AUTH SUITES          |
|  - Dashboard & Live Monitor (SSE)|  |  - Maximus.Reporting.WinCC (COM .NET48|
|  - Protocol Servers & Tags       |  |  - Maximus.Reporting.BlenderWinCC     |
|  - WinCC TXT/XLSX Import         |  |  - Maximus.Reporting.Desktop (.NET 8) |
|  - Single & Batch Data Mapping   |  |  - Maximus.Auth.WinCC (COM .NET 4.8)  |
|  - Dry-Run SQL Preview           |  |  - Maximus.Auth.Wpf (.NET 8 WPF MVVM) |
|  - Snapshot Export/Import        |  |  (DevExpress 22.2 + SqlClient)    |
|  - Energy EMS (Feature-Gated)    |  |                                   |
+----------------------------------+  +-----------------------------------+
```

---

## 4. Main Project and Sub-Project List

The solution (`Maximus.DataService.sln`) contains **20 source projects** and **5 automated test projects**:

### A. Core & Configuration Layer
| # | Project Name | Target Framework | Role |
|---|---|---|---|
| 1 | `Maximus.Core` | .NET 8 | Domain entities, enums, RBAC security contracts, pipeline abstractions |
| 2 | `Maximus.Configuration` | .NET 8 | Strongly typed options (`CcsOptions`, `ServiceOptions`, `DatabaseOptions`, `PipelineOptions`) |
| 3 | `Maximus.Application` | .NET 8 | `BatchDispatcher`, `AlarmEvaluator`, `AuditService`, `ReportService`, pipeline logic |

### B. Infrastructure & Protocol Drivers
| # | Project Name | Target Framework | Role |
|---|---|---|---|
| 4 | `Maximus.Infrastructure` | .NET 8 | `BackgroundTaskQueue`, Polly resilience policies, secret protection, certificate validation |
| 5 | `Maximus.Infrastructure.Csv` | .NET 8 Windows | CSV logging sink (`CsvTagLogger`) with CSV formula-injection protection |
| 6 | `Maximus.Infrastructure.Logging` | .NET 8 Windows | Serilog structured logging and sensitive-data redaction |
| 7 | `Maximus.Infrastructure.Opc` | .NET 8 Windows | `OpcConnectionManager` and all 9 protocol drivers (S7, UA, DA, Modbus TCP/RTU, EtherNet/IP, MQTT, BACnet/IP, Simulation) |
| 8 | `Maximus.Infrastructure.Sql` | .NET 8 | `CcsDbContext`, `DynamicMappingSink`, `TargetTableProvisioner`, `DatabaseSchemaHealer`, `SqlConfigurationStore`, `StoreForwardStore`, `SqlWorkerLeaseCoordinator` |
| 9 | `Maximus.Licensing` | .NET 8 | Ed25519 cryptographic license validation and expiry enforcement |
| 10 | `Maximus.Notifications` | .NET 8 | `NotificationHub` (`INotificationService`) for alerts and failure notifications |

### C. Background Worker & Engineering Web UI
| # | Project Name | Target Framework | Role |
|---|---|---|---|
| 11 | `Maximus.Services` | .NET 8 Windows | Hosted services (`OpcCollector`, `QueueWriter`, `StoreForward`, `ConfigWatcher`, `Heartbeat`, `Watchdog`, `ConnectionAlarm`, `EnergyAlertAndReport`) |
| 12 | `Maximus.Worker` | .NET 8 Windows | Main Windows Service executable (`Maximus.DataService.exe`) hosting health, Prometheus metrics, and `/live/snapshot` HTTP API |
| 13 | `Maximus.ConfigUI` | .NET 8 Windows | ASP.NET Core MVC Web Portal for configuring servers, tags, alarms, mappings, templates, live monitoring, snapshots, and EMS |

### D. Reporting Suite
| # | Project Name | Target Framework | Role |
|---|---|---|---|
| 14 | `Maximus.Reporting.WinCC` | .NET Framework 4.8 | ActiveX/COM UserControl (`CcsReportControl`) embedded inside Siemens WinCC Explorer V7.5/V8 |
| 15 | `Maximus.Reporting.BlenderWinCC` | .NET Framework 4.8 | Specialized Blender WinCC ActiveX/COM reporting control |
| 16 | `Maximus.Reporting.Desktop` | .NET 8 Windows | Standalone Windows Forms DevExpress reporting application |

### E. Authentication Suite (21 CFR Part 11)
| # | Project Name | Target Framework | Role |
|---|---|---|---|
| 17 | `Maximus.Auth.Core` | .NET 8 | Auth domain models, password policy, lockout, session, signature, and audit contracts |
| 18 | `Maximus.Auth.Infrastructure` | .NET 8 | Password hashing, user/group SQL repositories, session and audit persistence |
| 19 | `Maximus.Auth.Wpf` | .NET 8 Windows | Modern WPF MVVM authentication, user management, permissions, and audit log screens |
| 20 | `Maximus.Auth.WinCC` | .NET Framework 4.8 | DevExpress ActiveX/COM control (`CcsAuthControl`) for WinCC screens |

### F. Automated Test Projects
| # | Test Project | Purpose |
|---|---|---|
| 1 | `tests/Maximus.UnitTests` | Unit tests for reporting documents, deadband, S7 addressing, licensing, multi-condition triggers, EMS |
| 2 | `tests/Maximus.ProtocolTests` | Protocol driver integration and 25,000-tag / multi-device benchmark tests |
| 3 | `tests/Maximus.SecurityTests` | Authentication, RBAC, write authorization, CSRF/XSS/SQLi, and ConfigUI controller tests |
| 4 | `tests/Maximus.IntegrationTests` | End-to-end startup concurrency and pipeline integration tests |
| 5 | `tests/Maximus.Auth.Tests` | 21 CFR Part 11 password policy, lockout, expiry, and session tests |
