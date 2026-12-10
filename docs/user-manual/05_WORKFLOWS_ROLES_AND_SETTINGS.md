# Maximus — Complete Software User Manual
## Part 5: Business Workflows, User Roles & Permissions, and Settings Guide

---

## 10. Complete End-to-End Business Workflows

### Workflow 1: Commissioning a New PLC / WinCC Machine Line
- **Starting Point:** Fresh database + `Maximus.Worker` and `Maximus.ConfigUI` connected to the same SQL Server database.
- **Required Info:** PLC IP/Protocol or WinCC Tag Export (`.txt` / `.xlsx`), desired SQL table name (e.g., `Batch_Data_Prod`), batch trigger tag.
- **Step-by-Step Process:**
  1. **Authenticate:** Sign in to `Maximus.ConfigUI` as `Engineer` or `SystemAdmin`.
  2. **Add Server (`Protocol & Servers`):** Create the PLC/OPC connection (e.g., `s7://192.168.1.10?rack=0&slot=2`), click **Test Connection**, and **Save**.
  3. **Import or Add Tags (`Tags`):** Click **Import WinCC TXT/XLSX**, upload the WinCC export, review parsed tags/connections, and click **Commit Selected Tags** (or add tags individually / browse OPC UA).
  4. **Verify Live Data (`Live Monitor`):** Open **Live Monitor**, confirm the server badge turns **Online** and tags show `Good` quality with live values.
  5. **Configure Batch RowGroup (`Data Mapping -> Batch Mapping Wizard`):**
     - Select source tags (temperature, speed, batch ID, lot no).
     - Set `TargetTable = Batch_Data_Prod`, `RowGroup = CycleLog`, `Operation = Insert`, `Trigger = OnTrigger`, `TriggerTagKey = PLC.BatchEndBit`, `TriggerEdgeMode = Rising`, and enable `SuppressStartupEdge` + `IdempotencyColumns`.
     - Auto-match target columns, add any `Constant` (`Checked_By = Pending`) or `Now` (`LoggedAt`) rows.
     - In **Step 4 (Post Actions)**, click **`+ Reset Trigger Tag (0)`** so `Maximus.Worker` resets `PLC.BatchEndBit` to `0` after SQL commit.
     - Click **Dry-Run / SQL Preview** to inspect the exact SQL and live values, then click **Save All Mappings to Database**.
  6. **Verify Validation (`Mappings -> Validate`):** Confirm 0 errors.
  7. **Final Output:** `ConfigWatcherHostedService` reloads without dropping unrelated PLCs, `TargetTableProvisioner` creates `Batch_Data_Prod`, and every PLC cycle writes 1 complete batch row and resets the trigger bit.

---

### Workflow 2: Batch Report Review, Sign-Off & PDF Export (WinCC / Desktop)
- **Starting Point:** Completed batches stored in SQL Server (`BatchHistory` / `Batch_Data_*`).
- **Step-by-Step Process:**
  1. Operator/Supervisor signs in via **`Maximus.Auth.WinCC`** (inside WinCC) or **`Maximus.Auth.Wpf`**.
  2. Open **Batch Reports** tab in **`Maximus.Reporting.WinCC`** (`CcsReportControl`).
  3. Filter by Date Range / Batch Number and select the batch row.
  4. Click **Preview** to inspect the Cover Page, Repeating Page Header (showing **Machine Serial No**), Batch Summary, Recipe Setpoints, Trend Charts, Alarms, and Audit Trail.
  5. QA Reviewer clicks **Sign Off**, enters username/password/meaning (`Checked By` or `Verified By`), and confirms.
  6. Click **Export** (PDF/Excel) or **Print** for the controlled GMP batch record.

---

