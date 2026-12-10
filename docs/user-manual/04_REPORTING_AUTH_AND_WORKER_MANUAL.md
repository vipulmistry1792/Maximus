# Maximus — Complete Software User Manual
## Part 4: Reporting Suite, Authentication Suite (21 CFR Part 11), & Worker Service

---

## A. Reporting Suite (`Maximus.Reporting.WinCC`, `Maximus.Reporting.BlenderWinCC`, `Maximus.Reporting.Desktop`)

The Reporting Suite provides controlled Batch, Alarm, and Audit Trail reports powered by DevExpress 22.2 (`XtraReport`).
- **`Maximus.Reporting.WinCC`** & **`Maximus.Reporting.BlenderWinCC`**: `.NET Framework 4.8` ActiveX/COM controls (`CcsReportControl`) embedded inside Siemens WinCC Explorer V7.5 / V8 screens (`System.Data.SqlClient`).
- **`Maximus.Reporting.Desktop`**: Standalone `.NET 8` Windows Forms application (`MainForm`) with the same core reporting features.

### 1. Main Ribbon Shell (`CcsReportControl` / `MainForm`)
Up to four Ribbon tabs appear at the top (controlled by **WinCC user rights** AND **`[UI]` Show/Hide settings** in the INI configuration):
1. **Batch Reports** (`_batchPage`) — Shown when `_user.BatchEnabled` AND `[UI] ShowBatchTab = true`.
2. **Alarms** (`_alarmPage`) — Shown when `_user.AlarmEnabled` AND `[UI] ShowAlarmTab = true`.
3. **Audit** (`_auditPage`) — Shown when `_user.AuditEnabled` AND `[UI] ShowAuditTab = true`.
4. **Designer & Settings** (`_designerPage`) — Password-protected engineering tools.

> If the configured `DefaultTab` is hidden or disabled, the control automatically opens the first visible tab.

#### Tab 1: Batch Reports Workspace
- **Filters:** Date range (`From Date` / `To Date`), `Batch Number`, `Product Name`, `Recipe Name`, `Refresh` button.
- **Grid:** Lists batches from SQL Server (`BatchId`, `RecipeName`, `ProductName`, `LotNo`, `StartTime`, `EndTime`, `Duration`, `StartUser`, `EndUser`, `CheckedBy`, `ApprovedBy`).
- **Ribbon Buttons:**
  - **Preview (`_batchPreviewButton`):** Opens the DevExpress Document Viewer (can prompt for section selection via `BatchBandSelectorForm` if `AskPopupPreview = true`).
  - **Print (`_batchPrintButton`):** Sends the controlled report directly to the default/selected printer.
  - **Export (`_batchExportButton`):** Exports to PDF, Excel (`.xlsx`), or CSV into `ExportDirectory`.
  - **Sign Off:** Opens `SignOffForm` allowing QA/Supervisors to enter username, password, and signature meaning (`Checked By` / `Verified By` / `Approved By`), removing the `DRAFT` watermark once approved.
- **Batch Report Document (`BatchReportDocument`) Structure:**
  - **Cover Page:** Site Name, Machine Model, Serial Number (`_opts.SerialNumber`), Equipment ID, Company Logo, Customer Logo, Printed On / Printed By.
  - **Repeating Page Header (`IdentityHeader`):** Appears on every content page with `Recipe Name`, `Batch Number`, `Product Name`, `Batch Start`, `Start User`, `Batch Stop`, `End User`, `Duration`, **`Machine Serial No`**, and optional `Batch Size` / `Lot No`.
  - **Content Sections:** Batch Summary, Recipe Parameters / Setpoints, Process Data Log, Trend Charts, Batch Alarms, Reason for Change, Audit Trail, Electronic Signatures.

#### Tab 2: Alarms Workspace
- **Controls:** Date range picker (`AlarmRangeForm`), Alarm Class/Machine filter, **Load Alarms**, **Preview**, **Print**, **Export** (`AlarmReportDocument`).

#### Tab 3: Audit Trail Workspace
- **Controls:** Date range picker (`AuditRangeForm`), User/Event filter, **Load Audit**, **Preview**, **Print**, **Export** (`AuditReportDocument`).
- **Columns:** Configurable via `[AuditColumns]` in INI (`Date`, `Time`, `Event`, `OldValue`, `NewValue`, `UserName`, etc.).

#### Tab 4: Designer & Configuration (`IniConfigEditorForm`)
Clicking **Configuration Settings** (password-protected via `PasswordPromptForm`, default `[Security] DesignerPassword`) opens `IniConfigEditorForm` with 11 organized tabs:
1. **Database Connections (`[CCS]`, `[Audit]`, `[Alarm]`):** Connection strings, command timeouts, UTC offsets, max trend rows/series.
2. **Machine Details (`[Report]`):** Machine Model, Site/Facility, **Serial Number**, Equipment ID, Company Name, System Name, Equipment Name, Footer Text, Logo paths.
3. **Report Layout & Sections (`[Report]` & `[UI]`):**
   - Cover page toggle, Show Empty Sections, Dynamic Reporting toggle, Trend chart height, Page breaks, Setpoint columns per row, Logo sizing, Show Batch Size / Lot No in header.
   - **Report Tabs Visibility (`[UI]`):** Checkboxes for **Show Batch Report Tab** (`ShowBatchTab`), **Show Alarm Report Tab** (`ShowAlarmTab`), **Show Audit Report Tab** (`ShowAuditTab`), and **Default Report Tab** (`Batches`, `Alarms`, `Audit`).
