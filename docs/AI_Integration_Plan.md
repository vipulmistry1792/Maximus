# AI Agent Integration & Implementation Plan (`e:\Maximus`)

This plan turns the existing `Maximus.AI` advisory foundation into a full **Project-Aware Autonomous Runtime AI Agent** integrated seamlessly with `Maximus.Reporting.Web`, `Maximus.ConfigUI`, and `Maximus.Reporting.Universal.Desktop`, strictly respecting existing RBAC, tenant isolation, parameterized repositories/services, and 21 CFR Part 11 guardrails.

---

## 1. Architecture Fit & Design Principles

1. **Extend `Maximus.AI` (do not duplicate or rewrite)**:
   - Keep `AiProviderConfig`, `IAiCompletionClient` (`HttpOpenAiCompatibleClient` with `LocalOffline`, `LocalOllama`, `OpenAICompatible`, `AzureOpenAI`, `Gemini`), `SensitiveDataRedactor`, `AiReportingAssistantService`, and `VisionTemplateBlueprintExtractor`.
   - Add a clean modular `Agent/` namespace inside `Maximus.AI` containing tool abstractions, registry, prompt-injection firewall, planner/orchestrator, conversation store, confirmation tokens, and deterministic local fallback planner (so the application works even when no cloud/local LLM is reachable!).
2. **Host-Injected Tool Handlers via DI**:
   - Because `Maximus.AI` does not reference `Maximus.ConfigUI` or `Maximus.Infrastructure.Sql` directly (clean dependency graph), define `IAgentTool`, `AgentToolDefinition`, `AgentExecutionContext` (containing the authenticated `SecurityPrincipal`, `TenantContext`, correlation ID, confirmation flag, and `CancellationToken`) inside `Maximus.AI`.
   - Register host-specific tool providers via DI:
     - **Shared Reporting Tools** (registered in `Maximus.Reporting.Web` and `Maximus.Reporting.Universal.Desktop`): Report search, query list, report payload, export, summarize, dashboard execute, OEE compute, predictive risk, digital twin state, audit chain verify, datasource schema inspect, logbook add (confirmed), scheduler run (confirmed).
     - **ConfigUI Plant Engineering Tools** (registered in `Maximus.ConfigUI`): Live tag snapshot, active alarms feed, server list, tag search, equipment/site lookup, energy analytics query, report template list, mapping validate, dry-run/save (confirmed), acknowledge write failure (confirmed).
3. **Runtime Autonomous Pipeline**:
   ```
   User Natural Language Input
     -> PromptInjectionGuard (detects jailbreaks / raw SQL / secret exfiltration attempts)
     -> ConversationContextLoader (per-user session history, bounded window)
     -> Intent & Module Detector + Multi-Step Planner
        (LLM function/JSON-plan mode OR deterministic offline keyword+schema planner)
     -> Tool Selector & JSON Schema Argument Validator
     -> Security Gate: RBAC Permission + TenantIsolationService check
        (Denied? Immediately record AuditLog & stop cleanly)
     -> Confirmation Gate: IsToolDestructiveOrMutating?
        (If yes & not confirmed -> Pause, create signed pending action token, return Confirmation Card)
     -> Execute Approved Tool Handler via Real Application Service
        (Retry transient reads only; Enforce max step limit = 6; Respect CancellationToken)
     -> Result Verification & Audit Logging (IAuditService / AiUsageAuditEntry)
     -> Final Grounded Response (cites exact tool outputs; never fakes success)
   ```

---

## 2. Initial Tool Catalog (Dynamic Registry)

