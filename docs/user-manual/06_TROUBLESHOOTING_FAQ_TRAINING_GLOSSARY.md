# Maximus — Complete Software User Manual
## Part 6: Troubleshooting, FAQ, Beginner Training Guide, Glossary & Usage Checklist

---

## 14. Troubleshooting Guide

| # | Problem / Error Message | Possible Reason | Step-by-Step Solution |
|---|---|---|---|
| 1 | **Cannot log in / "Account Locked"** | Multiple wrong password attempts exceeded the lockout threshold. | 1. Wait for lockout duration to expire, **or** ask a `SecurityAdmin`/`SuperAdmin` to unlock the account in **User Management** (`Maximus.Auth.Wpf` / `Maximus.Auth.WinCC`). |
| 2 | **Access Denied (`403` / `AccessDenied`)** | Signed-in user's role lacks the required policy (e.g., `Viewer` trying to edit Mappings). | Check Section 11 (Roles & Permissions). Sign in as `Engineer` or `SystemAdmin` for configuration changes. |
| 3 | **Live Monitor says "Worker Offline (SQL Archive Fallback)"** | `Maximus.Worker` service is stopped, OR `Ccs:Service:HealthPort` differs between Worker and ConfigUI. | 1. Open Windows `services.msc` and verify **Maximus.DataService** is **Running**. 2. Verify `HealthPort` (`8080`) matches in both `appsettings.json` files. |
| 4 | **Device stays `Connecting` or `Faulted`** | Wrong PLC IP/port, firewall blocking port (`102` S7, `4840` OPC UA, `502` Modbus), or wrong OPC UA certificate trust. | 1. Open **Protocol & Servers -> Edit** and click **Test Connection**. 2. Ping PLC IP and verify firewall port. 3. For OPC UA with `UseSecurity = true`, ensure client/server certificates are trusted. |
| 5 | **ConfigUI shows "TagMaster and TagWriteMapping are both EMPTY" on startup** | `Maximus.ConfigUI` is pointing to the wrong SQL database. | Verify `Ccs:Database:ConnectionString` in `Maximus.ConfigUI\appsettings.json` matches your provisioned database. |
| 6 | **Batch mapping is not writing rows to SQL** | Wrong `Trigger` / `EnableTagKey`, condition gate false, bad tag quality (`GoodQualityOnly = true`), or missing SQL column. | 1. Open **Live Monitor** and check **Mapping Trigger Diagnostics** (`Last Decision` column: `condition-false`, `dwell-waiting`, `cooldown`, `interval-waiting`). 2. Open **Data Mapping -> Validate** to fix errors. |
| 7 | **Duplicate rows written on `OnTrigger`** | PLC trigger bit stayed high or re-fired before Post Action reset it, and `IdempotencyColumns` is blank. | Add unique key columns (e.g. `Batch_ID,StartTime`) to `IdempotencyColumns` and add a **Reset Trigger Tag (0)** Post Action in Batch Mapping. |
| 8 | **WinCC Report tab is missing (`Batch`, `Alarms`, or `Audit`)** | Either `[UI] ShowBatchTab` / `ShowAlarmTab` / `ShowAuditTab` is unchecked in INI, OR the WinCC user lacks `BatchEnabled`/`AlarmEnabled`/`AuditEnabled`. | Open **IniConfigEditorForm -> Report Layout & Sections -> Report Tabs Visibility ([UI])** and check the desired report tab, then save and reload. |
| 9 | **Batch Report missing Machine Serial Number** | `[Report] SerialNumber` is blank in INI. | Open **IniConfigEditorForm -> Machine Details**, enter **Serial Number**, and save. |
| 10 | **Energy EMS menu tab is not visible** | `Ccs:Service:EnableEnergyManagement` is `false` (default). | Set `"EnableEnergyManagement": true` in `appsettings.json` for both `Maximus.Worker` and `Maximus.ConfigUI`, then restart both. |
| 11 | **WinCC TXT/XLSX import fails or skips tags** | Corrupt file, unsupported file extension, or blank `TagName`/`Address`. | Re-export tags from WinCC Explorer as `.txt` or `.xlsx`, upload again, and inspect preview validation messages. |

---

## 15. Frequently Asked Questions (FAQ)

1. **Q: Do I need `TagHistory` enabled to see Live Values in ConfigUI?**
   **A:** No. As long as `Maximus.Worker` is running, Live Monitor reads directly from `OpcConnectionManager`'s in-memory live cache via `/live/snapshot`. `TagHistory` is only used as a fallback when `Maximus.Worker` is stopped.
2. **Q: If I add a new mapping or edit a column, will my running PLCs disconnect?**
   **A:** No. `ConfigWatcherHostedService` ignores mapping-only changes, and even when you add/edit a server or tag, `ApplyOptionsDiffAsync` restarts **only** that server while keeping all other PLC/OPC connections running.
3. **Q: How do I store a constant text value (like `"Pending"`) or current timestamp in Data Mapping?**
   **A:** In Single Mapping set **Value source (`SourceType`)** to `Constant` or `Now`. In Batch Mapping click **`+ Add Constant`** or **`+ Add Now`**.
4. **Q: How do I convert a PLC tag in milliseconds (e.g. `60000`) to seconds or minutes?**
   **A:** Set `Scale = 0.001` for seconds (`60000 × 0.001 = 60`), or `Scale = 0.000016666667` for minutes (`60000 × 0.000016666667 = 1`).
