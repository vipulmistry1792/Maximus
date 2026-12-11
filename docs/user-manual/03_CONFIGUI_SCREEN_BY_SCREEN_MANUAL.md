# Maximus — Complete Software User Manual
## Part 3: Maximus.ConfigUI — Screen-by-Screen User Manual (All 16 Modules)

**Navigation Bar (`_Layout.cshtml`)**: Every page displays the top status header showing **SQL Catalog Name**, **License Status** (`Active` / `Dev Mode` / `Error`), **Signed-in User & Role**, **Sign Out** button, and the navigation tabs:
`Dashboard` | `Live Monitor` | `Protocol & Servers` | `Tags` | `Alarms` | `Data Mapping` | `Post-Actions` | `Data Logging` | `Write Failures` | `Equipment & Sites` | `Report Templates` | `Reporting` | `Snapshot` | `Energy EMS` *(when `EnableEnergyManagement = true`)* | `Licensing`.

---

### Screen 1: Initial Setup (`/Account/Setup`) & Login (`/Account/Login`) & Access Denied (`/Account/AccessDenied`)
- **Purpose:** Create the first Administrator account on a brand-new installation (`/Account/Setup`), authenticate users (`/Account/Login`), and display authorization denials (`/Account/AccessDenied`).
- **Fields (`/Account/Setup`):**
  - `Username` (required), `Full Name`, `Password` (minimum complexity enforced), `Confirm Password`.
- **Fields (`/Account/Login`):**
  - `Username`, `Password`, **Sign In** button.
- **Validation & Security:** Rate-limited against brute force; invalid credentials show a generic error; lockouts trigger automatically after repeated failures.
- **Step-by-Step Login:**
  1. Open your browser and go to the ConfigUI URL (e.g. `http://localhost:5000` or `https://server:5001`).
  2. If this is the very first startup, you are taken to **Initial Setup**: enter an admin username and strong password, then click **Create Admin**.
  3. On the **Login** screen, type your `Username` and `Password`.
  4. Click **Sign In**. You are redirected to the **Dashboard**.

---

### Screen 2: Dashboard (`/Home/Index`)
- **Purpose:** Gives a single-glance overview of system health, database status, worker heartbeat, and guided 4-step commissioning workflow.
- **What Is Displayed:**
  - **Quick Summary Cards:** Configured Servers, Configured Tags, Enabled Mappings, Alarm Rules, Active Alarms, Recent Worker Heartbeat.
  - **4-Step Getting Started Cards:** Direct links to **1. Protocol & Servers**, **2. Tags**, **3. Data Mapping**, and **4. Live Monitor**.
- **Buttons:** Quick action links to each module and **Check Live Status**.

---

### Screen 3: Live Monitor (`/LiveMonitor/Index`)
- **Purpose:** Real-time visibility into device/PLC connection status, live tag values, Worker High Availability (HA) role, and per-RowGroup trigger diagnostics without requiring `TagHistory` SQL logging.
- **Header Controls & Buttons:**
  - **Source Badge:** `● Live SSE Stream` (green), `● Worker Live` (green), `Worker Offline (SQL Archive Fallback)` (yellow), or `Snapshot Error` (red).
  - **Transport / Refresh Dropdown:** `Live Stream (SSE)` (1.5s Server-Sent Events push with auto-fallback), `1s Poll`, `2s Poll`, `5s Poll`.
  - **Pause / Resume (`⏸ Pause` / `▶ Resume`):** Freezes live table updates so you can inspect a value.
  - **Refresh Now (`↻ Refresh Now`):** Immediately fetches the latest snapshot.
- **KPI Stat Cards:**
  - `Devices Online` (`online / total`)
  - `Worker HA Role` (`Standalone`, `Active (<NodeId>)`, `Standby`, or `Offline`)
  - `Live Tags Shown` (filtered tag count)
  - `Queue Depth` (pending readings in `BackgroundTaskQueue`)
  - `Dropped Readings` (should be `0`)
  - `Last Updated` (local timestamp)
