# 04 — Centralized Industrial Write Authorization Gateway

## 1. Design Principle
Industrial PLC/protocol writes represent physical actuation risk (batch disruption, equipment damage, safety interlock impact). Prior to hardening, `OpcConnectionManager.WriteAsync` passed values directly to protocol providers without policy verification. All writes now pass through `IIndustrialWriteAuthorizationService` (`src\Maximus.Application\Security\IndustrialWriteAuthorizationService.cs`) via `OpcConnectionManager.WriteAuthorizedAsync`.

## 2. The 10 Mandatory Write-Control Checks
`IndustrialWriteAuthorizationService.AuthorizeWriteAsync` enforces these checks sequentially (fail-closed):

1. **Authenticated Principal Check**: Rejects `IsAuthenticated == false`. Internal alarms (`ConnectionAlarmHostedService`) and background services use explicit `SecurityPrincipal.CreateSystemService(...)` tokens.
2. **Granular Role/Permission Check**: Verifies both `CcsPermissions.TagsWrite` and `CcsPermissions.PlcWrite`.
3. **Device Authorization & Policy Allowlist**: Verifies `principal.AllowedDevices` and optional `CcsSecurityOptions.AllowedWriteDeviceIds`.
4. **Read-Only Tag & Blocked Node Pattern Enforcement**: Rejects tags with `IsReadOnlyTag = true` or matching wildcard patterns in `CcsSecurityOptions.BlockedWriteNodePatterns` (e.g., `ns=2;s=Safety.*`, `DB99.*`).
5. **Data Type Compatibility**: Validates write payload compatibility against `TagDataType` (`Bool`, `Int`, `Long`, `Float`, `Double`, `String`, `DateTime`).
6. **Engineering Range Bounds**: Enforces optional `MinEngineeringValue` and `MaxEngineeringValue` limits.
7. **Device Operational State**: Rejects writes when the protocol provider is `Offline`, `Faulted`, or `Unknown`.
8. **Simulation vs. Production Separation**: When `IsSimulationMode == true` and `EnvironmentName == "Production"`, blocks non-service writes unless `AllowSimulationModeInProduction == true`.
9. **Dual Operator Confirmation (4-Eyes Principle)**: For tags/nodes matching `CcsSecurityOptions.RequireDualSignOffTags`, requires a non-empty `SecondaryApproverUserName` distinct from `Principal.UserName`. Evaluated **before** rate-limiting so denied requests cannot exhaust operator write quota.
10. **Sliding-Window Write Rate Limiting**: Enforces per-server write burst limits (`MaxWriteRatePerMinute`, default 120/min).

## 3. Audit Trail Integration
Every authorized (`Action = "PLC.Write.Allowed"`) and denied (`Action = "PLC.Write.Denied"`) decision emits a structured `SecurityAuditEvent` with correlation ID, operator identity, target resource (`ServerId/DeviceId/TagName (NodeId)`), and denial reason into `ISecurityAuditService` (`SecurityAuditService`), which logs to Serilog and persists hash-chained `AuditHistory` entries into SQL Server.
