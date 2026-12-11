# Maximus.DataService — Complete System Guide

*An in-depth guide to what this system is, how it is put together, and how it is used —
from commissioning a machine to signing off a batch report.*

---

## 1. What this system is

**Maximus.DataService** is an industrial data-collection, batch-recording and reporting system for
the **Fitzpatrick CCS roller-compactor line** at **Granules India Ltd., Gagillapur**. It runs
against three machines — **CCS1025, CCS320 and CCS720** — each an S7 PLC that was previously
monitored by a WinCC SCADA station.

It replaces the old approach in which WinCC C-scripts and hand-written SQL inserts captured
process data and produced batch reports. Those scripts were brittle: a silent failure meant a
batch record simply never appeared, and QA discovered the gap days later. Maximus.DataService turns
that hand-coded behaviour into **configuration**: an operator picks a tag, a destination table
and a trigger in a web UI, and the service does the write — with idempotency, an audit trail,
and an alert if the write ever fails.

Three things define it:

1. **It is configuration-driven, not code-driven.** What data is collected, where it is written,
   when a batch starts, and how the report looks are all data in a database, editable through a
   web UI — not compiled logic.
2. **It is built for a validated (21 CFR Part 11) environment.** Every change is audit-logged in a
   hash-chained trail, reports can require electronic signatures, and a failed batch write raises
   an alarm rather than vanishing quietly.
3. **It faithfully mirrors the WinCC world it came from.** The tag names, alarms, batch record
   shape (`Batch_Summary` + `DataLog`) and recipe parameters are taken directly from the machines'
   WinCC exports, so the output lines up with the legacy records a reviewer already trusts.

By the numbers, for the three machines combined: **2,914 tags**, **263 alarms**, **332 recipe
parameters**, across **27 database tables**.

---

## 2. The big picture

The system is three applications sharing one SQL Server database:

```
   ┌──────────────┐      OPC DA / S7        ┌───────────────────────────┐
   │  CCS PLCs    │◄───────────────────────►│   Maximus.Worker (service)    │
   │ 1025/320/720 │   tags, alarms, writes  │  collect → filter → sink  │
   └──────────────┘                         └────────────┬──────────────┘
                                                          │ writes
                                              ┌───────────▼─────────────┐
   ┌──────────────┐   edits config           │      SQL Server         │
   │  Maximus.ConfigUI│─────────────────────────►│  (the single CCS DB)    │
   │  (web app)   │   servers/tags/mappings  │  history + batch + audit │
   └──────────────┘                          └───────────┬─────────────┘
                                                          │ reads
                                              ┌───────────▼─────────────┐
   ┌──────────────┐   opens & signs          │  Maximus.Reporting.Desktop  │
   │  QA / Eng    │─────────────────────────►│  (WinForms + DevExpress)│
   └──────────────┘   batch report PDF       │  batch report + e-sign  │
                                             └─────────────────────────┘
```

- **Maximus.Worker** is the always-on Windows service. It connects to the PLCs, reads tags on a
  schedule, evaluates alarms, and writes both a time-series history and the configured batch
  records into SQL.
- **Maximus.ConfigUI** is an ASP.NET Core MVC web app. It is how a person configures everything the
  Worker does — servers, tags, alarms, data mappings, post-actions, write-failure actions,
  logging — without editing code or restarting anything.
- **Maximus.Reporting.Desktop** is a WinForms + DevExpress application. QA opens a batch, reviews it,
  and prints or signs the GMP batch report.

The data path for one reading: **PLC tag → OPC collector → deadband filter → sink → SQL table**.
For a batch: **batch-trigger tag fires → DynamicMappingSink assembles a row from the mapped tags →
writes `Batch_Summary` / `DataLog` → runs the PLC handshake → the desktop app renders the report.**

---

## 3. The three machines

| Machine | PLC connection (WinCC) | Tags | Alarms | Drive set (report) |
|---|---|---|---|---|
| CCS1025 | `FITZ_PLC` @ 192.100.100.1 | 1,121 | 91 | HFS, VFS, IFS, SB, ROLLS, MILL |
| CCS320  | `PLC` @ 192.100.100.1      | 787   | 88 | HFS, VFS, ROLLS, MILL |
| CCS720  | `FITZ_PLC` @ 192.100.100.1 | 1,006 | 84 | HFS, VFS, ROLLS, MILL |