- **Sections & Filters:**
  1. **Device / PLC Live Status Cards:** Shows each server's status (`Online`, `Connecting`, `Degraded`, `Faulted`, `Offline`) and last-seen time.
  2. **Search & Filter Bar:** Text filter (press `/` to focus), **Server/Device** dropdown, **Quality** dropdown (`All Quality`, `Good Only`, `Bad / Uncertain`).
  3. **Live Tag Values Table:** Columns `Server / Device`, `Tag Name`, `Live Value`, `Type`, `Quality`, `Protocol Status`, `Timestamp`.
  4. **Mapping Trigger Diagnostics Table:** Shows each `RowGroup`'s `Target Table`, `Trigger`, `Last Decision` (`fired`, `heartbeat`, `condition-false`, `dwell-waiting`, `cooldown`, `startup-edge-suppressed`, `interval-waiting`), `Fires`, `Skips`, `Last Fired`, and `Last Evaluated`.

---

### Screen 4: Protocol & Servers (`/Servers/Index` and `/Servers/Edit`)
- **Purpose:** Configure industrial protocol connections (Siemens S7, OPC UA, OPC DA, Modbus TCP, Modbus RTU/RTU-over-TCP, EtherNet/IP, MQTT, BACnet/IP, Simulation).
- **List Screen (`/Servers/Index`):**
  - Displays all servers with `ServerId`, `Name`, `Protocol`, `EndpointUrl`, `PollIntervalMs`, `Enabled` badge, **Add Server**, **Edit**, **Delete**, and **Test Connection** buttons.
- **Edit Screen (`/Servers/Edit`):**
  - **Protocol Presets / Quick Fill:** Selecting a protocol pre-populates sample endpoint syntax (e.g. `s7://192.168.1.10?rack=0&slot=2`, `opc.tcp://localhost:4840`, `modbustcp://192.168.1.50:502`, `rtutcp://192.168.1.50:502?wordOrder=cdab`, `mqtt://broker:1883`, `enip://192.168.1.20:44818`, `bacnet://192.168.1.30:47808`).
  - **Fields:** `ServerId` (unique), `Name`, `Protocol`, `EndpointUrl`, `PollIntervalMs` (ms), `ReconnectDelayMs` (ms), `UseSecurity` (checkbox for OPC UA SignAndEncrypt / MQTT TLS), `Username`, `Password` (write-only masked), `Enabled` (checkbox).
  - **Step-by-Step Add Server:** Click **Add Server** -> Choose Protocol -> Enter `ServerId` and `EndpointUrl` -> Click **Test Connection** -> Click **Save**.

---

### Screen 5: Tags (`/Tags/Index`, `/Tags/Edit`, `/Tags/ImportWinCc`, `/Tags/_OpcTagBrowserModal`)
- **Purpose:** Manage `TagMaster` and `TagConfiguration` rows acquired by `Maximus.Worker`.
- **List Screen (`/Tags/Index`):**
  - **Filters:** Search by `TagKey` / `Name` / `NodeId`, filter by `DeviceKey`, filter by `Enabled`.
  - **Buttons:** **Add Tag**, **Import WinCC TXT/XLSX**, **Browse OPC UA / Device Tags**, **Export CSV**, **Import CSV**, **Edit**, **Delete**.
  - **Table Columns:** `TagKey`, `DeviceKey`, `Name`, `NodeId` (PLC/OPC address), `DataType`, `Mode` (`Polling` / `Subscription`), `SamplingIntervalMs`, `Deadband`, `Enabled`.
- **Add/Edit Tag (`/Tags/Edit`):**
  - **Fields:** `TagKey` (e.g. `PLC1.Temp`), `DeviceKey`, `Name`, `NodeId` (e.g. `DB90.DBD44` or `1@HR:3000` or `ns=2;s=Tag1`), `DataType` (`Bool`, `Int16`, `Int32`, `Float`, `Double`, `String`, etc.), `Units`, `Mode` (`Polling` / `Subscription`), `SamplingIntervalMs`, `PublishingIntervalMs`, `Deadband`, `Historize`, `Enabled`.