| Tool Name | Risk Tier | Required Permission | Backed By Real Service / Controller Logic |
|---|---|---|---|
| `reports.search` | Read | `Reports.View` | `CatalogLoader` + `AiReportingAssistantService` |
| `reports.query_records` | Read | `Reports.View` | `UniversalReportExecutor` |
| `reports.generate_and_summarize` | Read | `Reports.View` | `UniversalReportExecutor` + `AiReportingAssistantService` |
| `reports.export_document` | Read/Export | `Reports.Export` | `UniversalReportFactory` |
| `datasources.inspect_schema` | Read | `Configuration.View` | `IDataSourceRegistry` (`SqlValidationResult` / Schema APIs) |
| `dashboards.get_kpis` | Read | `Reports.View` | `DashboardDataExecutor` |
| `analytics.calculate_oee` | Read/Compute | `Reports.View` | `EnergyAndOeeCalculator` |
| `analytics.energy_summary` | Read | `Configuration.View` / `Reports.View` | `EnergyAnalyticsService` (ConfigUI) |
| `predictive.evaluate_risk` | Read/Compute | `Reports.View` | `PredictiveAnalyticsEngine` |
| `twin.get_live_state` | Read | `Devices.View` / `Reports.View` | `DigitalTwinService` |
| `compliance.verify_audit_chain` | Read | `Audit.View` | `AuditService.VerifyChainAsync` / `AuditChainService` |
| `monitor.live_tags` | Read | `Tags.Read` | `OpcConnectionManager.TryGetLatestValue` (`LiveMonitor`) |
| `alarms.get_active` | Read | `Alarms.View` | `CcsDbContext.AlarmHistory` / `AlarmsController.Active` query |
| `config.list_servers_and_tags` | Read | `Configuration.View` | `SqlConfigurationStore` |
| `logbooks.create_entry` | **Mutating (Confirm)** | `Configuration.Update` / Operator | `LogbookService` |
| `templates.clone_or_update_draft` | **Mutating (Confirm)** | `Configuration.Update` | `ReportTemplateService` |
| `scheduler.trigger_job` | **Mutating (Confirm)** | `Configuration.Update` | `ReportSchedulerEngine` |
| `config.acknowledge_write_failure` | **Mutating (Confirm)** | `Alarms.Acknowledge` | `CcsDbContext.WriteFailureAction` / `AuditService` |

*Forbidden permanently from AI autonomy*: Raw SQL execution, PLC setpoint writes (`PlcWrite`), user deletion/password resets, and automated 21 CFR Part 11 GMP signature approval.

---

## 3. UI Integration Without Redesigning Existing Apps

1. **`Maximus.Reporting.Web` (`Views\Insights\Index.cshtml` + Global Slide-Over Drawer in `_Layout.cshtml`)**:
   - Upgrade `/Insights` and add a lightweight collapsible **"Maximus AI Assistant"** drawer/panel wired to `POST /api/ai/agent/chat`, `POST /api/ai/agent/confirm/{token}`, `POST /api/ai/agent/cancel/{runId}`, matching existing `#0f172a`/`#2563eb` CSS styling.
   - Displays streamed/step-by-step execution badges (Intent -> Tool -> Auth -> Output), interactive Confirm/Cancel card for mutating actions, Cancel button (`AbortController`), and clickable links to generated reports/exports.
2. **`Maximus.ConfigUI` (`Views\Shared\_Layout.cshtml` + `AgentController`)**:
   - Add an `AgentController` protected by `[Authorize(Policy = CcsAuthPolicies.View)]` and `[ValidateAntiForgeryToken]`, deriving `SecurityPrincipal` directly from `HttpContext.User` claims and checking `RbacAuthorizationService` per tool call.
   - Add an unobtrusive top-bar toggle button opening an AI Assistant side drawer matching ConfigUI's existing CSS variables (`--navy`, `--muted`, `ccs-csrf-token`).
3. **`Maximus.Reporting.Universal.Desktop` (`MainForm.cs`)**:
   - Add an "AI Assistant" `BarButtonItem` + dockable/tabbed DevExpress Chat Panel (`XtraUserControl`) wired to the in-process `AutonomousAiAgentService` with current Windows/Operator principal, step status log, cancellation token, and DevExpress confirmation `XtraMessageBox`.

---

## 4. Production Runtime & Configuration

