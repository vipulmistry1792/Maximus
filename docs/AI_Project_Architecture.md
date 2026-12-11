# AI Project Architecture — Maximus Solution (`e:\Maximus`)

> **Discovery Basis**: Full source inspection of `e:\Maximus\Maximus.sln`, `e:\Maximus\Directory.Build.props`, `e:\Maximus\src\**`, and `e:\Maximus\db\**` (excluding `bin`, `obj`, `node_modules`). Zero secrets or credentials are included.

---

## 1. High-Level Layered Architecture

Maximus is an industrial data acquisition (OPC UA, OPC DA, Siemens S7, Modbus), alarm/audit logging, 21 CFR Part 11 authentication, energy management (EMS/OEE), and multi-head universal reporting platform structured across **27 source projects** and **3 runtime UI heads**:

```
+---------------------------------------------------------------------------------------------------+
|                                   UI / PRESENTATION HEADS                                         |
|  1. Web Configurator: Maximus.ConfigUI (ASP.NET Core MVC, net8.0-windows, Port/Kestrel)           |
|  2. Universal Web Reporting: Maximus.Reporting.Web (ASP.NET Core MVC + PWA, net8.0-windows)       |
|  3. Universal Desktop Studio: Maximus.Reporting.Universal.Desktop (WinForms + DevExpress 22.2)    |
|  4. Legacy Desktop Viewer: Maximus.Reporting.Desktop (WinForms + DevExpress 22.2, net8.0-windows) |
|  5. WinCC COM Controls: Maximus.Reporting.Universal.WinCC / WinCC / BlenderWinCC (net48 ActiveX)  |
|  6. WinCC / WPF Auth Dialogs: Maximus.Auth.WinCC (net48), Maximus.Auth.Wpf (net8.0-windows;net48) |
+---------------------------------------------------------------------------------------------------+
                 |                                      |                              |
                 v                                      v                              v
+---------------------------------+   +----------------------------------+   +-----------------------+
|   CORE / ENGINE / AI / TWIN     |   |      APPLICATION & WORKER        |   |   AUTH & SECURITY     |
| - Maximus.Core (net8.0)         |   | - Maximus.Application (net8.0)   |   | - Maximus.Auth.Core   |
| - Maximus.Configuration (net8.0)|   | - Maximus.Services (net8.0-win)  |   |   (net8.0;net48)      |
| - Maximus.Reporting.Engine      |   | - Maximus.Worker (Win Service)   |   | - Maximus.Auth.Infra  |
|   (net8.0-windows;net48)        |   | - Maximus.Licensing (net8.0)     |   |   (net8.0;net48)      |
| - Maximus.AI (net8.0-windows)   |   | - Maximus.Notifications (net8.0) |   | - RbacAuthorization   |
| - Maximus.Predictive            |   |                                  |   | - SecretProtection    |
| - Maximus.DigitalTwin           |   |                                  |   | - IndustrialWriteAuth |
+---------------------------------+   +----------------------------------+   +-----------------------+
                 \                                      |                              /
                  v                                     v                             v
+---------------------------------------------------------------------------------------------------+
|                                   INFRASTRUCTURE & DATA ACCESS                                    |
| - Maximus.Infrastructure (net8.0): RBAC, DPAPI SecretProtectionService, CertificateValidation     |
| - Maximus.Infrastructure.Sql (net8.0): EF Core CcsDbContext (31 DbSets), Dapper ReportService,    |
|   SqlConfigurationStore, DynamicMappingSink, CommonRecipeService, AlarmSink, AuditRepository      |
| - Maximus.Infrastructure.Opc (net8.0-windows): OpcConnectionManager, OPC UA/DA, S7, Modbus        |
| - Maximus.Infrastructure.Csv / Logging: CSV tag logger, Serilog sink                              |
| - SQL Server (Primary CCS + Archive + Auth DBs), ODBC, WinCC Alarm/Tag Archives, CSV, REST JSON   |
+---------------------------------------------------------------------------------------------------+
```

---

## 2. Technology Stack & Tooling Constraints