- **WinCC Tag & Connection Import (`/Tags/ImportWinCc`):**
  - **Purpose:** Upload WinCC Explorer exported `.txt` or `.xlsx` tag export files to automatically create `ServerConfiguration`, `DeviceMaster`, `TagMaster`, and `TagConfiguration` records.
  - **Step-by-Step:** Click **Import WinCC TXT/XLSX** -> Choose `.txt`/`.xlsx` file -> Click **Preview** -> Review detected connections & tags (select/deselect rows) -> Click **Commit Selected Tags**.
- **OPC Tag Browser Modal (`_OpcTagBrowserModal`):**
  - Connects to a configured OPC UA server (or live driver) to browse nodes and select tags directly into `TagMaster`.

---

### Screen 6: Alarms (`/Alarms/Index`, `/Alarms/Edit`, `/Alarms/Active`)
- **Purpose:** Define threshold/digital alarm rules (`AlarmConfiguration`) and monitor active/historical alarms (`/Alarms/Active`).
- **Rule Fields (`/Alarms/Edit`):**
  - `TagKey`, `Name`, `AlarmClass`, `Priority`, `Condition` (`HiHi`, `Hi`, `Lo`, `LoLo`, `DigitalTrue`, `DigitalFalse`), `Threshold`, `Deadband`, `DelayMs`, `Message`, `Enabled`.
- **Active Alarms Screen (`/Alarms/Active`):**
  - Shows currently active alarms with timestamp, machine, tag, message, state, and **Acknowledge** button (recorded with user identity & UTC timestamp).

---

### Screen 7: Data Mapping (`/Mappings/Index`, `/Mappings/Edit`, `/Mappings/Batch`, `/Mappings/Validate`)
This is the core PLC-to-SQL mapping engine (`TagWriteMapping`).

#### A. Mapping List (`/Mappings/Index`)
- **Filters:** Search text, `TargetTable`, `RowGroup`, `Trigger` (`OnChange`, `OnInterval`, `OnTrigger`, `OnBatchEnd`).
- **Buttons:** **Add Single Mapping**, **Batch Mapping Wizard**, **Validate All Mappings**, **Edit**, **Clone**, **Delete**.

#### B. Single Data Mapping (`/Mappings/Edit`)
- **Section 1 — Identity & Target:**
  - `Name`, `TargetTable` (dropdown of SQL tables + custom table name), `TargetColumn` (auto-suggested from SQL schema), `RowGroup` (mappings sharing `TargetTable + RowGroup` write as **one combined SQL row**), `Operation` (`Insert`, `Update`, `Upsert`), `KeyColumn` & `KeyTagKey` (for `Update`/`Upsert`), `IdempotencyColumns` (comma-separated columns to prevent duplicate inserts).
- **Section 2 — Value Source:**
  - `SourceType`: **`Tag`** (reads `TagKey`), **`Constant`** (writes literal `ConstantValue`, e.g. `Pending`), or **`Now`** (current timestamp formatted with `TimestampFormat`).
  - `Aggregate`: `Last`, `First`, `Min`, `Max`, `Avg`, `Count`.
- **Section 3 — Trigger & Enterprise Multi-Condition Gate:**
  - `Trigger`: `OnChange`, `OnInterval`, `OnTrigger`, `OnBatchEnd`.
  - When `OnInterval`: `IntervalMs` (ms) OR dynamic PLC `IntervalTagKey` + `IntervalTagUnit` (`Seconds`, `Milliseconds`, `Minutes`).
  - When `OnTrigger` / `OnBatchEnd`: `TriggerTagKey` + `TriggerEdgeMode` (`Rising`, `Falling`, `RisingAndFalling`, `AnyChange`).
  - **Enable / State Gate (Optional, works on all triggers):** `EnableTagKey` + `EnableTagValue` (blank = boolean `true`).
  - **Multi-Condition Gate Rules (`AND` / `OR`):** Click **+ Add Condition** to combine multiple predicates (`TagKey`, `Operator`: `==`, `!=`, `>`, `>=`, `<`, `<=`, `Between`, `In`, `NotIn`, `Value`, `Value2`).
  - **Timing & Startup Safety:** `DwellMs` (hold true before firing), `CooldownMs` (min gap between writes), `HeartbeatIntervalMs` (`OnChange` max-silence write), `SuppressStartupEdge` (checkbox).
