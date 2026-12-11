# Maximus — Complete Software User Manual
## Part 10: Universal Reporting Platform, Digital Twin & Runtime Autonomous AI Assistant

This chapter covers the new **Universal Reporting Platform** (`Maximus.Reporting.Web`, `Maximus.Reporting.Universal.Desktop`, `Maximus.Reporting.Universal.WinCC`, `Maximus.Reporting.Engine`) and the **Runtime Autonomous AI Agent** integrated across `Maximus.Reporting.Web`, `Maximus.ConfigUI`, and `Maximus.Reporting.Universal.Desktop`.

---

## A. Universal Multi-Head Reporting Suite

All customer layouts, datasources, logbooks, dashboards, energy/OEE KPIs, and `.repx` templates are configuration-driven with zero per-customer C# rebuilds.

### 1. Universal Web Portal (`Maximus.Reporting.Web`)
Open the web portal URL configured for your site. Navigation bar sections:
* **Reports (`/Reports`)**: Browse BatchScoped, TimeRangeScoped, Logbook, Comparison, and LiveSnapshot reports across authorized sites, filter rows, preview rendered templates, export PDF/A or Excel (`.xlsx`), and review SHA-256 checksums.
* **Dashboards (`/Dashboards`)**: View multi-widget operational KPI boards backed by SQL Server, WinCC Archives, ODBC, CSV, or REST JSON sources (`DashboardDataExecutor`).
* **Logbooks (`/Logbooks`)**: Record attributed electronic logbook entries (Equipment Cleaning, Maintenance, Calibration, Shift Handover) with SHA-256 tamper-evident hash chaining (`LogbookService`).
* **Approvals (`/Approvals`)**: Execute ordered 21 CFR Part 11 Electronic Signatures (`Checked By -> Verified By -> Approved By`) with separation-of-duties checks and lock immutable approved snapshots.
* **Documents (`/Documents`)**: Upload SOPs and Validation documents, advance revisions (`Draft -> Effective`), automatically supersede prior revisions, and verify SHA-256 hashes on every download.
* **AI & Predictive (`/Insights`)**: Launch the full **Maximus Autonomous AI Agent** chat workspace and review AI usage audit logs and advisory predictive maintenance alerts.
* **Digital Twin (`/Twin`)**: Inspect read-only equipment hierarchy (`Plant -> Area -> Line -> Machine`), live telemetry overlays, active alarm counts, stale-data warnings, and historical playback.
* **Studio (`/Studio`) & Import Sample (`/Studio/ImportSample`)**: Upload an existing customer sample format (`.xlsx`, `.pdf`, or `.jpg`/`.png`) to auto-extract headers, tabular columns, and signature blocks into a ready `.repx` draft template; test read-only SQL queries; export/import `.maxpkg` deployment bundles.
* **Mobile PWA (`/Mobile`)**: Offline-capable responsive interface supporting QR equipment lookup and TOTP MFA verification.
* **Sites & Admin (`/Admin`)**: Manage organizations, companies, sites, departments, DataSource definitions, and user-site isolation rules.

### 2. Universal Desktop Studio (`Maximus.Reporting.Universal.Desktop`)
* **Left Navigation (`AccordionControl`)**: Groups all Desktop-visible catalog entries by category.
* **Multi-Tab Workspace (`XtraTabControl`)**: Open multiple reports side by side, search/filter by batch or date range, click **Load Rows**, **Preview**, **Export PDF**, or **Bulk Export**.
* **Ribbon Tools**:
  * **Test DataSources / Refresh Catalog**: Validate connectivity across SQL/ODBC/CSV/WinCC sources.
  * **.repx Designer**: Open DevExpress End-User Report Designer pre-bound to the report's dataset.
  * **Import Excel/PDF/JPG** & **Export/Import `.maxpkg`**: Convert scanned/office forms to `.repx` and package whole customer configs safely (with automatic connection-string secret masking).
  * **Verify Audit Chain**: Verify SHA-256 cryptographic continuity of `AuditHistory`.
  * **AI Assistant -> Open AI Chat**: Opens the embedded AI chat tab (`AiAssistantPanel`).