All three are Siemens S7-1200/1500 PLCs reached over `S7ONLINE` (rack 0, slot 1). The IP is the
real value from the WinCC connection string — each HMI↔PLC pair sits on its own network, which is
why all three read `192.100.100.1`. Set the real per-site IPs before go-live.

The drives are the roller-compactor's motors: **HFS** (horizontal feed screw), **VFS** (vertical
feed screw), **IFS** (inclined feed screw), **SB** (sheet breaker), **ROLLS**, and **MILL(S)**.
Each reports a current (AMP) and a speed (RPM); the rolls additionally report force, gap and
pressure. Not every machine has every drive — this is handled per-machine (see §9).

---

## 4. Solution structure

The solution follows **Clean Architecture**: dependencies point inward, and the domain core knows
nothing about SQL, OPC or the UI.

| Project | Layer | Responsibility |
|---|---|---|
| `Maximus.Core` | Domain | Entities (DeviceMaster, TagMaster, TagWriteMapping, …), enums, and the abstractions (`IConfigurationStore`, `ITagDataSink`, `ITagWriter`, …) everything else implements. |
| `Maximus.Application` | Application | Use-case orchestration and the background task queue. |
| `Maximus.Configuration` | Application | Strongly-typed options (`CcsOptions`) bound from `appsettings.json`. |
| `Maximus.Services` | Application | The hosted services that run inside the Worker (collector, watchdog, heartbeat, config watcher, queue/store-forward writers). |
| `Maximus.Infrastructure.Sql` | Infrastructure | EF Core `CcsDbContext`, the SQL configuration store, the `DynamicMappingSink`, and the target-table provisioner. |
| `Maximus.Infrastructure.Opc` | Infrastructure | OPC DA / S7 / UA clients and the connection manager. |
| `Maximus.Infrastructure.Csv` | Infrastructure | CSV history logger. |
| `Maximus.Infrastructure.Logging` | Infrastructure | Structured logging + service-log sink. |
| `Maximus.Infrastructure` | Infrastructure | Cross-cutting infrastructure glue. |
| `Maximus.Worker` | Host | The Windows-service entry point; wires everything together. |
| `Maximus.ConfigUI` | Host | The MVC configuration web app. |
| `Maximus.Reporting.Desktop` | Host | The WinForms + DevExpress batch-report app. |
| `Maximus.UnitTests` / `Maximus.IntegrationTests` | Tests | Automated tests. |

---

## 5. The Worker — data collection

`Maximus.Worker` is the heart of the system. It hosts six background services:

- **OpcCollectorHostedService** — the collector. It reads the enabled `ServerConfiguration` rows,
  connects to each PLC, subscribes to (or polls) the mapped tags, and pushes each reading through
  the sink chain. If there are no enabled server rows it falls back to `appsettings.json`.
- **ConfigWatcherHostedService** — watches for configuration changes (made in ConfigUI) and
  re-applies them live, so most edits take effect without a restart.
- **HeartbeatHostedService** — writes a periodic liveness signal.
- **WatchdogHostedService** — detects a stalled collector or dead connection and forces a recovery.
- **QueueWriterHostedService** — drains the background write queue into SQL.
- **StoreForwardHostedService** — when the database is unreachable, readings are held in a
  store-and-forward queue and replayed when it returns, so a transient DB outage loses nothing.

**Sinks.** A reading can fan out to several sinks: the SQL history sink (`TagHistory`), the CSV
logger, and the **DynamicMappingSink** (the batch-write engine, §7). A `DeadbandFilter` drops
readings that haven't changed beyond a configured threshold, so history stays compact.

**Alarms.** An `AlarmEvaluator` turns tag values into `AlarmHistory` / `EventHistory` rows using
the `AlarmConfiguration` table (ISA-18.2 style: limits, bit alarms, priority, hysteresis).

**Server → device scoping.** Each `ServerConfiguration` row is scoped to its own devices via
`DeviceMaster.ServerId`, so three machines running against one database each poll only their own
tags rather than all three.

---

## 6. The database

One SQL Server database holds everything. The 27 tables fall into groups:

**Master & configuration** (edited via ConfigUI, seeded at commissioning)
- `ServerConfiguration` — one row per PLC connection.
- `DeviceMaster` / `DeviceConfiguration` — the machines and their protocol settings.
- `TagMaster` / `TagConfiguration` — every acquired tag and how it's sampled.
- `AlarmConfiguration` — alarm limits/bits per tag.
- `TagWriteMapping` / `MappingPostAction` / `WriteFailureAction` — the batch-write pipeline.
- `LoggingConfiguration` — CSV/SQL/file logging switches.
- `ReportTemplate` / `ReportTemplateField` — report-engine templates.

