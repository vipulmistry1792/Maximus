# 03 · `Maximus.Application` Developer Guide

- **Path:** `src\Maximus.Application\Maximus.Application.csproj`
- **Target Framework:** `net8.0`
- **Dependencies:** `Maximus.Core`, `Maximus.Configuration`

---

## Purpose

Contains core application/domain processing logic independent of SQL Server, OPC drivers, or Windows Services: tag batch dispatch, deadband filtering, alarm evaluation, electronic audit logging, tag resolution, and diagnostics.

---

## Files & Responsibilities

| Directory / File | Type | Responsibility |
| :--- | :--- | :--- |
| `Pipeline\BatchDispatcher.cs` | `BatchDispatcher` | Consumes buffered batches from `IBackgroundTaskQueue`, applies Polly resilience (`ResiliencePolicyFactory`), fans out to every `ITagDataSink`, tracks metrics, and spills failed batches to `IStoreForwardStore` if enabled. |
| `Pipeline\DeadbandFilter.cs` | `DeadbandFilter` | Thread-safe filter per tag that drops noisy analog jitter smaller than `Deadband` or `DeadbandPercent` before queueing. |
| `Alarms\AlarmEvaluator.cs` | `AlarmEvaluator` | Evaluates numeric HI/HIHI/LO/LOLO and digital bit alarms against `AlarmConfiguration` rules with debounce delay and state transitions. |
| `Audit\AuditService.cs` | `AuditService` | Writes tamper-evident audit records (`IAuditService`) for GMP traceability. |
| `Resolvers\MonitoredTagResolver.cs` | `MonitoredTagResolver` | Flattens `OpcServerOptions -> Devices -> Tags` into concrete `MonitoredTag` records with acquisition intervals and `TagDataType`. |
| `Diagnostics\DiagnosticEvents.cs` | `DiagnosticEvents` | Structured event name constants (`S7Connected`, `S7ReadFailure`, etc.) for consistent Serilog/log queries. |
| `Diagnostics\RecipeCorrelation.cs` | `RecipeCorrelation` | Correlates batch ID, lot number, and trigger edges for diagnostic tracing. |
| `Diagnostics\SqlLogger.cs` | `SqlLogger` | Logs slow SQL queries exceeding `SqlSlowQueryMs` and diagnostic parameter traces when enabled. |

---

## Hot-Path Pipeline Data Flow

```
IOpcProvider.ValueChanged
   └─> DeadbandFilter (suppresses minor noise)
         └─> IBackgroundTaskQueue (bounded lock-free Channel)
               └─> QueueWriterHostedService -> BatchDispatcher
                     ├─> AlarmEvaluator -> AlarmSink (SQL AlarmHistory)
                     ├─> CsvTagLogger (daily CSV mirror)
                     ├─> DynamicMappingSink (mapped Batch/DataLog tables + PostActions)
                     └─> CommonRecipeService (Blender_Stages / Recipe start-end snapshots)
```

---

## How to Add a New `ITagDataSink`

1. Implement `ITagDataSink` (`WriteBatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)`) in `Maximus.Infrastructure.*`.
2. Make the sink **idempotent** or safe against retry (Polly + EF `EnableRetryOnFailure` may retry transient failures).
3. Register `services.AddSingleton<ITagDataSink, YourNewSink>();` in `Maximus.Worker\DependencyInjection.cs`.
4. Never block synchronously (`Wait()` / `.Result`) inside `WriteBatchAsync`; always use async I/O with `ct`.
