# 07 — ConfigUI Web Application Security

## 1. Authentication, Session & Transport Hardening (`src\Maximus.ConfigUI\Program.cs`)
- **Cookie Security**: Cookie `"__Maximus.Auth"` configured with `HttpOnly = true`, `SameSite = SameSiteMode.Lax`, `ExpireTimeSpan = TimeSpan.FromMinutes(Math.Max(5, SessionTimeoutMinutes))`, `SlidingExpiration = true`, `SecurePolicy = Always` when `EnforceHttps = true`, and server-side revocation check (`SessionRevocationRegistry`).
- **Deny-By-Default Fallback Policy**: When `Ccs:Security:RequireAuthentication` is `true` (default), all unannotated endpoints require an authenticated session. Only explicit `[AllowAnonymous]` login/setup/access-denied endpoints on `AccountController` are reachable pre-login.
- **Security Response Headers Middleware**: Injects `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy: camera=(), microphone=(), geolocation=()`, and a baseline `Content-Security-Policy` (`default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'`).
- **CORS & Rate Limiting**: Explicit `AllowedCorsOrigins` policy (disabled by default = same-origin only); `FixedWindow` rate limiters (`global` 120 req/min/IP and `login` 10 req/min/IP).

## 2. Controller-by-Controller RBAC & CSRF Coverage
Automated reflection verification (`ConfigUiControllers_AllNonAccountControllersEnforceAuthorizeAndAntiForgeryOnPost`) asserts across **all 13 MVC controllers**:
- **`AccountController`**: Anonymous `Login`, `Setup` (rate-limited `"login"`, `[ValidateAntiForgeryToken]`), authorized `Logout` (`[ValidateAntiForgeryToken]`), and `AccessDenied`.
- **`ServersController`, `TagsController`, `AlarmsController`, `MappingsController`, `MappingPostActionsController`, `LoggingController`, `WriteFailuresController`, `EquipmentController`, `TemplatesController`, `ReportingController`**: Class-level `[Authorize(Policy = CcsAuthPolicies.View)]` with `[Authorize(Policy = CcsAuthPolicies.Engineering)]` and `[ValidateAntiForgeryToken]` on every mutating `[HttpPost]` action (`Save`, `Delete`, `Toggle`, `Acknowledge`, `ImportCsv`, `BatchImportTags`, `ImportWinCcPreview`, `ImportWinCcCommit`, `BatchSave`, `ParseSfcExcel`, `Clone`, etc.).
- **`HomeController`**: Class-level `[Authorize(Policy = CcsAuthPolicies.View)]`.
- **`LicensingController`**: Class-level `[Authorize(Policy = CcsAuthPolicies.LicenseAdmin)]` restricting license inspection/upload to `SuperAdmin` and `SystemAdmin`.
- **AJAX CSRF Integration**: `_Layout.cshtml` embeds `<meta name="ccs-csrf-token" ... />` read by JSON `fetch()` callers (`opc-browser.js` -> `/Tags/BatchImportTags`, `Mappings/Batch.cshtml` -> `/Mappings/BatchSave` & `/Mappings/ParseSfcExcel`) sending `RequestVerificationToken`.

## 3. Input Validation, Upload & Export Protection
- **File Uploads**: `TagsController.ImportCsv` (.csv/.txt, 10 MB cap), `TagsController.ImportWinCcPreview` (50 MB cap), and `MappingsController.ParseSfcExcel` (.xlsx extension allowlist + 20 MB cap).
- **Path Traversal Guard**: `DesktopSettingsService.Resolve` and `Save` validate paths via `IsAllowedSettingsPath` against normalized base roots (`Maximus.Reporting.Desktop`, configured `DesktopAppSettingsPath`, `CCS_DESKTOP_APPSETTINGS`) and throw `UnauthorizedAccessException` otherwise.
- **CSV / Excel Formula Injection Mitigation**: `TagsController.ExportCsv` and `CsvTagLogger.Esc` neutralize cells beginning with `=`, `+`, `-`, `@`, `\t`, `\r` (unless strictly numeric floats like `-12.34`) by prefixing `'`.