5. **Q: Can I hide Batch, Alarm, or Audit reports for a specific WinCC station?**
   **A:** Yes. Open `IniConfigEditorForm` -> **Report Layout & Sections** -> **Report Tabs Visibility ([UI])** and uncheck the tabs you want hidden.
6. **Q: Can I connect both Energy Meters (Modbus/RS-485) and Siemens S7 / OPC UA PLCs on the same server?**
   **A:** Yes. `Maximus.Worker` runs all 9 protocols concurrently with isolated server connections and separate `RowGroup`s.

---

## 16. Beginner Training Guide (Day-1 Step-by-Step in Simple English)

Welcome! If you have never used industrial data software before, think of **Maximus** as having **three simple parts**:
1. **The Collector (`Maximus.Worker`)**: Runs quietly in the background on the server computer. It talks to machines (PLCs, meters) every second and saves their numbers into the database.
2. **The Setup Website (`Maximus.ConfigUI`)**: Opens in your web browser (Chrome/Edge). You use it to tell the Collector *which* machines to talk to, *which* tags to read, and *which* database tables to save them into.
3. **The Reports (`Maximus.Reporting`)**: Shows nice printable PDF/Excel reports of batches, alarms, and user actions.

### Lesson 1: Check That Machines Are Talking
1. Open Chrome/Edge and go to `http://localhost:5000`.
2. Enter your **Username** and **Password**, then click **Sign In**.
3. Click **Live Monitor** in the top menu.
4. Look at the green badge at the top right: it should say **`● Live SSE Stream`** (or `● Worker Live`).
5. Look at the **Device / PLC Live Status** boxes: green **`Online`** means the machine is connected.
6. Type any tag name in the search box to see its live number update automatically.

### Lesson 2: Create a Batch / Log Table Without Writing Code
1. Click **Data Mapping** in the top menu, then click **Batch Mapping Wizard**.
2. In **Step 1**, check the boxes next to the tags you want to save.
3. In **Step 2**, pick your **Target Table** (or type a new table name like `My_Machine_Log`), type a **RowGroup** name (like `Cycle`), and choose **Trigger**:
   - Pick **`OnInterval`** if you want to save a row every e.g. `60000` ms (1 minute).
   - Pick **`OnTrigger`** if the PLC turns ON a "Save Now" bit when a batch finishes.
4. In **Step 3**, click **Auto-Match Columns** (or pick each column from the dropdown).
5. Click **Dry-Run / SQL Preview** to see a safe preview of what will be saved.
6. Click **Save All Mappings to Database**. Done!

### Lesson 3: View and Print a Batch Report (WinCC / Desktop)
1. Open the **Reports** screen inside WinCC (or launch `Maximus.Reporting.Desktop`).
2. On the **Batch Reports** tab, choose your dates and click a batch row in the list.
3. Click **Preview** to read the report on screen.
4. If you are a QA Reviewer/Supervisor, click **Sign Off**, enter your password, and click **OK**.
5. Click **Export** to save a PDF or Excel file.

---

## 17. Glossary of Terms

| Term | Simple Explanation |
|---|---|
| **PLC** | Programmable Logic Controller — the industrial computer running a machine (e.g., Siemens S7, Allen-Bradley). |
| **Tag / NodeId** | A single measurement or signal inside a machine (e.g., `Temperature`, `Speed`, `BatchEndBit`). |
| **OPC UA / OPC DA** | Standard industrial communication protocols for reading/writing PLC or SCADA tags. |
| **Modbus TCP / RTU** | Popular protocol used by energy meters, VFDs, and RS-485 gateways (`UnitId@HR:Address`). |
| **RowGroup** | A group name that combines multiple tag mappings into **one single SQL table row**. |
| **OnInterval** | Trigger mode that saves a row every fixed number of milliseconds (or PLC tag interval). |
| **OnTrigger / OnBatchEnd** | Trigger mode that saves a row when a PLC bit transitions (e.g., `0 -> 1` Rising Edge). |
| **OnChange** | Trigger mode that saves a row whenever a tag's value changes (beyond deadband). |
| **Post Action** | A value written *back* to a PLC tag (like resetting a trigger bit to `0`) only after SQL confirms the row was saved. |
| **Idempotency Columns** | Columns checked before inserting to guarantee the same batch is never saved twice if a trigger pulses again. |
| **DwellMs / CooldownMs** | `DwellMs` = wait until condition stays true continuously; `CooldownMs` = minimum wait time between consecutive writes. |
| **Store-and-Forward** | Offline safety buffer: saves readings locally if SQL Server goes down and sends them automatically when SQL comes back. |
| **21 CFR Part 11** | US FDA regulation for electronic records and electronic signatures (unique users, audit trails, sign-off linking). |

---

## 18. Final Complete Software Usage Guide & Quick Reference Checklist

- **Daily Operator Checklist:**
  1. Sign in with your own personal account (`Maximus.Auth` / `Maximus.ConfigUI`) — never share passwords.
  2. Check **Live Monitor** to verify all machines show **Online** and `Dropped Readings = 0`.
  3. Acknowledge active alarms in **Alarms -> Active** and sign off completed batches in **Maximus.Reporting**.
- **Commissioning Engineer Checklist:**
  1. Confirm `ConnectionString` and `HealthPort` match in `Maximus.Worker` and `Maximus.ConfigUI`.
  2. Test every protocol server (**Test Connection**) before deploying mappings.
  3. Run **Data Mapping -> Validate** and **Dry-Run / SQL Preview** before activating production RowGroups.
  4. Export a **Configuration Snapshot (.json)** after commissioning and keep a backup in a safe location.