- **Section 4 — Transform:**
  - `Scale` (e.g. `0.001` to convert ms -> sec), `Offset`, `FormatString`, `GoodQualityOnly`, `Enabled`.

#### C. Batch Tag Mapping Wizard (`/Mappings/Batch`) — All-in-One Bulk Workbench
- **Top Bar — Load Existing RowGroup (Bulk Edit):** Pick an existing `TargetTable -> RowGroup` and click **Load Group** to edit/add/remove columns and Post Actions in one atomic transaction, or click **New Group** to start fresh.
- **Step 1 — Select Source Tags:** Filter by Server, Mapped/Unmapped status, or Search; check multiple tags.
- **Step 2 — Shared Table, Trigger & Gate Rules:** Configure `TargetTable`, `Operation`, `RowGroup`, `Trigger` (`OnInterval` with `IntervalMs` / `IntervalTagKey` / `IntervalTagUnit`, `OnTrigger`, `OnChange`), `IdempotencyColumns`, `Enable Gate`, **Multi-Condition Rules (`AND`/`OR`)**, `DwellMs`, `CooldownMs`, `HeartbeatIntervalMs`, and `SuppressStartupEdge`.
- **Step 3 — Review & Auto-Match Columns:**
  - Buttons: **`+ Add Constant`**, **`+ Add Now`**, **Strip Prefix + Auto-Detect + Auto-Match Columns**.
  - Grid: Set `TargetColumn`, `Aggregate`, `Scale`, `Offset` per row.
- **Step 4 — Post Actions (PLC Handshake / Reset After Write):**
  - Buttons: **`+ Reset Trigger Tag (0)`** (auto-fills reset for the selected Trigger Tag) and **`+ Add Post Action`**.
  - Grid: `Order`, `Target PLC Tag`, `Value Type` (`Bool`, `Int`, `Double`, `String`), `Value`, `Enabled`.
- **Dry-Run / SQL Preview:** Click **Dry-Run / SQL Preview** to view the exact parameterized `INSERT`/`UPDATE`/`UPSERT` SQL and live resolved values (from `Maximus.Worker`) without writing to SQL.
- **Save:** Click **Save All Mappings to Database** (or **Update RowGroup in Database**).

#### D. Mapping Validator (`/Mappings/Validate`)
- **Purpose:** Scans all `TagWriteMapping` rows for missing tags, disabled tags, trigger mismatches within a `RowGroup`, duplicate target columns, or unsafe idempotency keys.

---

### Screen 8: Post-Actions (`/MappingPostActions/Index`, `/MappingPostActions/Edit`)
- **Purpose:** Manage standalone `MappingPostAction` records (PLC handshake write-backs after a `TargetTable + RowGroup` write commits).
- **Fields:** `Name`, `TargetTable`, `RowGroup`, `TagKey`, `ValueType` (`Bool`, `Int`, `Double`, `String`), `Value`, `Order`, `Enabled`.

---

### Screen 9: Data Logging (`/Logging/Index`)
- **Purpose:** Configure `LoggingConfiguration` profile (archive retention, logging mode, active profile toggle).

---

### Screen 10: Write Failures (`/WriteFailures/Index`, `/WriteFailures/Edit`)
- **Purpose:** Configure `WriteFailureAction` rules so when a `TargetTable + RowGroup` SQL write fails, CCS drives a PLC fault/alarm bit (`FailureTagKey = FailureValue`), optionally writes a reason tag (`ReasonTagKey`), and logs an `AlarmHistory` alert.

---

### Screen 11: Equipment & Sites (`/Equipment/Index`, `/Equipment/EditSite`, `/Equipment/Edit`)
- **Purpose:** Manage `SiteConfiguration` (Company Name, Site Name, Facility Code, TimeZone, Date/Time formats, Footer Text) and `EquipmentProfile` (Equipment Code, Model, Serial Number, Asset ID, ProcessLogTableName, BatchSummaryTableName) used by Dynamic Reporting.

---

