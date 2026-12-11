# Maximus — Complete Software User Manual (Master Index)

This is the complete, source-verified User Manual and End-User Training Guide for the **Maximus** solution (`Maximus.DataService.sln`).

- **Interactive Offline HTML Edition (English / हिन्दी / ગુજરાતી):** [Maximus_User_Manual_Multilingual.html](file:///E:/Maximus/docs/user-manual/Maximus_User_Manual_Multilingual.html)

---

## Manual Chapters

| Chapter | Sections Covered | File |
|---|---|---|
| **Part 1** | 1. Software Introduction, 2. Overview, 3. Architecture, 4. Complete Project & Sub-Project List | [01_INTRODUCTION_AND_ARCHITECTURE.md](file:///E:/Maximus/docs/user-manual/01_INTRODUCTION_AND_ARCHITECTURE.md) |
| **Part 2** | 5. Sub-Project Wise Documentation (All 20 Sub-Projects), 6. Module Wise Documentation (All 11 Modules) | [02_SUBPROJECTS_DETAILED_MANUAL.md](file:///E:/Maximus/docs/user-manual/02_SUBPROJECTS_DETAILED_MANUAL.md) |
| **Part 3** | 7–9. Screen-by-Screen Manual, Buttons/Fields & Step-by-Step Guide for `Maximus.ConfigUI` (All 16 Controllers) | [03_CONFIGUI_SCREEN_BY_SCREEN_MANUAL.md](file:///E:/Maximus/docs/user-manual/03_CONFIGUI_SCREEN_BY_SCREEN_MANUAL.md) |
| **Part 4** | Reporting Suite (`Maximus.Reporting.WinCC`, `BlenderWinCC`, `Desktop`), Auth Suite (`Maximus.Auth.Wpf`, `WinCC`), & `Maximus.Worker` | [04_REPORTING_AUTH_AND_WORKER_MANUAL.md](file:///E:/Maximus/docs/user-manual/04_REPORTING_AUTH_AND_WORKER_MANUAL.md) |
| **Part 5** | 10. Complete Business Workflows, 11. User Roles & Permissions, 13. Settings & Configuration | [05_WORKFLOWS_ROLES_AND_SETTINGS.md](file:///E:/Maximus/docs/user-manual/05_WORKFLOWS_ROLES_AND_SETTINGS.md) |
| **Part 6** | 14. Troubleshooting, 15. FAQ, 16. Beginner Training Guide, 17. Glossary, 18. Final Checklist | [06_TROUBLESHOOTING_FAQ_TRAINING_GLOSSARY.md](file:///E:/Maximus/docs/user-manual/06_TROUBLESHOOTING_FAQ_TRAINING_GLOSSARY.md) |
| **Part 7** | 19. Enterprise Security, OT Hardening, RBAC, Write Gateway & 21 CFR Part 11 | [07_SECURITY_AND_HARDENING_MANUAL.md](file:///E:/Maximus/docs/user-manual/07_SECURITY_AND_HARDENING_MANUAL.md) |
| **Part 8** | 20. In-Depth Protocol, Mapping Field-by-Field, Worker API & WinCC INI Reference | [08_IN_DEPTH_FIELD_AND_PROTOCOL_REFERENCE.md](file:///E:/Maximus/docs/user-manual/08_IN_DEPTH_FIELD_AND_PROTOCOL_REFERENCE.md) |
| **Part 9** | 21. Step-by-Step Practical Use Playbooks (Click-by-Click Guides) | [09_STEP_BY_STEP_USE_PLAYBOOK.md](file:///E:/Maximus/docs/user-manual/09_STEP_BY_STEP_USE_PLAYBOOK.md) |
| **Part 10** | 22. Universal Reporting Platform (`Web`, `Desktop`, `WinCC`), Digital Twin & Autonomous AI Agent | [10_UNIVERSAL_REPORTING_AND_AI_AGENT_MANUAL.md](file:///E:/Maximus/docs/user-manual/10_UNIVERSAL_REPORTING_AND_AI_AGENT_MANUAL.md) |

---

## Coverage Verification Checklist

- [x] **All 20 source projects + 5 test projects** inventoried and documented
- [x] **All 16 `Maximus.ConfigUI` Controllers & 39 Views** documented screen-by-screen (`Account`, `Home`, `LiveMonitor`, `Servers`, `Tags` + WinCC TXT/XLSX Import + OPC Browser, `Alarms`, `Mappings` + Single/Batch/PostActions/DryRun/Multi-Condition/Validate, `MappingPostActions`, `Logging`, `WriteFailures`, `Equipment`, `Templates`, `Reporting`, `Snapshot`, `Energy` + Analytics, `Licensing`)
- [x] **All 3 Reporting Applications** (`Maximus.Reporting.WinCC`, `Maximus.Reporting.BlenderWinCC`, `Maximus.Reporting.Desktop`) including Ribbon tabs, Sign-Off, Machine Serial Number header, Report Designer, and 11-tab `IniConfigEditorForm` (`[UI]` Show/Hide Batch, Alarm, Audit tabs)
- [x] **All 4 Authentication Projects** (`Maximus.Auth.Core`, `Maximus.Auth.Infrastructure`, `Maximus.Auth.Wpf`, `Maximus.Auth.WinCC`) covering 21 CFR Part 11 login, password policy, lockout, sessions, user/group management, and audit logs
- [x] **Worker & Background Services** (`Maximus.Worker`, `Maximus.Services`) including 9 protocols, Store-and-Forward, Zero-Downtime Differential Hot-Reload, Active/Standby HA Leader Election, and EMS Alerts/Scheduled Reports
- [x] **End-to-End Business Workflows, Roles & Permissions Matrix, Troubleshooting, FAQ, Beginner Training Guide, & Glossary**
- [x] **Visual Architecture & Data-Flow Diagrams** ([maximus_system_architecture.jpg](file:///E:/Maximus/docs/images/maximus_system_architecture.jpg), [maximus_data_flow_pipeline.jpg](file:///E:/Maximus/docs/images/maximus_data_flow_pipeline.jpg))
- [x] **Multi-Database Support (`SqlServer`, `PostgreSql`, `MySql`, `Oracle`, `Sqlite`)** for both End-Users (`appsettings.json`) and Developers (`CcsDbContextFactory`, `DatabaseSchemaHealer`, `DynamicMappingSink`, `SqlWorkerLeaseCoordinator`)
- [x] **Universal Multi-Head Reporting & Digital Twin** (`Maximus.Reporting.Web`, `Maximus.Reporting.Universal.Desktop`, `Maximus.Reporting.Universal.WinCC`, `Maximus.DigitalTwin`, `Maximus.Predictive`, Excel/PDF/Image sample importer, `.maxpkg` bundling)
- [x] **Runtime Autonomous AI Agent (`Maximus.AI`)** across `Maximus.Reporting.Web`, `Maximus.ConfigUI`, and `Maximus.Reporting.Universal.Desktop` (13 Shared tools + 10 ConfigUI Engineering tools, RBAC & prompt-injection guards, human confirmation workflow, offline deterministic planner)
