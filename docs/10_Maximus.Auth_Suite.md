# 10 · Authentication & User Management Suite Developer Guide (`Maximus.Auth.*`)

- **Projects:**
  - `src\Maximus.Auth.Core\Maximus.Auth.Core.csproj` (`net8.0;net48`)
  - `src\Maximus.Auth.Infrastructure\Maximus.Auth.Infrastructure.csproj` (`net8.0;net48`)
  - `src\Maximus.Auth.Wpf\Maximus.Auth.Wpf.csproj` (`net8.0-windows;net48`)
  - `src\Maximus.Auth.WinCC\Maximus.Auth.WinCC.csproj` (`net48`)

---

## Architecture Overview

A clean multi-targeted 21 CFR Part 11 user authentication, RBAC group permission, password aging, lockout, and electronic audit-trail module usable both in `.NET 8` desktop apps and inside **Siemens WinCC Runtime** via COM/`.NET Control`.

```
WinCC Graphics Designer / WPF Host
   └─> CcsAuthControl (Maximus.Auth.WinCC, net48 WinForms ElementHost + DevExpress forms)
         └─> ViewModels & Views (Maximus.Auth.Wpf, MVVM)
               └─> SqlAuthRepository & AuthenticationService (Maximus.Auth.Infrastructure)
                     └─> PasswordHasher / Lockout / Expiry / Policy (Maximus.Auth.Core)
```

---

## Project Breakdown

### 1. `Maximus.Auth.Core` (`net8.0;net48`)
- **`Models\`:** `UserAccount`, `GroupPermission`, `SecuritySettings`, `CommonModels`.
- **`Services\`:**
  - `PasswordHasher.cs` — Salted cryptographic hashing & verification.
  - `PasswordPolicyValidator.cs` — Enforces minimum length, uppercase/lowercase/digit/special rules & password history.
  - `PasswordExpiryService.cs` — Calculates expiration dates and grace/warning intervals.
  - `AccountLockoutService.cs` — Tracks failed attempts and lockout duration.

### 2. `Maximus.Auth.Infrastructure` (`net8.0;net48`)
- `IAuthRepository.cs` / `SqlAuthRepository.cs` — Stored-procedure / SQL CRUD defined in `db\blender\Auth_Schema_And_Procedures_CCS720.sql`.
- `AuthenticationService.cs`, `UserManagementService.cs`, `SecuritySettingsService.cs`.
- `IWinCcAuditTrailRepository.cs` / `WinCcAuditTrailRepository.cs` / `AuditLoggerService.cs` — Logs every login, failed attempt, lockout, password change, and permission change.

### 3. `Maximus.Auth.Wpf` (`net8.0-windows;net48`)
- MVVM `ViewModels\` + `Views\` (`LoginView`, `ActiveSessionView`, `UserManagementView`, `ChangePasswordView`, `SecuritySettingsView`, `AuditLogView`), `RelayCommand`, `IndustrialTheme.xaml`.

### 4. `Maximus.Auth.WinCC` (`net48`)
- **`CcsAuthControl.cs`:** `[ComVisible(true)]`, `ProgId("CCS.Auth.WinCC.CcsAuthControl")`. Hosts WPF/DevExpress forms (`Forms\DevExpressLoginForm.cs`, `DevExpressUserManagementForm.cs`, etc.), manages `_sessionInactivityTimer` auto-logout, and raises COM events (`LoginCompleted`, `SessionExpired`, `RequestClose`).
- **`Configuration\AuthIniConfig.cs` / `Maximus.Auth.WinCC.ini`:** Loads SQL Server connection string & timeout options.
- **`wincc-scripts\`:** Ready-to-use WinCC VBScript triggers (`LOGIN_CHECK.vbs`, `AutoLogout_Check.vbs`, `UserManagement_Open.vbs`).

---

## Coding Rules for Developers

1. **Multi-Targeting Discipline (`net8.0;net48`):** Keep `Maximus.Auth.Core` and `Maximus.Auth.Infrastructure` compatible with C# features supported on both `net8.0` and `net48` (use `System.Data.SqlClient` or `#if NET48` where APIs differ).
2. **Audit Everything:** Every state-mutating auth action (`CreateUser`, `ChangePassword`, `Unlock`, `GroupChange`, `FailedLogin`) must go through `IAuditLoggerService` / `WinCcAuditTrailRepository`.
3. **Never Hardcode Credentials:** Always route authentication through `AuthenticationService` + `SqlAuthRepository`.
