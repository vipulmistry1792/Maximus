# 01 — Enterprise Security Architecture & Trust Boundaries

## 1. Architectural Security Model
The `Maximus` solution follows an 11-module layered architecture designed to enforce defense-in-depth across Information Technology (IT) management interfaces and Operational Technology (OT) field networks. All security contracts and domain invariants originate in `Maximus.Core` (`E:\Maximus\src\Maximus.Core\Security\SecurityContracts.cs`) with zero reverse dependencies on infrastructure implementations.

```
[Browser / Admin Workstation]  ── HTTPS/Cookie + CSRF + Rate Limit ──>  [Maximus.ConfigUI (.NET 8 MVC)]
                                                                               │
[WinCC SCADA HMI Stations]     ── COM/.NET 4.8 In-Process ───────────>  [Maximus.Auth.WinCC / Reporting]
                                                                               │
[Windows SCM / Localhost:HealthPort] ──>  [Maximus.Worker (.NET 8 Service)] <──────┘
                                                │
             ┌──────────────────────────────────┼──────────────────────────────────┐
             ▼                                  ▼                                  ▼
   [SQL Server / Store-Forward]      [Industrial Write Gateway]          [Serilog / CSV / Notifications]
   (Parameterised + DPAPI Conn)      (10-Check Authorization Engine)      (Redacted Secrets + Safe CSV)
                                                │
                                                ▼
   [OT Field Networks: OPC UA | S7 | Modbus TCP/RTU | EtherNet/IP | MQTT | BACnet/IP | OPC DA | Sim]
```

## 2. Trust Boundaries (`TrustBoundary`)
`Maximus.Core.Security.TrustBoundary` codifies six security boundaries across the platform:

1. **`PublicWebUi`**: Unauthenticated edge (`/Account/Login`, `/Account/Setup`, `/Account/AccessDenied`). Protected by strict IP rate limiting (`LoginRateLimitPerMinute = 10`) and anti-forgery validation.
2. **`AuthenticatedConfigUi`**: Cookie-authenticated ASP.NET Core MVC administrative control plane. Protected by `RequireAuthentication = true` fallback policy, HttpOnly/SameSite cookies, `SessionRevocationRegistry`, security HTTP headers, and role-based controller/action authorization.
3. **`ServiceControlPlane`**: Background `Maximus.Worker` orchestration (`OpcCollectorHostedService`, `QueueWriterHostedService`, `HeartbeatHostedService`, `WatchdogHostedService`, `ConnectionAlarmHostedService`). Explicitly runs under `CcsRoles.SystemService` principals (`SecurityPrincipal.CreateSystemService(...)`) rather than ambient bypasses.
4. **`DatabaseStorage`**: Configuration and telemetry persistence (`Maximus.Infrastructure.Sql`). Uses EF Core parameterized LINQ, SQL identifier whitelisting (`DomainValidation.IsSafeSqlIdentifier` / `DynamicMappingSink.SafeIdent`), and retry-safe execution strategies (`EnableRetryOnFailure`).
5. **`OtFieldNetwork`**: Industrial protocol drivers (`Maximus.Infrastructure.Opc`). Segregated by protocol-specific validation (`OpcUaProvider`, `MqttProvider`, `S7Provider`, `ModbusProvider`, `EtherNetIpProvider`, `BacnetProvider`, `OpcDaProvider`) and gated by `IIndustrialWriteAuthorizationService`.
6. **`LocalHostStorage`**: Protected secret stores (`configui_admins.dpapi.json`), INI configuration files, CSV archives, and rotating Serilog logs.

## 3. Core Security Contracts (`Maximus.Core.Security`)
All cross-module authorization, credential protection, certificate checking, and audit contracts live in `src\Maximus.Core\Security\SecurityContracts.cs`:
- **`CcsRoles`**: `SuperAdmin`, `SystemAdmin`, `SecurityAdmin`, `Engineer`, `Operator`, `Maintenance`, `Viewer`, `Auditor`, and `SystemService`.
- **`CcsPermissions`**: 21 fine-grained permissions spanning Users, Roles, Devices, Tags, `PLC.Write`, Alarms, Configuration, Reports, Audit, Security, and Licensing.
- **`SecurityPrincipal`**: Immutable record holding `UserId`, `UserName`, `Roles`, `IsAuthenticated`, `IsSystemService`, `SourceIp`, `CorrelationId`, `ExplicitPermissions`, and optional horizontal `AllowedDevices` scope. Defaults to `SecurityPrincipal.Anonymous` (`IsAuthenticated: false`).
- **Interfaces**: `IPermissionService`, `IAuthorizationService`, `ISecurityService`, `ISecretProtectionService`, `ICredentialProvider`, `ISecurityAuditService`, `ICertificateValidationService`, `IIndustrialWriteAuthorizationService`.
- **`DomainValidation`**: Centralizes SQL identifier regex checking, business key checks, and spreadsheet formula injection checks (`HasDangerousFormulaPrefix` / `SanitizeSpreadsheetCell`).