**History & operational** (written at runtime, never seeded)
- `TagHistory` — the time-series of readings.
- `AlarmHistory` / `EventHistory` — alarm and engineering events.
- `AuditHistory` — the hash-chained 21 CFR Part 11 audit trail.
- `CommunicationLog` / `ServiceLog` — connectivity and service diagnostics.
- `DeadLetterQueue` / `StoreForwardQueue` — resilience queues.

**Batch & recipe** (the WinCC-UserArchive-equivalent layer)
- `Batch_Summary` — one row per batch (header: recipe, product, start/end, sign-off).
- `DataLog` — the per-interval process snapshot during a batch.
- `Parameters` — the recipe parameter dictionary (332 rows from the External DB).
- `ParameterMinMax` — min/max limit pairs.
- `EquipmentSettings` — an EAV of parameter values per machine.
- `BatchHistory` / `BatchSummary` — EF-model batch tables retained for compatibility.

**Schema is explicit and reviewable.** Rather than relying on EF's `EnsureCreated`, the schema
ships as guarded, idempotent DDL under `db/schema/` so a validated deployment has an auditable
create script.

---

## 7. The batch write pipeline (how a batch is captured)

This is the core mechanism that replaced the WinCC C-scripts. It is driven entirely by three
tables and executed by the `DynamicMappingSink`.

**`TagWriteMapping`** declares *where a value goes*: a source tag, a target table, a target
column, an operation (Insert / Update / Upsert), and a trigger:
- `OnChange` — every accepted reading.
- `OnInterval` — every N seconds (used for the `DataLog` process snapshot).
- `OnTrigger` — when a boolean tag becomes true (used for batch start).
- `OnBatchEnd` — when the batch-end tag fires (used for batch end).

Mappings that share a `(TargetTable, RowGroup)` are combined into **one row**, so a whole batch
record is written once with all its columns rather than one row per tag.

**A CCS batch, end to end:**
1. `Batch_Running` goes true → the `OnTrigger` mappings write the `Batch_Summary` header row:
   `Batch_ID` (from `PLC_BATCH_NAME`), `Recipe_Name`, `Product_Name`, `Batch_Start`, and the
   `Machine`.
2. While the batch runs, the `OnInterval` mappings insert a `DataLog` row every interval — each
   drive's current and speed, roll force and gap — keyed on `Batch_ID`.
3. `END_BATCH` fires → the `OnBatchEnd` mapping stamps `Batch_End`.
4. **`MappingPostAction`** runs the handshake: it writes `END_BATCH = 0` back to the PLC so the
   PLC knows the record landed and doesn't re-fire the trigger.

**Idempotency.** Before an insert, the sink can skip the row if one with the same identity already
exists (`IdempotencyColumns`). This is what prevents a duplicate batch when the row committed but
the handshake write failed and the PLC re-fired.

**`WriteFailureAction`** closes the loop for failures: if a batch write throws or matches no row,
it raises an `AlarmHistory` row and an `EventHistory` row (and optionally drives a WinCC fault
tag), so a missing record announces itself instead of being discovered later. After a later
success the fault self-clears.

**Provisioning.** The wide `DataLog` / `Batch_Summary` tables exist as explicit DDL; any other
mapped target table is created and column-extended automatically by the `TargetTableProvisioner`
from the mapping definitions.

---

## 8. The ConfigUI (web app)

`Maximus.ConfigUI` is where a person configures the Worker. Each nav item is a page:

| Page | Configures |
|---|---|
| **Dashboard** | Health overview. |
| **Protocol & Servers** | `ServerConfiguration` — the PLC connections (protocol, endpoint, poll rate). |
| **Tags** | `TagMaster` / `TagConfiguration` — the acquired tags and sampling. |
| **Alarms** | `AlarmConfiguration` and the active-alarm list. |
| **Data Mapping** | `TagWriteMapping` — the batch/history write rules. |
| **Post-Actions** | `MappingPostAction` — the PLC handshake writes after a mapped row commits. |
| **Data Logging** | `LoggingConfiguration` — CSV/SQL/file logging. |
| **Write Failures** | `WriteFailureAction` — how a failed batch write alerts. |
| **Reporting** | Edits the desktop app's `appsettings.json` (identity, per-machine profiles, formats) with validation and rolling backups. |

