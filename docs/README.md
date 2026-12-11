# Maximus Data Service — Developer Architecture & Project Index

This directory provides **one dedicated developer document per project / module** across the entire `Maximus` solution (`Maximus.DataService.sln`). Each document explains exact responsibilities, key classes, file layout, concurrency/transaction invariants, and step-by-step instructions on how to extend that module safely.

---

## Visual System Architecture

![Maximus — Enterprise Industrial Architecture](images/maximus_system_architecture.jpg)

![Maximus — Real-Time Data Flow & Security Pipeline](images/maximus_data_flow_pipeline.jpg)

---

## Complete Repository & Project Structure

```text
E:\Maximus\
├── Maximus.DataService.sln                  # Master Visual Studio / .NET Solution
├── src\
│   ├── Maximus.Core\                        # 01: Domain entities, interfaces, enums, RBAC & security contracts (.NET 8)
│   ├── Maximus.Configuration\               # 02: Strongly-typed CcsOptions, EMS, HA & security validation (.NET 8)
│   ├── Maximus.Application\                 # 03: TagPipeline, DeadbandFilter, AlarmEvaluator, BatchDispatcher, Audit (.NET 8)
│   ├── Maximus.Infrastructure\              # 04: BackgroundTaskQueue, Polly policies, DPAPI secrets, Health & Metrics (.NET 8)
│   ├── Maximus.Infrastructure.Csv\          # 04: CSV sink & formula-injection-safe export (.NET 8 Windows)
│   ├── Maximus.Infrastructure.Logging\      # 04: Serilog configuration & secret redaction enricher (.NET 8 Windows)
│   ├── Maximus.Licensing\                   # 04: Ed25519 signed license verification & tamper checks (.NET 8)
│   ├── Maximus.Notifications\               # 04: Email / Telegram alarm & write-failure alerts (.NET 8)
│   ├── Maximus.Infrastructure.Opc\          # 05: 9 Industrial Protocol Drivers + Write Authorization Gateway (.NET 8 Windows)
│   ├── Maximus.Infrastructure.Sql\          # 06: EF Core (SqlServer/PostgreSql/MySql/Oracle/Sqlite), Sinks, Healer, HA Lease (.NET 8)
│   ├── Maximus.Services\                    # 07: Hosted background services & zero-downtime hot reload (.NET 8 Windows)
│   ├── Maximus.Worker\                      # 07: Windows Service host (Maximus.DataService.exe) (.NET 8 Windows)
│   ├── Maximus.ConfigUI\                    # 08: ASP.NET Core MVC Web Admin Portal, WinCC Importer, EMS & AI Engineering Agent (.NET 8 Windows)
│   ├── Maximus.Reporting.Engine\            # Universal Cross-Target Reporting Kernel (.NET 8 Windows + .NET 4.8)
│   ├── Maximus.Reporting.Universal.Desktop\ # DevExpress 22.2 Universal Desktop Studio & Embedded AI Chat (.NET 8 Windows)
│   ├── Maximus.Reporting.Universal.WinCC\   # Unified WinCC COM ActiveX Reporting Control (.NET Framework 4.8)
│   ├── Maximus.Reporting.Web\               # ASP.NET Core MVC Universal Web Reporting, PWA & AI Chat (.NET 8 Windows)
│   ├── Maximus.AI\                          # Advisory AI, Vision Blueprint Extractor & Runtime Autonomous AI Agent (.NET 8 Windows)
│   ├── Maximus.Predictive\                  # Advisory Predictive Risk, Anomaly & Forecast Engine (.NET 8 Windows)
│   ├── Maximus.DigitalTwin\                 # Read-Only Equipment Digital Twin Service (.NET 8 Windows)
│   ├── Maximus.Reporting.BlenderWinCC\      # 09: Legacy WinCC Explorer COM Control — Blender Reports (.NET Framework 4.8)
│   ├── Maximus.Reporting.WinCC\             # 09: Legacy WinCC Explorer COM Control — General Reports (.NET Framework 4.8)
│   ├── Maximus.Reporting.Desktop\           # 09: Legacy Standalone DevExpress 22.2 PDF/Excel Report Viewer (.NET 8 Windows)
│   ├── Maximus.Auth.Core\                   # 10: 21 CFR Part 11 Auth entities, RBAC & policies (.NET 8 + .NET 4.8)
│   ├── Maximus.Auth.Infrastructure\         # 10: Password hashing, lockout, SQL/DPAPI repositories (.NET 8 + .NET 4.8)
│   ├── Maximus.Auth.Wpf\                    # 10: WPF MVVM Login, User Admin & Electronic Signature dialogs (.NET 8 + .NET 4.8)
│   ├── Maximus.Auth.WinCC\                  # 10: WinCC Explorer COM Auth Control (.NET Framework 4.8)
│   └── *TestHost\                       # 11: Standalone WinForms/WPF debug hosts for COM controls
├── db\                                  # 11: SQL Server schema, seed, WinCC redundancy & Auth SQL scripts
├── tests\
│   ├── Maximus.UnitTests\                   # 11: Core, Pipeline, EMS, Trigger & Multi-DB unit tests
│   ├── Maximus.SecurityTests\               # 11: RBAC, Write Gateway, Auth, Crypto & Web AppSec tests
│   ├── Maximus.ProtocolTests\               # 11: Loopback driver & 25k-tag benchmark tests
│   ├── Maximus.Auth.Tests\                  # 11: 21 CFR Part 11 auth policy & lockout tests
│   ├── Maximus.Reporting.Tests\             # Universal Reporting, Compliance, AI Agent & UI tests (52 tests)
│   └── Maximus.IntegrationTests\            # 11: End-to-end SQL/pipeline integration tests
└── docs\
    ├── images\                          # Architecture & data-flow diagrams
    ├── security\                        # 15 Cybersecurity, 21 CFR Part 11 & Benchmark documents
    └── user-manual\                     # Multilingual HTML & Markdown Step-by-Step User Manuals
```