4. **Compliance, Security & Formats:** Designer password, Allow Report Design, Require Sign-Off, Draft Watermark, Date/Time/Number formats, Engineering Units, Skin, Page Size, Directories.
5. **Batch Dialog Defaults (`[BatchReport]`):** Popup prompts on Preview/Print/Export and default visible sections.
6. **Theme & Appearance (`[Theme]`):** Primary/Accent/Header/Zebra/Line/Alarm colors, font sizes, margins.
7. **Export & File Naming (`[Export]`):** Auto-export directory, filename pattern, open folder after export.
8. **Dynamic Trends & Grids:** Custom trend series and DataLog custom column definitions.
9. **WinCC Process Archive:** Tag logging archive preview (`WinCcArchiveDataPreviewForm`) and tag selector (`WinCcArchiveTagSelectorForm`).
10. **SQL Query Overrides:** Custom SQL overrides for Batch List, Header, DataLog, Recipe Parameters, and Summary.
11. **Raw INI:** Direct INI inspection/backup editor.

---

## B. Authentication Suite (`Maximus.Auth.Wpf` & `Maximus.Auth.WinCC`) — 21 CFR Part 11 Controls

Both the **.NET 8 WPF MVVM** shell (`Maximus.Auth.Wpf`) and **.NET Framework 4.8 WinCC COM** control (`Maximus.Auth.WinCC`, `CcsAuthControl`) provide unified user lifecycle and electronic-signature-ready authentication controls:

### 1. Login Screen (`LoginView` / `DevExpressLoginForm` / `DevExpressLoginPanel`)
- **Fields:** `Username`, `Password`, **Sign In** button.
- **Behavior:** Verifies PBKDF2/Argon2id password hash, enforces account lockout after failed attempts, checks password expiry (forcing password change when expired), creates a tracked session token, and records login success/failure in the security audit log.

### 2. Active Session Panel (`ActiveSessionView` / `DevExpressActiveSessionsForm`)
- **Displayed:** Current signed-in user, assigned group/role, login timestamp, session expiry countdown, **Lock Screen / Log Out** button, and **Revoke Session** (for administrators).

### 3. Change Password (`ChangePasswordView` / `DevExpressChangePasswordForm`)
- **Fields:** `Current Password`, `New Password`, `Confirm New Password`, **Update Password** button.
- **Validation:** Enforces minimum length, complexity rules, and password history reuse prevention configured in Security Settings.

### 4. User Management (`UserManagementView` / `DevExpressUserManagementForm`) — *Admin Only*
- **Operations:** Create User, Edit User details, Assign Group/Role, Enable/Disable User, Unlock Locked Account, Reset Password (marks must-change on next login).
- **Protection:** Prevents ordinary users from elevating privileges or deleting/disabling the last active administrator.

### 5. Group Permissions (`DevExpressGroupPermissionsForm`) — *Admin Only*
- **Purpose:** Configure granular permissions per user group (Preview, Print, Export, Design, User Admin, Batch/Alarm/Audit access, PLC Write).

### 6. Security Settings (`SecuritySettingsView` / `DevExpressSecuritySettingsForm`) — *Admin Only*
- **Settings:** Password minimum length, complexity requirements, password expiry days, password history count, max failed login attempts, lockout duration, and idle session timeout.

### 7. Audit Log Viewer (`AuditLogView` / `DevExpressAuditLogForm`)
- **Purpose:** Read-only, time-stamped security audit trail showing user logins, failed attempts, lockouts, password changes, user/group modifications, and session revocations.

---

## C. Background Service (`Maximus.Worker` & `Maximus.Services`)

`Maximus.Worker` (`Maximus.DataService.exe`) runs continuously as a Windows Service (or console host during commissioning):

### 1. Key Configuration (`appsettings.json` -> `"Ccs"` section)
- **`Service`:**
  - `ServiceName`: `"Maximus.DataService"`
  - `HealthPort`: `8080` (HTTP port for `/health/live`, `/health/ready`, `/metrics`, `/live/snapshot`)
  - `SimulationMode`: `false` (`true` forces simulation mode globally)
  - `EnableLeaderElection`: `false` (`true` enables Active/Standby SQL lease failover with `NodeId`, `LeaseDurationSeconds`, `LeaseRenewSeconds`)
  - `EnableEnergyManagement`: `false` (`true` enables EMS alerts, `MeterMaster`, `ShiftMaster`, and scheduled daily CSV reports)
- **`Database`:** `Provider` (`SqlServer`), `ConnectionString`, `CommandTimeoutSeconds`.
- **`Pipeline`:** `QueueCapacity` (`100000`), `BatchSize` (`500`), `BatchFlushIntervalMs` (`2000`), `WriterParallelism` (`2`), `StoreAndForward` (`true`).

### 2. Automatic Runtime Behaviors
- **Database Configuration Priority:** If `ServerConfiguration` in SQL has enabled rows, SQL configuration wins over `appsettings.json` OpcServers.
- **Zero-Downtime Differential Hot-Reload (`ConfigWatcherHostedService`):** Polls DB changes every 15s; when only mappings change, OPC subscriptions stay untouched; when a server or tag changes, `ApplyOptionsDiffAsync` restarts **only** the modified server while keeping all other PLC/OPC connections running.
- **Store-and-Forward (`StoreForwardHostedService`):** If SQL Server becomes unreachable, failed batches are saved to local SQLite (`storeforward.db`) and replayed automatically once SQL recovers (`isReplay: true` prevents re-triggering live batch accumulators).
- **Live Snapshot API (`GET http://127.0.0.1:8080/live/snapshot`):** Loopback diagnostics endpoint consumed by `Maximus.ConfigUI` Live Monitor and Mapping Dry-Run SQL Preview.
