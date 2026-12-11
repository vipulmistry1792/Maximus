# 08 · `Maximus.ConfigUI` Developer Guide

- **Path:** `src\Maximus.ConfigUI\Maximus.ConfigUI.csproj`
- **Target Framework:** `net8.0-windows`
- **Type:** ASP.NET Core MVC Web Application (default port `5000`, self-contained publishable)
- **Dependencies:** `Maximus.Core`, `Maximus.Configuration`, `Maximus.Infrastructure.Opc`, `Maximus.Infrastructure.Sql`, `Maximus.Licensing`, `Maximus.Notifications`

---

## Purpose

Provides plant engineers and administrators a browser UI (`http://localhost:5000`) to configure `CCS_Blender` without editing JSON files or SQL rows manually. Every saved entity sets `CreatedAtUtc` / `ModifiedAtUtc`, which `Maximus.Services.ConfigWatcherHostedService` picks up automatically.

---

## Controllers (`src\Maximus.ConfigUI\Controllers\`)

| Controller | Views (`Views\<Name>\`) | Primary Responsibilities |
| :--- | :--- | :--- |
| `HomeController` | `Index`, `Error` | Dashboard counts (protocols, active tags, mappings, license/SQL pills). |
| `ServersController` | `Index`, `Edit` | CRUD over `ServerConfiguration`. Protocol list comes dynamically from `Enum.GetNames<OpcProtocol>()`. Includes S7 Redundant CPU builder + enterprise endpoint hints + `Failover`/`TLS` badges. |
| `TagsController` | `Index`, `Edit`, `Import`, `ImportWinCc` | CRUD over `TagMaster` + `TagConfiguration`, OPC UA/DA live browser modal (`BrowseOpcServer`), and **WinCC Explorer `.txt`/`.xlsx` selective Connection & Tag Importer** (`/Tags/ImportWinCc`). |
| `AlarmsController` | `Index`, `Edit`, `Active` | Numeric/bit alarm configuration (`AlarmConfiguration`) & live active alarms view. |
| `MappingsController` | `Index`, `Edit`, `CreateBatch` | CRUD over `TagWriteMapping`, target table/column validation (`MappingValidator`), and bulk batch-table mapping wizard. |
| `MappingPostActionsController` | `Index`, `Edit` | PLC handshake write-back rules (`MappingPostAction`) executed after successful SQL inserts. |
| `LoggingController` | `Index` | Edits `LoggingConfiguration` (CSV enabled/directory/pattern, pipeline batch size/flush interval, Store-and-Forward toggle). |
| `WriteFailuresController` | `Index`, `Edit` | Views `DeadLetterQueue` / `WriteFailureAction` recovery rules. |
| `EquipmentController` | `Index`, `Edit`, `EditSite` | Manages `EquipmentProfile` and `SiteConfiguration`. |
| `TemplatesController` | `Index`, `Edit`, `Design`, ... | Manages dynamic `ReportTemplate`, sections, fields, and charts. |
| `ReportingController` | `Index` | Edits `Maximus.Reporting.Desktop`'s `appsettings.json` (`DesktopSettingsService`) and tests database connectivity across `SqlServer`, `PostgreSql`, `MySql`, `Sqlite`, and `Oracle` via `CcsDbContextFactory`. |
| `LicensingController` | `Index` | Displays current license status and handles signed license upload. |

---

## Services (`src\Maximus.ConfigUI\Services\`)

- **`WinCcTagExportParserService.cs`:** Parses WinCC Explorer `.txt` and `.xlsx` exports (handles S7 address normalization like `DB90,DD44 -> DB90.DBD44`, `S7$Program` connection parameters, IP/Rack/Slot extraction, and tag grouping).
- **`SfcExcelParserService.cs`:** Parses Excel SFC/parameter sheets for bulk mapping/tag setup.
- **`TableSchemaService.cs` & `DynamicTableCatalog.cs`:** Reads live SQL Server destination table schemas (`TargetTables` in `appsettings.json`) and creates/alters columns cleanly.
- **`MappingValidator.cs`:** Prevents invalid column/data-type combinations before saving `TagWriteMapping`.
- **`EnergyAnalyticsService.cs`:** Aggregates Day-Wise and Shift-Wise energy consumption (`kWh`), `Avg PF`, `Avg/Peak kW`, `% Load`, energy cost, and `CO2` across SQL Server, PostgreSQL, MySQL, Oracle, and SQLite with dynamic timestamp column discovery.
- **`ToastExtensions.cs`:** Renders toast alerts via `TempData["ok"]` / `TempData["err"]`.

---

## Critical Coding Rules in `Maximus.ConfigUI`

1. **Always Wrap Transactions in `CreateExecutionStrategy()`:**
   - Because `Program.cs` uses `CcsDbContextFactory.Configure` (which enables `EnableRetryOnFailure`), calling `_db.Database.BeginTransactionAsync()` directly throws `InvalidOperationException`. Always use:
     ```csharp
     var strategy = _db.Database.CreateExecutionStrategy();
     await strategy.ExecuteAsync(async () =>
     {
         await using var tx = await _db.Database.BeginTransactionAsync(ct);
         // ...
         await tx.CommitAsync(ct);
     });
     ```
2. **Global Exception Safety on AJAX/Fetch Endpoints:**
   - JSON `[HttpPost]` endpoints (such as `/Tags/CommitWinCcImport`) must catch unexpected exceptions and return `Json(new { success = false, message = ex.Message })` (not unhandled HTTP 500 HTML pages, which break browser `response.json()`).
3. **Antiforgery Validation:** Keep `[ValidateAntiForgeryToken]` on all mutating POST actions and pass `RequestVerificationToken` in `fetch` headers.
