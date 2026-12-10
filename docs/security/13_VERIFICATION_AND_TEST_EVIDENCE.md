# 13 — Build Verification & Automated Security Test Evidence

## 1. Automated Test Suite Results (Executed After Final Edits)

| Test Suite | Command | Passed | Failed | Skipped | Total | Coverage Scope |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- |
| **`Maximus.SecurityTests`** | `dotnet test tests\Maximus.SecurityTests\Maximus.SecurityTests.csproj -c Release` | **38** | 0 | 0 | **38** | Auth/PBKDF2/plaintext-block, throttling, self-destruct block, DPAPI store bootstrap, session revocation, RBAC & device scoping, 10-check PLC write gateway + audit, X.509 cert validation, S7 rack/slot, OPC DA ProgID, Modbus/EIP/BACnet/MQTT readOnly & ACLs, MQTT packet DoS guard, DPAPI/env/redaction, Serilog enricher, CSV/domain formula sanitization, path traversal block, RSA license tampering, reflection audit of `[Authorize]` + CSRF `[ValidateAntiForgeryToken]` across `Maximus.ConfigUI` controllers. |
| **`Maximus.Auth.Tests`** | `dotnet test tests\Maximus.Auth.Tests\Maximus.Auth.Tests.csproj --no-restore` | **32** | 0 | 0 | **32** | Existing 21 CFR Part 11 `PasswordHasher` (CAPICOM + PBKDF2), `AuthenticationService` (lockout, expiry, first-login, transparent SHA1 upgrade), `PasswordPolicyValidator`, `AccountLockoutService`. |
| **`Maximus.ProtocolTests`** | `dotnet test tests\Maximus.ProtocolTests\Maximus.ProtocolTests.csproj -c Release` | **23** | 0 | 0 | **23** | `OpcProviderFactory`, startup concurrency isolation, Modbus TCP/RTU, EtherNet/IP, MQTT, BACnet, OPC UA, OPC DA, Simulation, and 25,000-tag benchmark tests. |
| **`Maximus.IntegrationTests`** | `dotnet test tests\Maximus.IntegrationTests\Maximus.IntegrationTests.csproj --no-restore` | **15** | 0 | 0 | **15** | End-to-end SQL/pipeline integration tests. |
| **`Maximus.UnitTests`** | `dotnet test tests\Maximus.UnitTests\Maximus.UnitTests.csproj -c Release` | **61** | 0 | 0 | **61** | Pipeline, Deadband, S7Address, Licensing, Audit, DynamicReporting, MultiConditionTriggers, EnergyManagement, and `MultiDatabaseProviderTests` (`SqlServer`, `PostgreSql`, `Sqlite`, `Oracle`). |

## 2. Build Verification Matrix

| Target / Project | Toolchain | Configuration | Result | Notes |
| :--- | :--- | :---: | :---: | :--- |
| **`Maximus.Worker.csproj`** (`Maximus.DataService.dll`) | `dotnet build` (.NET 8) | Release | **Succeeded** | 0 Errors (all core/app/infra/protocol/SQL projects built cleanly, including `Oracle.EntityFrameworkCore`). |
| **`Maximus.ConfigUI.csproj`** | `dotnet build` (.NET 8) | Release | **Succeeded** | 0 Errors; multi-provider `DbConnectionStringBuilder` and `EnergyAnalyticsService` verified. |
| **`Maximus.Auth.WinCC.csproj`** | VS MSBuild 18 (`net48`) | Release | **Succeeded** | Outputs built in `bin\Release\net48\`. |
| **`Maximus.Reporting.BlenderWinCC.csproj`** | VS MSBuild 18 (`net48`) | Release | **Succeeded** | Built `Maximus.Reporting.BlenderWinCC.dll` with `System.Data.SqlClient` + `System.Security` preserved. |
| **`Maximus.Reporting.WinCC.csproj`** | VS MSBuild 18 (`net48`) | Release | Pre-existing `DXPaperKind` error | All security-modified files compiled with 0 errors; fails only in 4 untouched DevExpress `PaperKind` report files under `DevExpress 25.1.3`. |
| **`Maximus.Reporting.Desktop.csproj`** | `dotnet build` (.NET 8) | Debug | Pre-existing `DXPaperKind` error | Same pre-existing DevExpress `22.2.3` -> `25.1.3` `CS0266` mismatch. |