---

## Solution Dependency Architecture

```mermaid
flowchart TD
    Core["01_Maximus.Core (net8.0)<br/>Domain Entities, Abstractions, Enums"]
    Cfg["02_Maximus.Configuration (net8.0)<br/>CcsOptions, MachineRecipeOptions"]
    App["03_Maximus.Application (net8.0)<br/>Pipeline, Alarms, Audit, Diagnostics"]
    Infra["04_Maximus.Infrastructure (net8.0)<br/>Queue, Polly Resilience, Health, Metrics"]
    Csv["04_Maximus.Infrastructure.Csv (net8.0-win)"]
    Log["04_Maximus.Infrastructure.Logging (net8.0-win)"]
    Lic["04_Maximus.Licensing + Notifications (net8.0)"]
    Opc["05_Maximus.Infrastructure.Opc (net8.0-win)<br/>S7, UA, DA, Modbus, EIP, MQTT, BACnet, Sim"]
    Sql["06_Maximus.Infrastructure.Sql (net8.0)<br/>EF Core, Sinks, Provisioning, Caching"]
    Svc["07_Maximus.Services (net8.0-win)<br/>Hosted BackgroundServices"]
    Worker["07_Maximus.Worker (net8.0-win)<br/>Maximus.DataService.exe Host"]
    UI["08_Maximus.ConfigUI (net8.0-win)<br/>ASP.NET Core MVC Admin UI"]
    Rep["09_Maximus.Reporting_Suite<br/>BlenderWinCC (.NET 4.8) / WinCC / Desktop"]
    Auth["10_Maximus.Auth_Suite<br/>Auth.Core, Infrastructure, Wpf, WinCC (.NET 4.8)"]

    Cfg --> Core
    App --> Core
    App --> Cfg
    Infra --> App
    Csv --> App
    Log --> App
    Opc --> App
    Opc --> Infra
    Sql --> App
    Sql --> Infra
    Svc --> App
    Svc --> Infra
    Svc --> Opc
    Svc --> Sql
    Worker --> Svc
    Worker --> Lic
    Worker --> Csv
    Worker --> Log
    UI --> Core
    UI --> Cfg
    UI --> Opc
    UI --> Sql
    UI --> Lic
```

---

## Developer Documentation Modules