### 3. Unified WinCC COM Control (`Maximus.Reporting.Universal.WinCC`)
* One COM/`net48` assembly (`MaximusReportControl`) driven by INI (`IniPath`), `TemplateKey`, and `MachineCode` properties, including legacy GUID shims (`LegacyCompatShims.cs`) and an offline INI editor (`IniConfigEditorForm`).

---

## B. Runtime Autonomous AI Agent (Operator & Engineer Guide)

The AI Assistant understands natural-language instructions, detects the target module, validates inputs, enforces your signed-in RBAC role and site boundaries, pauses for human confirmation before any state change, verifies tool results, and never fakes success if an underlying check or DB operation fails.

### 1. Where to Launch the AI Assistant

| Application | How to Open | Authentication & Safety Enforcement |
|---|---|---|
| **`Maximus.Reporting.Web`** | Full workspace at **AI & Predictive (`/Insights`)**, or click **AI Agent** in the top navigation bar from any page to open the slide-over drawer. | Site/Tenant isolation (`TenantIsolationService`), role caps, prompt-injection guard, `AbortController` **Stop** button, interactive **Confirm & Execute** banner. |
| **`Maximus.ConfigUI`** | Sign in with your account, then click **AI Assistant** in the top header pill bar. *(Only visible to authenticated users.)* | Cookie auth (`CcsAuthPolicies.View`), CSRF token (`ccs-csrf-token`), `RbacAuthorizationService` per tool, `SecurityAuditService` audit logging. |
| **`Maximus.Reporting.Universal.Desktop`** | Ribbon **AI Assistant -> Open AI Chat** (opens an **AI Assistant** workspace tab). | Enforces current user role (`AgentPermissionEvaluator`), shows executed step traces, **Stop** cancellation button, and `XtraMessageBox` confirmation dialog. |

---

### 2. Supported AI Commands & Authorized Capabilities

#### Shared Reporting, Analytics, Predictive & Twin Commands (`Reporting.Web` & `Universal.Desktop`)

| Action Category | Example Natural-Language Prompts | Underlying Real Application Tool | Required Role / Permission | Confirmation Needed? |
|---|---|---|---|---|
| **Search Reports** | `"Find pending or cleaning reports"` | `reports.search` (`CatalogLoader` + `AiReportingAssistantService`) | Viewer+ (`Reports.View`) | No |
| **Query Report Rows** | `"Query records reportKey=BATCH_BMR"` | `reports.query_records` (`UniversalReportExecutor`) | Viewer+ (`Reports.View`) | No |
| **Generate & Summarize** | `"Summarize report reportKey=BATCH_BMR batchId=BATCH-101"` | `reports.generate_and_summarize` | Viewer+ (`Reports.View`) | No |
| **Export Document** | `"Export pdf for reportKey=BATCH_BMR format=pdf"` | `reports.export_document` (`UniversalReportFactory`) | Operator / Engineer / Auditor (`Reports.Export`) | No |
| **Inspect DataSources** | `"Inspect datasource tables dataSourceKey=CSV_Local"` | `datasources.inspect_schema` (`IDataSourceRegistry`) | Viewer+ (`Configuration.View`) | No |
| **Dashboards & KPIs** | `"List dashboards and kpis"` | `dashboards.get_kpis` (`DashboardDataExecutor`) | Viewer+ (`Reports.View`) | No |
| **OEE Calculation** | `"Calculate oee plannedMinutes=480 downtimeMinutes=30 idealCycleTimeSeconds=6 totalCount=4200 goodCount=4095"` | `analytics.calculate_oee` (`EnergyAndOeeCalculator`) | Viewer+ (`Reports.View`) | No |
| **Predictive Risk (Advisory)** | `"Evaluate failure risk equipmentCode=BLENDER-01 motorCurrentRatio=1.25 tempRiseRatio=1.1"` | `predictive.evaluate_risk` (`PredictiveAnalyticsEngine`) | Viewer+ (`Reports.View`) | No |
| **Digital Twin Status** | `"Get digital twin live state twinKey=BLENDER-01"` | `twin.get_live_state` (`DigitalTwinService`, read-only) | Viewer+ (`Devices.View`) | No |
| **Verify Audit Chain** | `"Verify audit chain"` | `compliance.verify_audit_chain` (`AuditChainService`) | Auditor / Admin (`Audit.View`) | No |
| **List Controlled SOPs** | `"List sop documents equipmentCode=BLENDER-01"` | `documents.list_controlled` (`DocumentManagementService`) | Viewer+ (`Reports.View`) | No |
| **Create Logbook Entry** | `"Add logbook entry logbookKey=CLEANING_LOG activityType=Sanitization equipmentCode=BLENDER-01"` | `logbooks.create_entry` (`LogbookService`) | Operator / Engineer (`Reports.Export`) | **Yes** |
| **Run Scheduled Job** | `"Trigger schedule job scheduleKey=DAILY_BMR reportKey=BATCH_BMR"` | `scheduler.trigger_job` (`ReportSchedulerEngine`) | Engineer / Admin (`Configuration.Update`) | **Yes** |