The write-target lists in the mapping and write-failure pages are **derived at runtime** (history
tables + tables any mapping already writes), so they follow the live model — `DataLog`,
`Batch_Summary` — with nothing hardcoded. The protocol list is derived from the `OpcProtocol` enum.

---

## 9. The Reporting.Desktop app

`Maximus.Reporting.Desktop` (WinForms + DevExpress XtraReports) produces the GMP batch report. The
operator picks a batch from a filterable grid, previews it, and prints/exports or signs it.

**The CCS batch report** (see `docs/10-CCS-Batch-Report-Spec.md` for the exact layout) has:
Cover → repeating header → **Recipe Parameters** (start/end values) → **Batch Alarms** →
**Batch DataLog** (per-drive AMP/RPM, roll force, roll gap) → **Audit Logs** →
**Load / Speed / Roll-Gap / Roll-Gap-Control / Roll-Force trend charts** → **Checked/Verified
sign-off page**. Empty sections still print their header and a "no data" line, exactly like the
legacy WinCC report, so a reviewer can tell an empty section from a failed query.

**Per-machine visibility.** Because the three models have different drive sets, the DataLog columns
and trend series are chosen per machine from `Ccs:Reporting:MachineProfiles` — CCS320 hides IFS/SB,
CCS720 matches its sample printout, CCS1025 shows the full set. Edit in `appsettings.json` or the
ConfigUI Reporting page; adding/removing a drive from a machine's `Drives` reveals/hides its column
*and* its trend series with no rebuild.

**Printed By / audit user.** The "Printed By" line and the report audit entries use the current
Windows login of the reporting station (`Environment.UserName`) — i.e. the WinCC Explorer user's
account — so attribution is automatic.

**Identity.** The cover carries the CCS identity (Granules India Ltd. Gagillapur, Model CCS720,
Serial CCS720-0101, Equipment ID GMB/MF/320, "A Unit of IDEX Corporation"), all configurable.

---

## 10. Compliance (21 CFR Part 11)

- **Hash-chained audit trail.** Every configuration change and report action writes an
  `AuditHistory` row whose `SignatureHash` chains to the previous row, so tampering is detectable.
- **Electronic signatures.** With `RequireSignOff` on, printing/exporting a report requires an
  e-signature recorded in the audit trail.
- **Write-failure alerting.** A missing batch record is treated as the worst outcome and is
  actively alarmed (§7), because for a Part 11 record an undetected gap is unacceptable.
- **Empty-section printing** and the two-clock audit/alarm sourcing (see
  `docs/02-Data-Sources-And-TimeZones.md`) exist so a reviewer's comparison against archived
  records is always valid.

---

## 11. Deploying and running

**Prerequisites:** .NET 8 SDK, SQL Server, and the private DevExpress NuGet feed (for the desktop
app). The Worker and ConfigUI have no proprietary dependencies.

1. **Build:** `dotnet restore` then `dotnet build Maximus.DataService.sln` (DevExpress feed configured).
2. **Create the schema and seed the database** using the machine-wise SQL tree:
   - Run everything in **`db/shared/`** once (order in `db/shared/README.md`).
   - For each machine, run its folder **`db/machines/<MACHINE>/`** — steps `01`→`05`, or the
     single one-shot **`CCS<MACHINE>_complete_s7.sql`**. See `db/README.md`.
   - To add a machine later, run only its folder; nothing else is touched.
3. **Point the apps at the database:** set `Ccs:Database:ConnectionString` in the Worker, ConfigUI
   and Reporting `appsettings.json`.
4. **Fix the real PLC IPs** in the seeded `ServerConfiguration` / `DeviceConfiguration` rows.
5. **Install the per-machine license** (`license/<MACHINE>.lic`) — see `docs/11`. Then
   **run the Worker** as a Windows service; open the **ConfigUI** to confirm servers/tags are
   acquiring; run the **Reporting** app to generate a batch report.

---

## 12. Using it day to day

**Engineer — commission or change collection.** Add a PLC in *Protocol & Servers*, add or edit
tags in *Tags*, set alarm limits in *Alarms*. To capture a new value into the batch record, add a
*Data Mapping* (tag → `DataLog`/`Batch_Summary` column + trigger); if the PLC needs a handshake,
add a *Post-Action*.