| # | Document | Covers Project(s) | Target Framework | Focus Area |
| :--- | :--- | :--- | :--- | :--- |
| 01 | [01_Maximus.Core.md](file:///E:/Maximus/docs/01_Maximus.Core.md) | `Maximus.Core` | `net8.0` | Pure interfaces (`IOpcProvider`, `ITagDataSink`, `IConfigurationStore`), entities, enums |
| 02 | [02_Maximus.Configuration.md](file:///E:/Maximus/docs/02_Maximus.Configuration.md) | `Maximus.Configuration` | `net8.0` | Strongly-typed `IOptions` (`CcsOptions`, `MultiMachineRecipeOptions`, `ConnectionAlarmOptions`) |
| 03 | [03_Maximus.Application.md](file:///E:/Maximus/docs/03_Maximus.Application.md) | `Maximus.Application` | `net8.0` | `BatchDispatcher`, `DeadbandFilter`, `AlarmEvaluator`, `AuditService`, `Diagnostics` |
| 04 | [04_Maximus.Infrastructure.md](file:///E:/Maximus/docs/04_Maximus.Infrastructure.md) | `Maximus.Infrastructure`, `.Csv`, `.Logging`, `Maximus.Licensing`, `Maximus.Notifications` | `net8.0` / `net8.0-win` | `BackgroundTaskQueue`, Polly policies, HealthChecks, CSV sink, Serilog, Ed25519 licensing |
| 05 | [05_Maximus.Infrastructure.Opc.md](file:///E:/Maximus/docs/05_Maximus.Infrastructure.Opc.md) | `Maximus.Infrastructure.Opc` | `net8.0-windows` | All 9 protocol drivers (S7, UA, DA, Modbus TCP/RTU, EtherNet/IP, MQTT, BACnet, Sim), browsing |
| 06 | [06_Maximus.Infrastructure.Sql.md](file:///E:/Maximus/docs/06_Maximus.Infrastructure.Sql.md) | `Maximus.Infrastructure.Sql` | `net8.0` | `CcsDbContext`, `EnableRetryOnFailure`, `SqlConfigurationStore` caching, dynamic sinks, provisioning |
| 07 | [07_Maximus.Services_and_Worker.md](file:///E:/Maximus/docs/07_Maximus.Services_and_Worker.md) | `Maximus.Services`, `Maximus.Worker` | `net8.0-windows` | Windows Service lifecycle (`Maximus.DataService.exe`), hot-reload, collection, store-and-forward |
| 08 | [08_Maximus.ConfigUI.md](file:///E:/Maximus/docs/08_Maximus.ConfigUI.md) | `Maximus.ConfigUI` | `net8.0-windows` | 12 MVC controllers, WinCC `.txt`/`.xlsx` tag importer, SFC Excel parser, schema sync |
| 09 | [09_Maximus.Reporting_Suite.md](file:///E:/Maximus/docs/09_Maximus.Reporting_Suite.md) | `Maximus.Reporting.BlenderWinCC`, `Maximus.Reporting.WinCC`, `Maximus.Reporting.Desktop` | `net48` / `net8.0-win` | WinCC COM `.NET Control`, DevExpress 22.2 reports, `*_ALG_*` rotating alarms, INI rules |
| 10 | [10_Maximus.Auth_Suite.md](file:///E:/Maximus/docs/10_Maximus.Auth_Suite.md) | `Maximus.Auth.Core`, `.Infrastructure`, `.Wpf`, `.WinCC` | `net8.0;net48` / `net48` | 21 CFR Part 11 user/group security, lockout, expiry, WPF MVVM + WinCC COM control |
| 11 | [11_Database_And_Testing.md](file:///E:/Maximus/docs/11_Database_And_Testing.md) | `db/`, `tests/*`, `*TestHost` | SQL / xUnit | Database scripts order, `Maximus.ProtocolTests`, unit/integration harnesses |
| AI-1 | [AI_Project_Architecture.md](file:///E:/Maximus/docs/AI_Project_Architecture.md) | Full Solution & AI Agent Architecture | `net8.0` / `net48` | Runtime layers, auth/RBAC boundaries, offline provider design |
| AI-2 | [AI_Project_Modules.md](file:///E:/Maximus/docs/AI_Project_Modules.md) | All 27 `src/` Projects | `net8.0` / `net48` | Project-by-project inventory and dependency graph |
| AI-3 | [AI_Database_Map.md](file:///E:/Maximus/docs/AI_Database_Map.md) | `CcsDbContext`, `013..024` Migrations, Auth SPs | T-SQL / SQLite | Full table, archive, and multi-datasource registry inventory |
| AI-4 | [AI_Application_Function_Map.md](file:///E:/Maximus/docs/AI_Application_Function_Map.md) | Capability & AI Tool Registry | C# / MVC / WinForms | Maps every application capability to C# methods & `IAgentTool` handlers |
| AI-5 | [AI_Integration_Plan.md](file:///E:/Maximus/docs/AI_Integration_Plan.md) | `Maximus.AI`, `Reporting.Web`, `ConfigUI`, `Universal.Desktop` | `net8.0-windows` | Implemented Stages A–E runtime Autonomous AI Agent & Chat UI verification |

---

## Global Build, Test & Coding Rules

1. **Common Build Commands:**
   ```powershell
   dotnet test tests\Maximus.ProtocolTests\Maximus.ProtocolTests.csproj
   dotnet build src\Maximus.Worker\Maximus.Worker.csproj
   dotnet build src\Maximus.ConfigUI\Maximus.ConfigUI.csproj
   msbuild src\Maximus.Reporting.BlenderWinCC\Maximus.Reporting.BlenderWinCC.csproj /p:Configuration=Release /t:Build
   ```
2. **EF Core Retry Strategy Rule:** `CcsDbContextFactory` enables `EnableRetryOnFailure`. Any multi-step manual transaction in SQL/ConfigUI **must** wrap `BeginTransactionAsync` inside `db.Database.CreateExecutionStrategy().ExecuteAsync(...)`.
3. **C# 12 `async` + `Span<T>` Rule:** `Maximus.Infrastructure.Opc` compiles under C# 12 where `Span<T>` / `ReadOnlySpan<T>` locals cannot cross `await` points (`CS9202`). Always isolate frame encoding/decoding into synchronous helper methods.
4. **Pure `.NET Framework 4.8` WinCC Controls:** `Maximus.Reporting.BlenderWinCC`, `Maximus.Reporting.WinCC`, and `Maximus.Auth.WinCC` use `System.Data.SqlClient` (never `Microsoft.Data.SqlClient` or `.NET 8`-only packages) so `RegAsm.exe /codebase /tlb` works cleanly inside WinCC Explorer V7.5/V8.