- Extend `appsettings.json` (`"Maximus:Ai"` / `"Ccs:Ai"` section — zero hardcoded keys):
  - `ProviderKind` (`LocalOffline`, `LocalOllama`, `OpenAICompatible`, `AzureOpenAI`, `Gemini`)
  - `EndpointUrl`, `ModelName`, `ApiKeySecretRef` (resolved via `SecretProtectionService.ResolveSecret`, supporting `DPAPI:` / `ENV:` references)
  - `MaxStepsPerRun` (default `6`), `ToolTimeoutSeconds` (default `30`), `RequireConfirmationForMutations` (default `true`)
- If `ProviderKind == LocalOffline` or remote endpoint fails/times out, the Agent degrades gracefully to its **Deterministic Intent & Tool Planner**, continuing full read/search/report/OEE/diagnostic execution offline.

---

## 5. Implemented Stages & Verification Status (Completed)

| Stage | Scope & Implemented Files | Verification Gate |
|---|---|---|
| **Stage A** *(Completed)* | `src/Maximus.AI/Agent/` (`AgentContracts.cs`, `PromptInjectionGuard.cs`, `AgentToolRegistry.cs`, `AgentConversationStore.cs`, `PendingConfirmationStore`, `AgentPlanner.cs`, `AutonomousAiAgentService.cs`) | `AutonomousAgentCoreTests`: **12 tests passing** (auth denial, 4 prompt-injection vectors, offline multi-step + history isolation, LLM privilege escalation denial, user-bound single-use confirmations, read retry vs failure verification, missing params, cancellation, LLM->offline fallback) |
| **Stage B** *(Completed)* | `src/Maximus.AI/Tools/` (`SharedReportingTools.cs`, `SharedReportingToolFactory.cs`) — **13 shared tools**: `reports.search`, `reports.query_records`, `reports.generate_and_summarize`, `reports.export_document`, `datasources.inspect_schema`, `dashboards.get_kpis`, `analytics.calculate_oee`, `predictive.evaluate_risk`, `twin.get_live_state`, `compliance.verify_audit_chain`, `documents.list_controlled`, `logbooks.create_entry`, `scheduler.trigger_job` | `SharedReportingToolsTests`: **3 integration tests passing** against CSV DataSource, `UniversalReportFactory`, `EnergyAndOeeCalculator`, `PredictiveAnalyticsEngine`, `DigitalTwinService`, `DocumentManagementService`, `ReportSchedulerEngine`, `LogbookService`, and `TenantIsolationService` |
| **Stage C** *(Completed)* | `src/Maximus.Reporting.Web/` (`Program.cs`, `Controllers/Api/AgentApiController.cs`, `Views/Insights/Index.cshtml`, `Views/Shared/_Layout.cshtml`) | `StageCWebAgentTests`: MVC API integration test passing; `Maximus.Reporting.Web` builds with **0 errors, 0 warnings** |
| **Stage D** *(Completed)* | `src/Maximus.ConfigUI/` (`Services/ConfigUiAgentTools.cs`, `Controllers/AgentController.cs`, `Program.cs`, `Views/Shared/_Layout.cshtml`) — **10 engineering tools**: `config.list_servers`, `config.search_tags`, `alarms.get_active`, `write_failures.diagnose`, `monitor.live_tags`, `analytics.energy_summary`, `templates.list_configured`, `config.validate_mappings`, `config.acknowledge_write_failure`, `config.toggle_tag_enabled` | `StageDConfigUiAgentTests`: SQLite in-memory EF Core test passing (`RbacAuthorizationService`, `SecretProtectionService`, write-failure ack + `EventHistory` audit, `TagMaster` toggle); `Maximus.ConfigUI` builds with **0 errors** |
| **Stage E** *(Completed)* | `src/Maximus.Reporting.Universal.Desktop/` (`Program.cs`, `UI/AiAssistantPanel.cs`, `UI/MainForm.cs`) | `StageEDesktopAgentTests`: DevExpress panel test passing; `Maximus.Reporting.Universal.Desktop` builds with **0 errors, 0 warnings** |

### Latest Observed Verification Run
- `Maximus.Reporting.Tests`: **52 passed, 0 failed, 0 skipped**
- `Maximus.UnitTests`: **63 passed, 0 failed, 0 skipped**
- `Maximus.Auth.Tests`: **32 passed, 0 failed, 0 skipped**