### Workflow 3: Unlimited Energy Meters (RS-485 / S7 / OPC) to Day & Shift Reports
- **Starting Point:** `EnableEnergyManagement = true` in `appsettings.json` (`Maximus.Worker` + `Maximus.ConfigUI`).
- **Step-by-Step Process:**
  1. Open **`Energy EMS -> 1. Meter Master`**: Upload your CSV (`MeterCode`, `ActualMeterName`, `CapacityKw`, `Department`, `ConverterIp`, `SlaveId`, `TargetTable`, `MinPowerFactor`, `MaxLoadPercent`).
  2. Open **`2. Shift & Tariff Master`**: Add shifts (e.g. `A: 07:00-15:00`, `B: 15:00-23:00`, `C: 23:00-07:00` Night) with Tariff Rate/kWh and $CO_2$/kWh.
  3. Open **`3. Dynamic Parameter Profile & Table Builder`**: Pick a preset (`Standard 3-Phase`, `Minimal Billing`, or `Advanced + Harmonics`) or add custom parameters, verify Log Table & Daily Summary columns, and click **Auto-Provision Gateways, Tags, Mappings & Create Tables**.
  4. `Maximus.Worker` begins polling all gateways/PLCs concurrently, logging intervals to SQL, raising PF/Overload alarms via `EnergyAlertAndReportHostedService`, and emailing/saving scheduled daily CSVs if configured.
  5. Open **`Energy EMS -> Day-Wise & Shift-Wise Analytics`**, filter by Date/Shift/Department/Meter, and click **Export CSV / Excel**.

---

### Workflow 4: Cloning a Plant Configuration to Another PC
1. On the commissioned PC, open **Snapshot** (`/Snapshot`) and click **Download Snapshot (.json)**.
2. On the new PC (after configuring `appsettings.json` database connection), open **Snapshot**, upload the `.json` file, and click **Import Snapshot**.
3. Verify Servers, Tags, Mappings, Post Actions, and EMS Masters appear immediately.

---

## 11. User Roles & Permissions Manual

Maximus enforces **deny-by-default** Role-Based Access Control (`CcsRoles` in `Maximus.Core/Security/SecurityContracts.cs` and `CcsAuthPolicies` in `Maximus.ConfigUI/Program.cs`).

### A. Human Roles (`CcsRoles`) & Policy Access in `Maximus.ConfigUI`

| Role | `View` Policy (Dashboard, Live Monitor, Lists, Analytics) | `Engineering` Policy (Servers, Tags, Mappings, Alarms, Post-Actions, Snapshot, EMS Setup) | `DeviceWrite` Policy (OPC Tag Write / Test) | `LicenseAdmin` Policy (Upload License) | `SecurityAdmin` Policy (Security Config) | `AuditView` Policy (Audit Logs) |
|---|---|---|---|---|---|---|
| **SuperAdmin** | Yes | Yes | Yes | Yes | Yes | Yes |
| **SystemAdmin** | Yes | Yes | Yes | Yes | No | Yes |
| **SecurityAdmin** | Yes | No | No | No | Yes | Yes |
| **Engineer** | Yes | Yes | Yes | No | No | No |
| **Operator** | Yes | No | Yes | No | No | No |
| **Maintenance** | Yes | No | Yes | No | No | No |
| **Viewer** | Yes | No | No | No | No | No |
| **Auditor** | Yes | No | No | No | No | Yes |

*(Note: `SystemService` is a non-human internal identity used exclusively by `Maximus.Worker` for authorized PLC post-actions and failure bit resets.)*

### B. Granular Backend Permissions (`CcsPermissions`)
- **Users & Roles:** `Users.View`, `Users.Create`, `Users.Update`, `Users.Disable`, `Roles.Manage`
- **Devices & Tags:** `Devices.View`, `Devices.Create`, `Devices.Update`, `Devices.Delete`, `Tags.Read`, `Tags.Write`, `PLC.Write`
- **Alarms & Config:** `Alarms.View`, `Alarms.Acknowledge`, `Configuration.View`, `Configuration.Update`
- **Reports & Audit:** `Reports.View`, `Reports.Export`, `Audit.View`, `Security.Manage`, `Licenses.Manage`

