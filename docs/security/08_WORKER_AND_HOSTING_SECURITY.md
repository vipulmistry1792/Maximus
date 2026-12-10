# 08 — Windows Service & Hosting Security (`Maximus.Services` & `Maximus.Worker`)

## 1. Service Lifecycle & Configuration Hardening (`src\Maximus.Worker\`)
- **Startup Secret Resolution (`Program.cs`, `DependencyInjection.cs`)**: `SecretProtectionService` resolves `dpapi:` and `env:` tokens inside `Ccs:Database:ConnectionString` before Serilog (`MSSqlServer`) and EF Core (`CcsDbContext`) initialize.
- **Startup Configuration Validation**: `.AddOptions<CcsOptions>().ValidateOnStart()` with `CcsOptionsValidator` prevents invalid provider names, blank connection strings, invalid port numbers, or zero pipeline limits from silently running in production.
- **Production Simulation Guard**: In `Production` (`builder.Environment.IsProduction()`), starting `Maximus.Worker` with `Ccs:Service:SimulationMode = true` throws `InvalidOperationException` unless `Ccs:Security:AllowSimulationModeInProduction` is explicitly set to `true`.

## 2. Kestrel Health & Prometheus Endpoint Isolation
In `src\Maximus.Worker\Program.cs`:
- Previously bound unconditionally to `k.ListenAnyIP(svc.HealthPort)`.
- Now checks `CcsSecurityOptions.RestrictHealthEndpointToLoopback` (default **`true`**):
  - When `true`, binds exclusively via `k.ListenLocalhost(svc.HealthPort)` so `/health/live`, `/health/ready`, and `/metrics` are exposed only on local loopback rather than leaking system/database diagnostics over plant LAN interfaces.
  - Operators requiring remote Prometheus scraping must explicitly set `Ccs:Security:RestrictHealthEndpointToLoopback = false` behind host firewall/mTLS restrictions.

## 3. Least-Privilege Windows Service Account & Service Principals
- `Maximus.Worker` (`Maximus.DataService.exe`) does not require interactive Administrator privileges when configured as follows:
  - Dedicated service account (e.g., Managed Service Account `gMSA` or local `NT SERVICE\Maximus.DataService`) granted Read/Execute on install binaries, Read/Write only on `C:\CCS\Logs` and Store-and-Forward paths, and least-privilege SQL roles (`db_datareader`, `db_datawriter`, plus restricted schema/DML only where DynamicMappingSink/Provisioner requires it).
- Internal automated writes (`OpcConnectionManager.WriteAsync` for Connection Alarms) construct explicit `SecurityPrincipal.CreateSystemService("ConnectionAlarmHostedService", ..., CcsPermissions.TagsWrite, CcsPermissions.PlcWrite)` principals so all actions remain explicitly auditable.
