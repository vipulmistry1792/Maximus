# 02 — Configuration Validation, Secret Protection & Log Redaction

## 1. Strongly-Typed Security Configuration (`Maximus.Configuration`)
`CcsSecurityOptions` (`src\Maximus.Configuration\SecurityOptions.cs`) binds to `"Ccs:Security"` across both `Maximus.Worker` and `Maximus.ConfigUI` with fail-closed enterprise defaults:

| Option | Default | Security Effect |
| :--- | :--- | :--- |
| `RequireAuthentication` | `true` | Enforces MVC fallback authentication across ConfigUI |
| `AllowWindowsAuthentication` | `false` | Disables unconfigured implicit Windows auth fallback |
| `SessionTimeoutMinutes` | `15` | Enforces 15-minute idle sliding cookie expiry (min 5m) |
| `RateLimitPermitPerMinute` | `120` | Global ConfigUI per-IP sliding/fixed request limit |
| `LoginRateLimitPerMinute` | `10` | Tighter brute-force throttle on `/Account/Login` & `/Setup` |
| `RestrictHealthEndpointToLoopback` | `true` | Binds Worker health/metrics Kestrel listener to `127.0.0.1` |
| `AllowSimulationModeInProduction` | `false` | Blocks `SimulationMode=true` startup or writes in Production |
| `EnableWriteAuthorizationGateway` | `true` | Routes all protocol writes through the 10-point check engine |
| `MaxWriteRatePerMinute` | `120` | Sliding-window PLC write rate limit per server target |
| `CertificateExpiryWarningDays` | `30` | Flags X.509 certificates expiring within 30 days |
| `AllowUntrustedCertificates` | `false` | Rejects untrusted chains/self-signed certs on OPC UA & MQTT |
| `EnvironmentName` | `"Production"` | Production separation policy toggle |

Startup validation is enforced via `CcsOptionsValidator : IValidateOptions<CcsOptions>` registered with `.ValidateOnStart()` in `Maximus.Worker\DependencyInjection.cs` and `Maximus.ConfigUI\Program.cs`. It validates database provider whitelisting, non-empty connection string, valid TCP health port (`1..65535`), and positive pipeline queue capacity (`>= 100`) and batch size (`>= 1`).

## 2. DPAPI & Environment Secret Indirection (`SecretProtectionService`)
Implemented in `src\Maximus.Infrastructure\Security\SecretProtectionService.cs` (supporting `ISecretProtectionService` and `ICredentialProvider`):
- **`dpapi:<base64>`**: Encrypts/decrypts values using Windows `ProtectedData.Protect` / `ProtectedData.Unprotect` (`DataProtectionScope.LocalMachine`) with fixed domain entropy `"Maximus.DataService::Secrets::v1"`.
- **`env:<VAR_NAME>`**: Reads secret values exclusively at runtime from process/machine environment variables, preventing cleartext secrets in `appsettings.json` or `.ini` files.
- **Inline Connection String Resolution (`ResolveConnectionString`)**: Rewrites inline `Password=dpapi:...` or `Pwd=env:...` parameters dynamically across:
  - `CcsDbContextFactory.Configure(...)` (`SqlServer`, `PostgreSql`, `Sqlite`, `MySql`)
  - `Maximus.Worker\Program.cs` (Serilog `MSSqlServer` sink & `DependencyInjection.cs`)
  - `Maximus.ConfigUI\Program.cs` & `ConfigUiAuthService`
  - `MqttProvider` (resolving MQTT broker username/password references)
  - `.NET Framework 4.8` WinCC controls (`AuthIniConfigReader` in `Maximus.Auth.WinCC` and `WinCcConfigLoader` in `Maximus.Reporting.BlenderWinCC` / `Maximus.Reporting.WinCC`) via matching `System.Security.dll` `ProtectedData.Unprotect`.

## 3. Log & Diagnostic Redaction (`SecretRedactingEnricher`)
Implemented in `src\Maximus.Infrastructure.Logging\SecretRedactingEnricher.cs` and wired into `SerilogConfigurator.Configure(...)`:
- Structured log properties containing `Password`, `Secret`, or `PrivateKey` are replaced with `"***REDACTED***"`.
- Property string values matching SQL `Password=...` / `Pwd=...` or URI `://user:password@` patterns are automatically scrubbed before console, file, Event Log, or SQL sinks emit them.
- `SerilogConfigurator.EnableSelfLog` also runs `SecretRedactingEnricher.Redact(msg)` before writing internal sink diagnostics.
