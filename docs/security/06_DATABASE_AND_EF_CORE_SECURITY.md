# 06 — Database & EF Core Security Architecture

## 1. Secret-Protected Context Provisioning (`CcsDbContextFactory`)
`E:\Maximus\src\Maximus.Infrastructure.Sql\Factory\CcsDbContextFactory.cs` resolves connection strings via `SecretProtectionService.ResolveConnectionString(...)` before handing them to SQL Server, PostgreSQL, SQLite, MySQL, or Oracle providers. This ensures `Password=dpapi:...` and `Password=env:...` tokens work uniformly without plaintext secrets in `appsettings.json`.

## 2. Retry-Safe Transaction Discipline (`EnableRetryOnFailure`)
`CcsDbContextFactory` enables SQL Server connection resiliency (`EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10))`). To prevent `InvalidOperationException` and ensure ACID correctness across retried transient failures, **all manual multi-step database transactions** across ConfigUI (e.g., `TagsController.ImportWinCcCommit`, `MappingsController.BatchSave`, schema provisioning) wrap `BeginTransactionAsync` inside:
```csharp
await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () => { ... });
```

## 3. SQL Injection Prevention
- **EF Core / ADO.NET Parameterization**: All ConfigUI CRUD controllers, `SqlConfigurationStore`, `Maximus.Auth.Infrastructure` (`SqlAuthRepository` stored procedures via `SqlParameter`), and `Maximus.Reporting.*` (`SqlHelper` using `@parameter` binding via `System.Data.SqlClient`) enforce strict parameter binding.
- **Dynamic Table Sink Whitelisting (`DynamicMappingSink` & `TargetTableProvisioner`)**: Dynamic batch/recipe table mappings validate every schema, table, and column name against strict SQL identifier regexes (`SafeIdent`: `^[A-Za-z_][A-Za-z0-9_#$]{0,127}$`) and `DomainValidation.IsSafeSqlIdentifier` before constructing provider-quoted (`[...]`, `` `...` ``, `"..."`) SQL targets with bound parameters (`@p` / `:p` with `BindByName = true` on Oracle).
- **Reporting Custom SQL Guard (`DesktopSettingsService`)**: Validates user-editable reporting queries against `AllowedParameters` and explicitly forbids DML/DDL/admin verbs (`INSERT`, `UPDATE`, `DELETE`, `DROP`, `EXEC`, `XP_CMDSHELL`, `BACKUP`, `RESTORE`, etc.).

## 4. Database Package Alignment
- `Maximus.ConfigUI.csproj` updated `Microsoft.Data.SqlClient` from `5.1.5` to `5.2.2`, aligning across `.NET 8` modules and eliminating package downgrade warnings (`NU1605`).
- `.NET Framework 4.8` WinCC components (`Maximus.Auth.Infrastructure` on `net48`, `Maximus.Reporting.BlenderWinCC`, `Maximus.Reporting.WinCC`) strictly preserve built-in `System.Data.SqlClient` to prevent WinCC host assembly load failures.
