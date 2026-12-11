# 02 · `Maximus.Configuration` Developer Guide

- **Path:** `src\Maximus.Configuration\Maximus.Configuration.csproj`
- **Target Framework:** `net8.0`
- **Dependencies:** `Maximus.Core`

---

## Purpose

Defines strongly-typed configuration classes bound from `appsettings.json` (`"Ccs"` root section) and projected at runtime from the SQL database via `SqlConfigurationStore.BuildOptionsAsync(...)`.

---

## Files & Classes

| File | Classes | Purpose |
| :--- | :--- | :--- |
| `CcsOptions.cs` | `CcsOptions`, `ServiceOptions`, `DatabaseOptions`, `PipelineOptions`, `CsvOptions`, `OpcServerOptions`, `DeviceOptions`, `TagOptions` | Master settings schema (`SimulationMode`, `HealthPort`, DB connection string, Polly retry/breaker thresholds, Store-and-Forward SQLite path, CSV logging). |
| `ConnectionAlarmOptions.cs` | `ConnectionAlarmOptions` | Configures `ConnectionAlarmHostedService` interval (`EvaluationIntervalMs`) and cross-protocol health rules. |
| `ConnectionAlarmRule.cs` | `ConnectionAlarmRule` | Maps health of a `SourceServerId` (e.g. `CCS720_S7`) to a target alarm bit (`TargetServerId`, `TargetTag` / `TargetNodeId`, `TargetValue`, `HealthyValue`). |
| `MachineRecipeOptions.cs` | `MultiMachineRecipeOptions`, `MachineRecipeOptions` | Multi-machine batch/recipe snapshot configuration (`StartBit`, `EndBit`, `BatchIdTag`, `LotNoTag`, `DeviceIds`) plus `Canonicalize(deviceIdOrMachine)` which strips protocol suffixes (`_S7`, `_DA`, `_UA`, `_MODBUSTCP`, `_MODBUSRTU`, `_ETHERNETIP`, `_EIP`, `_MQTT`, `_BACNET`). |

---

## How Database Overrides JSON

1. At startup, `Program.cs` binds `CcsOptions` from `appsettings.json` (`reloadOnChange: true`).
2. When `OpcCollectorHostedService` starts (and on every `ConfigWatcherHostedService` change), `SqlConfigurationStore.BuildOptionsAsync` inspects `ServerConfiguration`, `DeviceMaster`, `TagMaster`, `TagConfiguration`, and `LoggingConfiguration`.
3. If `ServerConfiguration` has rows, the database list replaces `CcsOptions.OpcServers` dynamically without requiring restarts or editing JSON.

---

## Coding Rules for Developers

- Always add sensible defaults to option properties so a minimal `appsettings.json` remains valid.
- When introducing a new protocol naming convention in `DeviceIds`, update `MultiMachineRecipeOptions.Canonicalize` in `MachineRecipeOptions.cs` so recipe/batch correlation resolves the canonical `Machine` name cleanly.
