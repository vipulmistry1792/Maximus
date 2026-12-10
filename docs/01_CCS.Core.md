# 01 · `Maximus.Core` Developer Guide

- **Path:** `src\Maximus.Core\Maximus.Core.csproj`
- **Target Framework:** `net8.0`
- **Project Dependencies:** None (root architectural layer)

---

## Purpose

`Maximus.Core` holds **pure domain contracts, database entity models, abstractions, and shared enums**. Every other `.NET 8` project depends directly or transitively on `Maximus.Core`. Keeping `Maximus.Core` dependency-free prevents circular references and isolates business rules from EF Core, OPC stacks, and ASP.NET Core.

---

## Key Components

### 1. Abstractions (`src\Maximus.Core\Abstractions\`)
| File | Interface / Type | Responsibility |
| :--- | :--- | :--- |
| `IOpcProvider.cs` | `IOpcProvider`, `MonitoredTag` | Strategy interface implemented by all 9 protocol drivers (`ConnectAsync`, `SubscribeAsync`, `ReadAsync`, `WriteAsync`, `PingAsync`, `ValueChanged`, `StatusChanged`). |
| `IOpcProviderFactory.cs` | `IOpcProviderFactory`, `OpcServerDescriptor` | Creates the concrete `IOpcProvider` for an `OpcProtocol` (or forces `Simulation` when `SimulationMode=true`). |
| `IConfigurationStore.cs` | `IConfigurationStore` | Read abstraction over DB configuration tables (`ServerConfiguration`, `TagMaster`, `TagWriteMapping`, `MappingPostAction`, `WriteFailureAction`, `LoggingConfiguration`, `GetLastChangedUtcAsync`). |
| `ITagDataSink.cs` | `ITagDataSink` | Fan-out pipeline target (`CsvTagLogger`, `AlarmSink`, `DynamicMappingSink`, `CommonRecipeService`). |
| `ITagWriter.cs` | `ITagWriter` | Write-back handshake contract (`WriteAsync`) implemented by `OpcConnectionManager` for PLC trigger resets. |
| `IBackgroundTaskQueue.cs` | `IBackgroundTaskQueue` | Bounded async producer/consumer queue between OPC callbacks and `BatchDispatcher`. |
| `IStoreForwardStore.cs` | `IStoreForwardStore` | SQLite offline buffer interface used when SQL Server is unreachable. |
| `IWriteFailureNotifier.cs` | `IWriteFailureNotifier` | Alert hook triggered on dead-lettered/failed SQL writes. |
| `IRepository.cs`, `IServices.cs` | `IRepository<T>`, `IUnitOfWork`, `IAuditService`, `IReportService`, `IReportTemplateService` | Repository & application service contracts. |

### 2. Enums (`src\Maximus.Core\Enums\Enums.cs`)
- `OpcProtocol`: `Simulation = 0`, `Da = 1`, `Ua = 2`, `S7 = 3`, `ModbusTcp = 4`, `ModbusRtu = 5`, `EtherNetIp = 6`, `Mqtt = 7`, `Bacnet = 8`.
- `Quality`: `Bad = 0`, `Uncertain = 1`, `Good = 2`.
- `DeviceStatus`: `Unknown = 0`, `Connecting = 1`, `Online = 2`, `Degraded = 3`, `Offline = 4`, `Faulted = 5`.
- `AcquisitionMode`: `Subscription = 0`, `Polling = 1`.
- `TagDataType`: `Bool = 0`, `Int = 1`, `Long = 2`, `Float = 3`, `Double = 4`, `String = 5`, `DateTime = 6`.
- `ForwardState`, `BatchReportType`, `TemplateStatus`, `ReportSectionKind`.

### 3. Domain Entities (`src\Maximus.Core\Domain\`)
- **`TagReading.cs`:** Immutable/lightweight sample emitted by providers (`Machine`, `ServerId`, `DeviceId`, `TagName`, `Value`, `Quality`, `SourceTimestamp`, `ServerTimestamp`, `Status`, `DataType`).
- **`Entities\`:** EF Core POCO entities inheriting `EntityBase` (`Id`, `CreatedAtUtc`, `CreatedBy`, `ModifiedAtUtc`, `ModifiedBy`), including:
  - Configuration: `ServerConfiguration`, `DeviceMaster`, `DeviceConfiguration`, `TagMaster`, `TagConfiguration`, `AlarmConfiguration`, `TagWriteMapping`, `MappingPostAction`, `WriteFailureAction`, `LoggingConfiguration`, `EquipmentProfile`, `SiteConfiguration`.
  - Operational/GMP Logs: `BatchSummary`, `BatchHistory`, `TagHistory`, `AlarmHistory`, `EventHistory`, `AuditHistory`, `CommunicationLog`, `ServiceLog`, `StoreForwardQueue`, `DeadLetterQueue`.
  - Dynamic Reporting: `ReportTemplate`, `ReportTemplateSection`, `ReportTemplateField`, `ReportTemplateChart`, `ReportSignatureWorkflow`.

---

## Coding Rules for Developers

1. **Never add external NuGet dependencies** (no `Microsoft.Data.SqlClient`, EF Core attributes tied to specific providers, or UI references) inside `Maximus.Core`.
2. **Adding a new configuration entity:** Create `<Name> : EntityBase` under `Domain\Entities\`, register its `DbSet<>` in `Maximus.Infrastructure.Sql\Context\CcsDbContext.cs`, and update `GetLastChangedUtcAsync` if hot-reload should observe edits to it.
3. **Adding a new `OpcProtocol` value:** Append sequentially at the end of `OpcProtocol` in `Enums.cs` (preserve integer values for backwards compatibility with serialized configs). `ServersController.Protocols` in `Maximus.ConfigUI` automatically derives its dropdown list from `Enum.GetNames<OpcProtocol>()`.
