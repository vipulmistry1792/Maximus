# 03 — Identity, RBAC & 21 CFR Part 11 Authentication Hardening

## 1. Enterprise RBAC Matrix (`RbacAuthorizationService`)
Implemented in `src\Maximus.Infrastructure\Security\RbacAuthorizationService.cs` with deny-by-default semantics:
- **Unauthenticated Principals**: `SecurityPrincipal.Anonymous` returns `Allow = false` for all permissions.
- **Separation of Duties**:
  - `SecurityAdmin`: Manages users, roles, security policies, and audit viewing (`Users.*`, `Roles.Manage`, `Security.Manage`, `Audit.View`) — explicitly **denied** `PLC.Write` and `Tags.Write`.
  - `SystemAdmin`: Manages devices, licenses, configuration, reports — **denied** `PLC.Write`, user creation/deletion, and security policy edits.
  - `Engineer`: Configures devices/tags/alarms/mappings/templates and holds `PLC.Write`, `Tags.Write`.
  - `Operator`: Operates tags, alarms, reports, and holds `PLC.Write`, `Tags.Write` (constrained by optional `AllowedDevices`).
  - `Maintenance` / `Viewer` / `Auditor`: Read-only operational/audit roles **denied** `PLC.Write` and `Configuration.Update`.
- **Device-Level Boundary Check**: When `principal.AllowedDevices` is populated (non-SystemService), `RbacAuthorizationService.Authorize(..., deviceId)` blocks horizontal access to any device outside the assigned scope.

## 2. ConfigUI Authentication & Session Management
Implemented in `src\Maximus.ConfigUI\Services\ConfigUiAuthService.cs` and `Controllers\AccountController.cs`:
1. **Primary Mode (SQL Part 11 Auth)**: When `dbo.Users` exists in the configured SQL Server database, `ConfigUiAuthService` delegates authentication directly to `Maximus.Auth.Infrastructure.AuthenticationService`, mapping database roles (`SuperAdmin`, `Admin`/`Supervisor`, `Engineer`, `Operator`, `Maintenance`, `Auditor`) to `CcsRoles` claims.
2. **Stand-Alone / Pre-Provisioning Mode (`/Account/Setup`)**: When SQL Auth tables are not provisioned yet, `ConfigUiAuthService` uses a **DPAPI-encrypted PBKDF2-HMAC-SHA256 JSON store** (`%ProgramData%\Velox\CCS\configui_admins.dpapi.json`). Setup enforces minimum 10-character complexity via `PasswordPolicyValidator`. Zero hardcoded or default backdoor passwords exist.
3. **Session Revocation (`SessionRevocationRegistry`)**: Supports instant per-session (`RevokeSession`) and per-user watermark (`RevokeAllForUser`) revocation checked on every request inside `CookieAuthenticationEvents.OnValidatePrincipal`.

## 3. Hardening of `Maximus.Auth.Core` & `Maximus.Auth.Infrastructure`
- **`PasswordHasher` (`src\Maximus.Auth.Core\Services\PasswordHasher.cs`)**:
  - Default parameterless constructor now sets `useCapicomSha1 = false` (**PBKDF2-HMAC-SHA256**, 100,000 iterations, 32-byte random CSPRNG salt). WinCC INI deployments explicitly passing `"CAPICOM_SHA1"` continue to operate cleanly without breaking legacy WinCC accounts.
  - Removed the unconditional plaintext password fallback (`string.Equals(password, storedHash)`), now gated behind `AllowPlaintextLegacyPasswords = false` (must be opted into explicitly only during offline migration).
  - Upgraded CAPICOM MD2/SHA-1/MD5 string verification comparisons to fixed-time `FixedTimeEqualsIgnoreCase` to mitigate timing side channels.
  - Preserved transparent upgrade to salted PBKDF2 in `AuthenticationService` whenever `IsLegacyHash` returns true.
- **`AuthenticationService` (`src\Maximus.Auth.Infrastructure\AuthenticationService.cs`)**:
  - Preserved all 4 WinCC return status codes (`1=Success`, `2=PasswordChangeRequired/Expired`, `3=Locked`, `4=InvalidCredentials`).
  - Added an in-memory per-username 60-second sliding failure throttle (blocks at 15 failures in 60s with `"LoginThrottled"` audit record) to limit rapid brute-force bursts prior to or across DB lockouts.
- **`UserManagementService` (`src\Maximus.Auth.Infrastructure\UserManagementService.cs`)**:
  - Blocked self-deletion, self-blocking, and self-deactivation by administrators (`modifiedBy == username` / `deletedBy == username`) alongside existing `IsBlocked == 3` system account protection.
