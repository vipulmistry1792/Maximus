# 10 — FDA 21 CFR Part 11 Controls & Operational Assessment

## 1. Controls Implemented & Preserved in Source Code

| 21 CFR Part 11 Control | Code Location | Status & Behavior |
| :--- | :--- | :--- |
| **§11.10(d) / §11.300(a) Unique User ID & Account Separation** | `Maximus.Auth.Infrastructure\SqlAuthRepository.cs`, `UserManagementService.cs` | Enforced via SQL unique username/UserId; `UserManagementService` blocks self-deletion, self-blocking, and self-deactivation, plus preserves special `IsBlocked=3` system records. |
| **§11.300(b) Password Policy, Expiry & Aging** | `Maximus.Auth.Core\Services\PasswordPolicyValidator.cs`, `PasswordExpiryService.cs` | Enforces configurable min/max length, uppercase/lowercase/numeric/symbol minimums, password history reuse checks, first-login forced change (`StatusCode=2`), and password expiry evaluation. |
| **§11.300(d) Loss Management & Lockout** | `Maximus.Auth.Core\Services\AccountLockoutService.cs`, `AuthenticationService.cs` | Enforces consecutive failed login lockout in SQL (`FailedLoginAttempts`, `LockoutDurationMinutes`) plus added 60-second sliding burst throttle (`15 failures/60s`). |
| **Cryptographic Password Storage & Plaintext Elimination** | `PasswordHasher.cs` | Default algorithm upgraded to `PBKDF2-HMAC-SHA256` (`100,000` iterations, 32-byte salt). Legacy CAPICOM hashes compare via fixed-time equality and transparently auto-upgrade to PBKDF2 upon successful login (`UpgradePasswordHashAsync`). Unconditional plaintext fallback disabled (`AllowPlaintextLegacyPasswords = false`). |
| **§11.10(e) / §11.200 Electronic Signatures & Audit Trails** | `AuditLoggerService.cs`, `WinCcAuditTrailRepository.cs`, `SecurityAuditService.cs` | Preserves time-stamped audit logging (`Action`, `Details`, `OldValue`, `NewValue`, `Reason`, `Result`, `Station`) into SQL and mirrors records into WinCC `CL_TRAILDATA`. |
| **Dual Operator Confirmation (4-Eyes Sign-Off)** | `IndustrialWriteAuthorizationService.cs` | Tags/nodes matching `Ccs:Security:RequireDualSignOffTags` require a distinct `SecondaryApproverUserName` alongside mandatory reason attribution. |

## 2. Regulatory Limitations & Procedural Dependencies
- **WinCC Legacy Hash Interop Window**: When `Maximus.Auth.WinCC.ini` specifies `HashAlgorithm = CAPICOM_SHA1` for legacy WinCC runtime co-existence, legacy hashes verify during the transition period. **Operational mandate:** switch `[Security] HashAlgorithm = PBKDF2` once legacy WinCC migration finishes so newly provisioned passwords never use MD2/SHA-1.
- **System Time Integrity (NTP) & SQL Server Immutability**: Code timestamps actions in UTC/station time, but Part 11 compliance requires plant Active Directory NTP synchronization, SQL Server `AuditHistory` / `CL_TRAILDATA` append-only table permissions (`DENY UPDATE, DELETE` for service accounts), and SOPs covering periodic audit-trail review.
- **MFA / TOTP**: Time-based One-Time Passwords are not natively implemented inside `Maximus.Auth` or `ConfigUI` in this release; physical badge/OS logon + unique DB credentials remain operational prerequisites.
- **Compliance Statement**: Software technical controls in `Maximus` *support* 21 CFR Part 11 technical readiness; formal regulatory compliance requires IQ/OQ/PQ computer system validation (GAMP 5) on the deployed customer environment.