| Layer | Exact Technology / Target Framework | Notes |
|---|---|---|
| Language & Compiler | C# (`LangVersion=12`), `Nullable=enable`, `ImplicitUsings=enable` (`Directory.Build.props`) | Applies across SDK-style projects |
| Web Applications | ASP.NET Core MVC + Razor (`net8.0-windows`) | `Maximus.ConfigUI` (Cookie auth + CSRF + Rate Limiting), `Maximus.Reporting.Web` (MVC + REST `/api/...` + PWA) |
| Desktop Applications | WinForms + DevExpress `22.2.3` (`net8.0-windows`) | Local NuGet feed at `C:\Program Files\DevExpress 22.2\Components\System\Components\Packages` |
| WinCC Controls | .NET Framework 4.8 (`net48`) COM/ActiveX + `System.Data.SqlClient` | Must avoid `Microsoft.Data.SqlClient` and incompatible NuGet packages |
| Shared Reporting Engine | Multi-targeted `net8.0-windows;net48` (`Maximus.Reporting.Engine`) | Shared models, providers, templates, DevExpress 22.2 XtraReports, compliance, logbooks, scheduler |
| `AI / Predictive / Twin / Agent` | `net8.0-windows` (`Maximus.AI`, `Maximus.Predictive`, `Maximus.DigitalTwin`) | `HttpOpenAiCompatibleClient` (`LocalOffline`, `LocalOllama`, `OpenAICompatible`, `AzureOpenAI`, `Gemini`), `AutonomousAiAgentService` (`SharedReportingTools` + `ConfigUiAgentTools`) |
| Persistence | EF Core + Dapper (`Maximus.Infrastructure.Sql`), `System.Data.SqlClient` / ADO.NET (`Engine`), SQL Server SPs (`Auth.Infrastructure`) | Parameterized queries enforced across Dapper, EF Core, and `IDataSourceProvider` |
| Background Processing | `Microsoft.Extensions.Hosting` (`Maximus.Services`, `Maximus.Worker`) | Windows Service with lease coordination (`IWorkerLeaseCoordinator`) |

---

## 3. Existing Authentication & Security Architecture

1. **Web Auth & Policies (`Maximus.ConfigUI\Services\ConfigUiAuthService.cs`)**:
   - Cookie authentication backed by `AuthenticationService` (21 CFR Part 11 SQL stored procedures) with DPAPI-protected PBKDF2-HMAC-SHA256 local admin store fallback when Auth tables are absent.
   - `SessionRevocationRegistry` tracks revoked `ccs:sid` and user-level invalidation timestamps (`ccs:iat`).
   - Policies in `CcsAuthPolicies`: `RequireView`, `RequireEngineering`, `RequireDeviceWrite`, `RequireLicenseAdmin`, `RequireSecurityAdmin`, `RequireAuditView`.
   - CSRF protection (`ValidateAntiForgeryToken` + `<meta name="ccs-csrf-token">`) and login rate limiting (`[EnableRateLimiting("login")]`).
2. **RBAC (`Maximus.Core\Security\SecurityContracts.cs` & `Maximus.Infrastructure\Security\RbacAuthorizationService.cs`)**:
   - 9 Roles in `CcsRoles`: `SuperAdmin`, `SystemAdmin`, `SecurityAdmin`, `Engineer`, `Operator`, `Maintenance`, `Viewer`, `Auditor`, `SystemService`.
   - 21 Permissions in `CcsPermissions`: `Users.*`, `Roles.Manage`, `Devices.*`, `Tags.*`, `PLC.Write`, `Alarms.*`, `Configuration.*`, `Reports.*`, `Audit.View`, `Security.Manage`, `Licenses.Manage`.
   - Deny-by-default authorization (`Authorize(SecurityPrincipal, permission, deviceId)`).
3. **Industrial Write Gateway (`Maximus.Application\Security\IndustrialWriteAuthorizationService.cs`)**:
   - 10 mandatory safety controls before any PLC write: authenticated identity, `Tags.Write` + `PLC.Write` permissions, device allowlist, tag/node blocklist, type check, engineering range bounds, device online state, sim/prod separation, rate limit, and optional 4-eyes confirmation.
4. **Multi-Site Tenant Isolation (`Maximus.Reporting.Engine\Security\TenantIsolationService.cs`)**:
   - Enforces `OrganizationId` / `CompanyId` / `SiteId` / `DepartmentId` isolation on DataSources, Reports, cache keys, storage paths, and SQL query parameters.
5. **Existing AI Guardrails (`Maximus.AI\AiReportingAssistantService.cs`)**:
   - `SensitiveDataRedactor` strips secrets before external LLM calls.
   - `AiUsageAuditEntry` logs prompts, responses, and human review decisions (`MarkHumanReviewed`).
   - Strict separation: AI outputs `IsAdvisoryOnly = true`, `RequiresHumanReview = true`, cannot run raw SQL or approve GMP records.

---

## 4. Deployment & Runtime Characteristics

- **ConfigUI & Worker Coupling**: `Maximus.Worker` runs as a Windows Service polling `ConfigWatcherHostedService` -> `SqlConfigurationStore.GetLastChangedUtcAsync` -> invalidates hot-path cache and hot-reloads `OpcConnectionManager`. `ConfigUI` manages DB config tables (`ServerConfiguration`, `TagMaster`, `TagConfiguration`, `AlarmConfiguration`, `TagWriteMapping`, etc.) and edits `DesktopAppSettingsPath` with atomic backup/restore.
- **Universal Reporting Web & Desktop**: Configured via `"Maximus"` (or fallback `"Ccs"`) section in `appsettings.json` (`UnifiedReportingConfig` + DB tables in migrations `008`/`013..024`). Works offline without AI keys (`AiProviderKind.LocalOffline`) and without cloud dependencies.
- **Standalone Offline Runtime Guarantee**: Deployed binaries must run via standard DI without Visual Studio, source code access, or dev-only tools.
