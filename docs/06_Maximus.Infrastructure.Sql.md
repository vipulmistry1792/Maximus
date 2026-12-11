# 06 · `Maximus.Infrastructure.Sql` Developer Guide

- **Path:** `src\Maximus.Infrastructure.Sql\Maximus.Infrastructure.Sql.csproj`
- **Target Framework:** `net8.0`
- **Dependencies:** `Maximus.Application`, `Maximus.Infrastructure`

---

## Purpose

Implements EF Core data access (`CcsDbContext`), multi-provider database setup (`SqlServer`, `PostgreSql`, `Sqlite`, `MySql`, `Oracle`), hot-path configuration caching, high-speed SQL sinks, dynamic table DDL provisioning, schema self-healing, HA leader-lease coordination, and SQLite Store-and-Forward buffering.

---

## Key Modules

| Directory / File | Key Class(es) | Purpose |
| :--- | :--- | :--- |
| `Context\CcsDbContext.cs` | `CcsDbContext` | EF Core context exposing all configuration, batch, alarm, audit, and template `DbSet<>`s. |
| `Factory\CcsDbContextFactory.cs` | `CcsDbContextFactory` | Configures SQL Server (with **`EnableRetryOnFailure(5, 10s)`**), PostgreSQL (`UseNpgsql`), SQLite (`UseSqlite`), MySQL/MariaDB (`UseMySql`), or Oracle (`UseOracle` via `Oracle.EntityFrameworkCore`). |
| `Config\SqlConfigurationStore.cs` | `SqlConfigurationStore` | `IConfigurationStore` implementation with 30s TTL in-memory caches (`GetWriteMappingsAsync`, `GetPostActionsAsync`, `GetWriteFailureActionsAsync`), `Invalidate()`, and `BuildOptionsAsync()`. |
| `Repositories\EfRepository.cs`, `EfUnitOfWork.cs` | `EfRepository<T>`, `EfUnitOfWork` | Generic EF CRUD wrappers. |
| `Sinks\DynamicMappingSink.cs` | `DynamicMappingSink` | Evaluates trigger/edge rules on `TagWriteMapping`, executes parameterized `INSERT`/`UPDATE` into target tables (`Batch_Summary`, `DataLog_Blender`, etc.), and runs `MappingPostAction` handshakes (`ITagWriter`). |
| `Sinks\CommonRecipeService.cs`, `CommonRecipeServiceExtensions.cs` | `CommonRecipeService` | Dedicated GMP recipe/batch stage handler (`Blender_Stages`, `Batch_Summary`, start/end bit snapshots, `ProductCode`, `PrintIntervalMin`, `NoOfStages`). |
| `Sinks\BatchParameterSnapshotSink.cs`, `WinCcTimeParsing.cs` | `BatchParameterSnapshotSink` | Captures batch snapshot metadata & normalizes WinCC timestamps. |
| `Sinks\AlarmSink.cs` | `AlarmSink` | Persists `AlarmEvaluator` transitions into `AlarmHistory`. |
| `Sinks\StoreForwardStore.cs` | `StoreForwardStore` | SQLite offline queue (`D:\CCS\Data\storeforward.db`) when SQL Server is unavailable. |
| `Provisioning\TargetTableProvisioner.cs` | `TargetTableProvisioner` | Dynamically `CREATE TABLE` / `ALTER TABLE ADD` missing columns in target destination tables across SQL Server, PostgreSQL, MySQL, Oracle, and SQLite based on `TagWriteMapping`. |
| `Provisioning\DatabaseSchemaHealer.cs`, `AlarmPropertySync.cs` | `DatabaseSchemaHealer`, `AlarmPropertySync` | Ensures optional schema columns, dynamic reporting tables, and Energy Management (`MeterMaster`, `ShiftMaster`, `MeterParameterProfile`) tables stay aligned across SQL Server, PostgreSQL, MySQL, and Oracle upgrades. |
| `Ha\SqlWorkerLeaseCoordinator.cs` | `SqlWorkerLeaseCoordinator` | Database-backed Active/Standby leader lease (`WorkerLeaderLease`) across SQL Server, PostgreSQL, MySQL, Oracle, and SQLite. |
| `Reporting\ReportService.cs`, `ReportTemplateService.cs` | `ReportService`, `ReportTemplateService` | Queries report datasets and template definitions for Desktop/ConfigUI. |
| `Alerting\WriteFailureNotifier.cs` | `WriteFailureNotifier` | Logs/records dead-lettered write failure events (`WriteFailureAction`). |

---

## Critical Coding Rules

1. **Execution Strategy & Manual Transactions (`EnableRetryOnFailure`):**
   - `CcsDbContextFactory` enables SQL Server `EnableRetryOnFailure`. Therefore, **never** call `await db.Database.BeginTransactionAsync()` directly.
   - Always wrap transactions inside:
     ```csharp
     await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
     {
         await using var tx = await db.Database.BeginTransactionAsync(ct);
         // work + SaveChangesAsync()
         await tx.CommitAsync(ct);
     });
     ```
2. **Hot-Path Caching (`SqlConfigurationStore`):**
   - Never query `TagWriteMapping` or `MappingPostAction` via raw `CcsDbContext` inside sinks — always use `_config.GetWriteMappingsAsync(ct)` and `_config.GetPostActionsAsync(ct)` so the cached lists avoid SQL pool saturation.
3. **Multi-Provider Parameterized SQL:** Any dynamic destination table SQL built in `DynamicMappingSink`, `TargetTableProvisioner`, or `SqlWorkerLeaseCoordinator` must validate identifiers with `SafeIdent`, apply provider-appropriate identifier quoting (`[...]` for SQL Server, `` `...` `` for MySQL, `"..."` for PostgreSQL/Oracle/SQLite), bind parameters (`@pN` or `:pN` with `BindByName = true` for Oracle), and never interpolate user values.
