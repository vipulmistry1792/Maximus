# 07 · `Maximus.Services` & `Maximus.Worker` Developer Guide

- **Projects:**
  - `src\Maximus.Services\Maximus.Services.csproj` (`net8.0-windows`)
  - `src\Maximus.Worker\Maximus.Worker.csproj` (`net8.0-windows`, `AssemblyName = Maximus.DataService`)

---

## Purpose

- **`Maximus.Services`** implements the long-running `BackgroundService` loops that acquire data, drain queues, watch for ConfigUI database edits, cross-report connection health, and replay buffered records.
- **`Maximus.Worker`** is the top-level Windows Service / Console executable (`Maximus.DataService.exe`) that wires DI (`DependencyInjection.cs`), Serilog logging, OpenTelemetry metrics, and HTTP health endpoints (`/health` on `Service:HealthPort`, default `8080`).

---

## Hosted Services Breakdown

| File | Class | Project | Responsibility |
| :--- | :--- | :--- | :--- |
| `OpcCollectorHostedService.cs` | `OpcCollectorHostedService` | `Maximus.Services` | Loads DB-projected `CcsOptions` via `SqlConfigurationStore.BuildOptionsAsync`, syncs target tables & alarm properties, starts `OpcConnectionManager`. |
| `QueueWriterHostedService.cs` | `QueueWriterHostedService` | `Maximus.Services` | Drains `IBackgroundTaskQueue` in batches (`Pipeline:BatchSize`, `BatchFlushIntervalMs`) into `BatchDispatcher`. |
| `ConfigWatcherHostedService.cs` | `ConfigWatcherHostedService` | `Maximus.Services` | Polls `GetLastChangedUtcAsync` every 15s. Calls `_store.Invalidate()`, compares `AcquisitionFingerprintAsync`, and only restarts `OpcConnectionManager` if servers/tags changed (avoids dropping batch trigger edges when only mappings changed). |
| `ConnectionAlarmHostedService.cs` | `ConnectionAlarmHostedService` | `Maximus.Services` | Evaluates `Ccs:ConnectionAlarms:Rules` (e.g. monitoring `CCS720_S7` health and writing `S7_CONNECTION_BAD` / `DA_CONNECTION_BAD` via `ITagWriter`). |
| `StoreForwardHostedService.cs` | `StoreForwardHostedService` | `Maximus.Services` | Periodically replays SQLite store-and-forward batches back to SQL Server once healthy. |
| `HeartbeatHostedService.cs` | `HeartbeatHostedService` | `Maximus.Services` | Emits periodic alive heartbeats & `CommunicationLog` checks. |
| `WatchdogHostedService.cs` | `WatchdogHostedService` | `Maximus.Services` | Monitors stalled provider pings (`WatchdogTimeoutMs`) and triggers recovery/logging. |
| `HandshakeValidatorHostedService.cs` | `HandshakeValidatorHostedService` | `Maximus.Worker` | Validates post-action PLC handshake rules on startup/runtime. |

---

## `Maximus.Worker` Composition (`Program.cs` & `DependencyInjection.cs`)

- **Windows Service Support:** Uses `UseWindowsService()` so `Maximus.DataService.exe` runs identically from console (`Run-Console.bat`) or via SCM (`Install-Service.bat`).
- **Sink Wiring Order (`DependencyInjection.cs`):** Registers `CsvTagLogger`, `AlarmSink`, `DynamicMappingSink`, and `CommonRecipeService` as `ITagDataSink` instances consumed by `BatchDispatcher`.
- **OPC Factory Wiring:** On Windows (`OperatingSystem.IsWindows()`), registers `OpcDaComClient` factory alongside `OpcProviderFactory`; non-Windows skips COM DA cleanly.

---

## Coding Rules for Developers

1. Never tear down `OpcConnectionManager` on mapping-only edits in `ConfigWatcherHostedService` — update `AcquisitionFingerprintAsync` only for properties that alter PLC/OPC polling.
2. Keep `Store:ConnectionAlarms` non-blocking (`ConnectionAlarmHostedService` catches write exceptions so a dead PLC never crashes the service).
3. Always use `IOptionsMonitor<...>` or `IConfigurationStore` for settings that operators edit while the service is running.
