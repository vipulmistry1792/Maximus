# 09 — Reporting & WinCC Classic Control Security (`Maximus.Reporting_*`)

## 1. `.NET Framework 4.8` & WinCC COM Architectural Constraints
`Maximus.Reporting.BlenderWinCC`, `Maximus.Reporting.WinCC`, and `Maximus.Auth.WinCC` run in-process inside Siemens WinCC Graphics Designer / WinCC Runtime (`.NET Framework 4.8`) and are registered for COM (`RegAsm.exe /codebase /tlb`).
- **Database Driver Continuity**: All three WinCC controls continue to use built-in `System.Data.SqlClient` cleanly with parameterized queries (`SqlHelper.AddParameters`), avoiding `.NET 8`-only libraries or `Microsoft.Data.SqlClient` binding-redirect failures.
- **Framework Secret Resolution**: Added standard GAC `<Reference Include="System.Security" />` so `AuthIniConfigReader`, `Maximus.Reporting.BlenderWinCC.Configuration.WinCcConfigLoader`, and `Maximus.Reporting.WinCC.Configuration.WinCcConfigLoader` resolve `env:VAR` and `dpapi:` secrets with identical `DataProtectionScope.LocalMachine` entropy (`"Maximus.DataService::Secrets::v1"`) across `.NET 8` and `.NET Framework 4.8`.

## 2. Elimination of Hardcoded Passwords & Report Designer Hardening
- **Removed Hardcoded Default Secrets**: Removed hardcoded `"Velox@123"` (`Maximus.Reporting.BlenderWinCC`, `Maximus.Reporting.WinCC`) and `"admin"` (`Maximus.Reporting.Desktop`) fallback defaults from `SecurityOptions.DesignerPassword` and `CcsReportControl.cs`. `AllowReportDesign` now defaults to `false`.
- **Hardened `PasswordPromptForm.cs`** (both `BlenderWinCC` and `WinCC`):
  - Denies unlock if `DesignerPassword` is empty/unconfigured (no silent fallback password).
  - Supports salted `PBKDF2:<iterations>:<saltHex>:<hashHex>` (HMAC-SHA256 via `Rfc2898DeriveBytes`) hashes in INI/appsettings alongside fixed-time SHA-256 comparison (`FixedTimeEqualsBytes`).
  - Adds a 5-failure client lockout (30-second cooldown) against UI brute force.

## 3. CSV Formula Injection Protection in WinCC Archive Exports
In both `Maximus.Reporting.BlenderWinCC\UI\WinCcArchiveDataPreviewForm.cs` and `Maximus.Reporting.WinCC\UI\WinCcArchiveDataPreviewForm.cs`, `ExportToCsv()` now routes header captions, timestamps, flags, and `TagName` values through `SanitizeCsvCell(...)` (prefixing `'` when non-numeric string values begin with `=`, `+`, `-`, `@`, `\t`, or `\r`), preventing Excel macro/DDE command execution when viewing exported archive CSV files.