**Operator — run batches.** Nothing to do in software: when the PLC sets `Batch_Running` and later
`END_BATCH`, the Worker captures the header, the interval process log, and the handshake
automatically.

**QA — review and sign.** Open the Reporting app, pick the batch, review the parameters, alarms,
data log, trends and audit trail, then print or electronically sign. The "Checked By / Verified By"
page and the audit trail record who did what.

---

## 13. Configuration reference (key settings)

All three apps read a shared `Ccs:Database` section; each adds its own:

- **Worker** — `Ccs:Opc` (poll intervals, reconnect), `Ccs:Database:AutoMigrate` (leave off in
  production; use the explicit schema scripts), logging switches.
- **ConfigUI** — the database connection; it writes the other config into SQL.
- **Reporting** — `Ccs:Reporting`: identity (`CompanyName`, `SiteName`, `MachineModel`,
  `SerialNumber`, `EquipmentId`, `FooterText`), `MachineProfiles` (per-machine drive/trend
  visibility), formats (`DateFormat`, `NumberFormat`), `RequireSignOff`, `ShowEmptySections`.

Full detail is in `docs/06-Configuration-Reference.md`.

---

## 14. Tooling (regenerating from source)

Three Python generators under `tools/` rebuild the seed from the WinCC exports in `wincc-source/`,
so a change at the machine can be re-imported rather than hand-edited:

- `generate_seed.py` — devices, tags, alarms, and the combined/per-machine files, plus the server
  file. Reads `*_Tags.txt` / `*_Alarms.txt`.
- `generate_userarchive.py` — the `Batch_Summary` / `DataLog` DDL and the
  `Parameters` / `ParameterMinMax` / `EquipmentSettings` seed from `CCS_External_DB.xlsx`.
- `generate_batch_mappings.py` — the `TagWriteMapping` / `MappingPostAction` batch pipeline.

Each is repo-relative and re-runnable (`CCS_WINCC_SRC` / `CCS_SEED_OUT` override the paths).

---

## 15. Extending it

- **New collected value** → add a `TagMaster` row (Tags page); it flows to `TagHistory`
  automatically once acquired.
- **New batch column** → add a `TagWriteMapping` targeting `DataLog`/`Batch_Summary`; the
  provisioner adds the column if needed.
- **New machine** → add a `ServerConfiguration` + `DeviceMaster` + its tags, and a
  `MachineProfiles` entry for the report.
- **New report layout** → drop a `{recipe}.repx` DevExpress template in the template folder, or
  edit `BatchReportDocument` (see `docs/10`).

---

## 16. Troubleshooting (first checks)

- **No data at all** → is there an *enabled* `ServerConfiguration` row? With none, the Worker uses
  `appsettings.json` and ignores the DB seed. (Run `00_ccs_servers.sql`.)
- **Tags read but nothing acquired** → check the PLC IP in `ServerConfiguration`/`DeviceConfiguration`
  and that the tag is `Enabled`.
- **No batch rows** → confirm the batch mappings (`03_ccs_batch_mappings.sql`) are loaded and the
  `Batch_Running` / `END_BATCH` trigger tags are acquiring.
- **Batch report blank column** → check the machine's `MachineProfiles.Drives` includes that drive.
- **A batch record went missing** → check the *Write Failures* page and `AlarmHistory`/`EventHistory`.

More in `docs/08-Troubleshooting.md`.

---

## 17. Glossary

- **CCS** — the Fitzpatrick roller-compactor line (CCS1025/320/720).
- **DataLog** — the per-interval process-value table during a batch.
- **Batch_Summary** — the one-row-per-batch header.
- **Drive** — a compactor motor: HFS, VFS, IFS, SB, ROLLS, MILL.
- **Mapping** — a `TagWriteMapping` rule: tag → table/column + trigger.
- **Post-action** — a handshake write back to the PLC after a mapped row commits.
- **Sink** — a destination for readings (SQL history, CSV, the dynamic mapping sink).
- **Store-and-forward** — the queue that holds readings when the DB is unreachable.
- **WinCC UserArchive** — the legacy WinCC batch tables this system's `Batch_Summary`/`DataLog`
  mirror.

---

*This guide is the top-level entry point. The numbered documents under `docs/` go deeper on data
sources and time zones (02), the report dataset (03), configuration (06), deploy (07),
troubleshooting (08), write-failure alerting (09) and the CCS report layout (10).*