### C. WinCC Reporting Permissions (`WinCcUserContext`)
Inside `Maximus.Reporting.WinCC` (`CcsReportControl`), visibility and actions are governed by WinCC rights properties combined with `[UI]` INI settings:
- `BatchEnabled` + `BatchPreviewRight` / `BatchPrintRight` / `BatchExportRight`
- `AlarmEnabled` + `AlarmPreviewRight` / `AlarmPrintRight` / `AlarmExportRight`
- `AuditEnabled` + `AuditPreviewRight` / `AuditPrintRight` / `AuditExportRight`

---

## 13. Settings & Configuration Guide

### A. `appsettings.json` (`Maximus.Worker` and `Maximus.ConfigUI`)
Always ensure `Ccs:Database:ConnectionString` matches **byte-for-byte** between `Maximus.Worker` and `Maximus.ConfigUI`.
- `Ccs:Service:HealthPort` (default `8080`): Must match in both `Maximus.Worker` and `Maximus.ConfigUI` so Live Monitor and Dry-Run Preview can reach `/live/snapshot`.
- `Ccs:Service:EnableEnergyManagement` (`false` by default): Set `true` only for Energy Management customers.
- `Ccs:Service:EnableLeaderElection` (`false` by default): Set `true` when running 2 redundant `Maximus.Worker` servers in Active/Standby failover.
- `Ccs:Pipeline:StoreAndForward` (`true`): Enables local SQLite buffering during SQL outages.

### B. `ReportConfig.ini` (`Maximus.Reporting.WinCC` / `Maximus.Reporting.Desktop`)
Managed visually via **IniConfigEditorForm** (11 tabs):
- `[Report] SerialNumber`: Machine Serial Number shown on Cover Page and Repeating Page Header (`Machine Serial No`).
- `[UI] ShowBatchTab`, `ShowAlarmTab`, `ShowAuditTab`, `DefaultTab`: Show or hide each report tab in `CcsReportControl`.
- `[Security] DesignerPassword`, `AllowReportDesign`: Protects template designer and settings form.

---

### 13.4 Multi-Database Provider Switching (For Users & Developers)

Both `Maximus.Worker` and `Maximus.ConfigUI` read `Ccs:Database` from `appsettings.json` and dynamically switch database engines without code changes:

| `Provider` Value | Example `ConnectionString` | Notes |
|---|---|---|
| `SqlServer` | `Server=.\WINCC;Database=CCS_Data;User Id=ccs;Password=dpapi:...;TrustServerCertificate=True;` | Default enterprise target (supports WinCC COM reporting). |
| `PostgreSql` | `Host=localhost;Port=5432;Database=ccs_data;Username=ccs;Password=dpapi:...;` | Uses `Npgsql` with `"..."` identifier quoting and `information_schema`. |
| `MySql` | `Server=localhost;Port=3306;Database=ccs_data;Uid=ccs;Pwd=dpapi:...;` | Uses Pomelo MySQL/MariaDB with `` `...` `` identifier quoting. |
| `Oracle` | `Data Source=localhost:1521/FREEPDB1;User Id=ccs;Password=dpapi:...;` | Uses `Oracle.EntityFrameworkCore`, `:pN` (`BindByName=true`), and `USER_TAB_COLUMNS`. |
| `Sqlite` | `Data Source=D:\CCS\Data\ccs_local.db` | Lightweight local/edge storage. |

- **For End-Users / Plant Engineers:** Update `Ccs:Database:Provider` and `Ccs:Database:ConnectionString` in `Maximus.Worker\appsettings.json` and `Maximus.ConfigUI\appsettings.json`, then restart both services. `DatabaseSchemaHealer` and `TargetTableProvisioner` automatically create/align tables (`TagWriteMapping`, `MeterMaster`, `ShiftMaster`, `WorkerLeaderLease`, and custom log tables).
- **For Developers:** Never hardcode `SqlConnection`, `[dbo].`, `SELECT TOP`, or `@p` syntax in new features — use `CcsDbContextFactory.Configure`, `DbConnectionStringBuilder`, and provider-aware dialect quoting (`[...]` / `` `...` `` / `"..."`), and wrap manual multi-step transactions in `db.Database.CreateExecutionStrategy().ExecuteAsync(...)`.
