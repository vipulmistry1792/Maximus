# 04 · Cross-Cutting Infrastructure Libraries (`Maximus.Infrastructure*`, `Licensing`, `Notifications`)

This guide covers the supporting infrastructure assemblies consumed by `Maximus.Worker`, `Maximus.ConfigUI`, and `Maximus.Reporting.Desktop`.

---

## 1. `Maximus.Infrastructure` (`src\Maximus.Infrastructure\Maximus.Infrastructure.csproj`, `net8.0`)
**Dependencies:** `Maximus.Application`

| File | Class | Purpose |
| :--- | :--- | :--- |
| `Queue\BackgroundTaskQueue.cs` | `BackgroundTaskQueue` | High-throughput `System.Threading.Channels` bounded queue bridging OPC callbacks to the batch dispatcher (`QueueCapacity`, default `100,000`). |
| `Resilience\ResiliencePolicyFactory.cs` | `ResiliencePolicyFactory` | Builds Polly retry + circuit-breaker pipelines (`RetryCount`, `RetryBaseDelayMs`, `CircuitBreakerFailures`, `CircuitBreakerDurationMs`). |
| `Health\PipelineHealthCheck.cs` | `PipelineHealthCheck` | Exposed on `:8080/health` (`ready` check) reporting queue depth, saturation, and last successful flush. |
| `Metrics\CcsMetrics.cs` | `CcsMetrics` | OpenTelemetry / `IMetrics` counters & histograms (ingested tags, flushed batches, sink errors). |

---

## 2. `Maximus.Infrastructure.Csv` (`src\Maximus.Infrastructure.Csv\Maximus.Infrastructure.Csv.csproj`, `net8.0-windows`)
- **`CsvTagLogger.cs`:** Implements `ITagDataSink` + `ICsvTagLogger`. Appends tag batches to daily rolling CSV files (`D:\CCS\Csv\yyyyMMdd.csv`) when `Ccs:Csv:Enabled = true` and writes headers on new files.

---

## 3. `Maximus.Infrastructure.Logging` (`src\Maximus.Infrastructure.Logging\Maximus.Infrastructure.Logging.csproj`, `net8.0-windows`)
- **`SerilogConfigurator.cs`:** Configures Serilog rolling daily logs (`D:\CCS\Logs`) + console/event sinks. Note: configure `LogDirectory` to an existing drive (e.g. `C:\CCS\Logs` if target PC has no `D:` drive).

---

## 4. `Maximus.Licensing` (`src\Maximus.Licensing\Maximus.Licensing.csproj`, `net8.0`) & `Maximus.Notifications` (`src\Maximus.Notifications\Maximus.Notifications.csproj`, `net8.0`)
- **`Maximus.Licensing` (`LicenseService.cs`, `LicenseValidator.cs`, `LicenseModels.cs`, `PublicKey.cs`):**
  - Verifies signed license keys against embedded public key (`Ed25519` / signature validation), machine binding (`Licensing:Machine`), and expiry warnings (`ExpiryWarningDays`).
  - When `Licensing:Enforce = false`, `LicenseService.Current` operates in `Unenforced` / `Dev Mode` so development and commissioning are unblocked.
- **`Maximus.Notifications` (`NotificationService.cs` / `NotificationHub`):**
  - Dispatches in-app/license/system notifications (`INotificationService`).