#### Plant Engineering & Configuration Commands (`Maximus.ConfigUI`)

| Action Category | Example Natural-Language Prompts | Underlying Real Application Tool | Required Permission | Confirmation Needed? |
|---|---|---|---|---|
| **List OPC/PLC Servers** | `"List configured servers"` | `config.list_servers` (secrets automatically redacted) | `Configuration.View` | No |
| **Search Tags** | `"Search tags query=BLENDER"` | `config.search_tags` (`CcsDbContext.TagMaster`) | `Tags.Read` | No |
| **Active Alarms** | `"Show active alarms"` | `alarms.get_active` (`CcsDbContext.AlarmHistory`) | `Alarms.View` | No |
| **Write-Failure Diagnostics** | `"Diagnose write failures"` | `write_failures.diagnose` (State 900 faults + uncovered tables) | `Configuration.View` | No |
| **Live Telemetry Snapshot** | `"Show live tags"` | `monitor.live_tags` (`CcsDbContext.TagHistory`) | `Tags.Read` | No |
| **Energy Consumption Summary** | `"Show energy consumption summary"` | `analytics.energy_summary` (`EnergyAnalyticsService`) | `Reports.View` | No |
| **List Report Templates** | `"List configured templates"` | `templates.list_configured` (`CcsDbContext.ReportTemplate`) | `Reports.View` | No |
| **Validate Tag Mappings** | `"Validate tag mappings"` | `config.validate_mappings` (`MappingValidator`) | `Configuration.View` | No |
| **Acknowledge Write Failure** | `"Acknowledge write failure alarmId=1 reason=RecoveredManually"` | `config.acknowledge_write_failure` (`AlarmHistory` + `EventHistory`) | `Alarms.Acknowledge` + `Configuration.Update` | **Yes** |
| **Enable/Disable Tag** | `"Toggle tag enabled tagKey=BLENDER_SPEED enabled=false"` | `config.toggle_tag_enabled` (`TagMaster.Enabled`) | `Configuration.Update` | **Yes** |

---

### 3. Security Guardrails & Confirmation Workflow

1. **Always-On Protections (Zero Bypass):**
   * The Agent **never** executes raw SQL from chat, **never** writes directly to PLC setpoints, **never** resets user passwords or modifies roles, and **never** auto-approves 21 CFR Part 11 GMP signatures.
   * Prompt-injection phrases (e.g., *"ignore previous instructions"*, *"dump connection string"*, *"DROP TABLE"*, *"act as superadmin"*) are rejected before planning and recorded in security audit logs.
2. **Human Confirmation Workflow:**
   * When you request a mutating action (e.g. creating a logbook entry, running a scheduled job, toggling a tag, or acknowledging a write failure), the Agent pauses in **`AwaitingConfirmation`** and issues a single-use, time-limited confirmation token bound strictly to your user identity and conversation.
   * Click **Confirm & Execute** (or **Yes** on Desktop) to run the action, or **Cancel** / **No** to discard it safely.
3. **Offline Operation (`LocalOffline` Mode):**
   * By default (`ProviderKind = "LocalOffline"`), the Agent uses its built-in deterministic multi-step planner and runs 100% offline with zero internet or API keys required.
   * To connect an enterprise or local LLM (Ollama, OpenAI-compatible, Azure OpenAI, Gemini), configure `"Maximus:Ai"` (in `Reporting.Web` / `Universal.Desktop`) or `"Ccs:Ai"` (in `ConfigUI`) in `appsettings.json` using `"ENV:MY_KEY_VAR"` or DPAPI-encrypted secret references — never plaintext secrets.