### Screen 12: Report Templates (`/Templates/Index`, `/Templates/Edit`, `/Templates/Preview`)
- **Purpose:** Manage dynamic database-driven report templates, chart definitions, series limits, and signature workflows, with live web preview (`/Templates/Preview`).

---

### Screen 13: Reporting Hub (`/Reporting/Index`)
- **Purpose:** View batch/summary reporting records from the web portal and verify SQL reporting connectivity.

---

### Screen 14: Configuration Snapshot (`/Snapshot/Index`)
- **Purpose:** Clone a complete commissioned configuration to another PC in seconds without SQL scripts.
- **Buttons:**
  - **Download Snapshot (.json):** Exports Servers, Devices, Tags, Alarms, Mappings, Post Actions, Failure Actions (plus `MeterMaster` & `ShiftMaster` when EMS is enabled).
  - **Choose File + Import Snapshot:** Atomically adds missing items inside a SQL transaction without overwriting existing records.

---

### Screen 15: Energy Management System (`/Energy/Index` and `/Energy/Analytics`) *(Visible when `Ccs:Service:EnableEnergyManagement = true`)*
- **Tab 1 — Meter Master:** Map technical meter codes (`Meter_001`..unlimited) to `ActualMeterName`, `CapacityKw`, `CapacityKva`, `Department`, `PanelLocation`, `ConverterIp` (gateway/PLC host), `SlaveId`, `TargetTable`, `ProfileName`, `MinPowerFactor` alert threshold, and `MaxLoadPercent` alert threshold. Includes **Bulk CSV Import**, **Download CSV Template**, and **Search**.
- **Tab 2 — Shift & Tariff Master:** Define customer shifts (`ShiftCode`, `ShiftName`, `StartTime`, `EndTime`, auto `CrossesMidnight`, `RatePerKwh`, `Co2KgPerKwh`, `CurrencySymbol`).
- **Tab 3 — Dynamic Parameter Profile & SQL Table Builder:**
  - **Presets:** `Standard 3-Phase (10)`, `Minimal Billing (4)`, `Advanced + Harmonics (17)`.
  - **Visual Parameter Grid:** Toggle `Read`, `Parameter Name`, `SQL Column`, `Register / NodeId`, `Data Type`, `Scale`, `Log Table`, `Daily Summary` (`None`/`First`/`Last`/`Avg`/`Min`/`Max`/`Start + End (kWh)`), or click **`+ Add Custom Parameter`**.
  - **Save Profile** & **Auto-Provision Gateways, Tags, Mappings & Create Tables** (supports `ModbusRtu` RTU-over-TCP, `ModbusTcp`, `S7`, `Ua`, `Da`).
- **Analytics (`/Energy/Analytics`):**
  - **Filters:** `From Date`, `To Date`, `Shift`, `Department`, `Meter`.
  - **KPIs & Table:** Total kWh, Estimated Cost, Estimated $CO_2$ (kg), Avg PF, Start/End kWh, Avg/Peak kW, `% Load`.
  - **Export:** Click **Export CSV / Excel** (formula-injection protected).

---

### Screen 16: Licensing (`/Licensing/Index`)
- **Purpose:** View current license status (`Active`, `Expired`, `Invalid`, `Unenforced`), licensed edition, machine binding, expiry date, and upload/activate signed `.lic` files.

---

### Screen 17 — AI Engineering Assistant Drawer (`AgentController`)
- **Location:** Top header bar **AI Assistant** button (visible only after sign-in).
- **Controls & Security:** Quick prompt chips (*Servers*, *Alarms*, *Write Faults*, *Validate Mappings*, *Energy*), prompt input box, **Confirm / Cancel** bar for mutating engineering requests (`config.acknowledge_write_failure`, `config.toggle_tag_enabled`).
- **Behavior:** Executes all requests via CSRF-protected `/Agent/Chat`, `/Agent/Confirm`, `/Agent/Cancel` endpoints enforcing cookie auth, `RbacAuthorizationService`, secret redaction, and `SecurityAuditService`. See [Part 10](file:///E:/Maximus/docs/user-manual/10_UNIVERSAL_REPORTING_AND_AI_AGENT_MANUAL.md) for the complete prompt and permission guide.
