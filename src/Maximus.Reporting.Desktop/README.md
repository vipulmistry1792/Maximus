# Maximus.Reporting.Desktop

> **Full documentation lives in [`docs/`](../../docs/).** Start with
> [00-README](../../docs/00-README.md). Before changing anything that reads alarms or
> audit entries, read [02-Data-Sources-And-TimeZones](../../docs/02-Data-Sources-And-TimeZones.md) —
> two databases, two clocks, and the −330 minute shift lives there.

A DevExpress **XtraReports 22.2** WinForms desktop application for generating **batch
reports** (Production / CIP / SIP / Drain) directly from the `Maximus.DataService` database —
the WinCC-replacement platform for the CCS Fitzpatrick roller-compactor pharma line.

It is a thin **presentation head** over the existing Clean Architecture solution: it reuses
the same `CcsDbContext`, repositories, unit of work, audit chain, report service and the
database-driven template engine that the Worker and ConfigUI use. No data-access or
compliance logic is duplicated here.

---

## What it does

- **Browse batches** from `BatchHistory` with recipe / date-range / batch-ID filters.
- **Preview** a fully formatted report (DevExpress Ribbon preview) for the selected batch.
- **Print** to any printer via the standard print dialog.
- **Export** to **PDF/A-2b** (archival) or **XLSX**, with a GMP-friendly filename
  (`{RecipeType}_{BatchId}_{yyyyMMdd_HHmmss}.{ext}`) in the configured `Reports` folder.
- **Design templates** with the DevExpress End-User Report Designer and save a per-recipe
  `.repx` override — layout changes require no rebuild.
- **Verify the audit chain** — runs the platform's SHA-256 hash-chain verification over
  `AuditHistory` and reports whether it is intact.
- **Audit Report** — a standalone, formatted audit-trail report over an operator-chosen
  window, read from a **separate audit database** (the WinCC `cl_traildata` table). Preview,
  or export to PDF/A-2b / XLSX (sign-off + audit-chain logging apply to exports).

### Audit / Alarms / Trends (separate audit database)

`cl_traildata` and the WinCC alarm/tag logs live in a **different database** from Maximus, so
they are reached through their own connection — never `CcsDbContext`. Configure it under
`Ccs:AuditDatabase` in `appsettings.json`:

- `ConnectionString` — the WinCC/SIMATIC audit database (SQL Server).
- `UtcOffsetMinutes` — the operator picks the window in **local** time in the UI; the stored
  `cl_traildata.DateTime` is **UTC**, so each query shifts the boundaries by this value.
  For IST (UTC+05:30) use **`-330`** (i.e. `DATEADD(MINUTE, -330, @param)`).
- `AuditQuery` — the finalised `cl_traildata` query (preset). Parameters: `@AuditStart`,
  `@AuditStop` (local, from the UI) and `@OffsetMinutes`.
- `AlarmsQuery` / `TrendsQuery` — **blank by default**; paste the site's alarm-log and
  tag-log queries (see `db/06_audit_report.sql` for the required column aliases and skeletons).
  A blank query simply hides that section.

When a batch is opened, the batch report gains **Alarms**, **Process Trends** and **Audit
Trail** sections scoped to that batch's `[StartTime, EndTime]` window. Each auxiliary source
is best-effort: a missing table, an unreachable audit DB, or a blank query leaves the section
empty and the batch report still renders.

Every preview / print / export is written to the tamper-evident `AuditHistory` chain.
Printing and exporting require a **21 CFR Part 11 electronic signature** when
`RequireSignOff` is enabled.

---

## Where reports come from

Two rendering paths are available:

1. **Built-in document** (`BatchReportDocument`) — a validated, code-defined A4 layout with
   a letterhead, batch-information grid, process-phase table, process-parameter table (with
   out-of-limits highlighting and repeating column headers), summary fallback, an approvals
   block and a controlled-document footer. Reads both the always-present service tables
   (`BatchHistory` / `BatchSummary`) and, when the provider is SQL Server, the rich external
   legacy tables (`Batch_Data_Prod` / `_CIP` / `_SIP` / `_Drain`) — degrading gracefully
   when those are absent.

2. **`.repx` override** — if `Templates/{RecipeType}.repx` exists, it is loaded and bound to
   the same `BatchReportModel`, so designers can iterate on the layout without a code change.

A third path (`ReportFactory.CreateFromTemplate`) bridges the platform's **database-driven
Custom Report Designer**: `IReportTemplateService.RenderAsync` resolves a template against a
live batch and the result is emitted as a DevExpress document.

---

## Build

Built and tested against **Visual Studio 2022** (17.8 or later) with the **.NET 8 SDK** and
**DevExpress 22.2.3**. Open `Maximus.DataService.sln` in VS 2022 and build, or use the CLI below.
(The `net7.0-windows` fallback noted in step 2 requires a VS 2022 that has the .NET 7 SDK.)

### 1. DevExpress NuGet feed

This project references **DevExpress 22.2** packages, which come from your licensed
DevExpress feed (they are **not** on nuget.org). Add the feed once per machine:

```bash
dotnet nuget add source https://nuget.devexpress.com/YOUR-FEED-KEY/api -n DevExpress
```

(Or install via the DevExpress "NuGet Feed" tool / Visual Studio package source settings.)
The pinned version is `22.2.3` (both `DevExpress.Win` and `DevExpress.Win.Reporting`
must be the **same** 22.2.x build). If you have a different 22.2 patch licensed, change
the two `<PackageReference>` versions in `Maximus.Reporting.Desktop.csproj` to match.

### 2. Target framework note

The project targets **`net8.0-windows`**. DevExpress 22.2 ships `net6.0-windows` assemblies,
which are binary-compatible with .NET 8, so this normally restores and builds cleanly. If
your specific 22.2 build refuses to restore against .NET 8, change the single line in
`Maximus.Reporting.Desktop.csproj`:

```xml
<TargetFramework>net8.0-windows</TargetFramework>
<!-- fallback: <TargetFramework>net7.0-windows</TargetFramework> -->
```

### 3. Build & run

```bash
dotnet build Maximus.DataService.sln -c Debug
dotnet run --project src/Maximus.Reporting.Desktop
```

(The app is Windows-only — it uses WinForms and the DevExpress WinForms/Reporting stack.)

---

## Configure

Edit `appsettings.json`. The `Ccs:Database` section is the **same shape** the Worker uses,
so point it at the same database:

```json
{
  "Ccs": {
    "Database": {
      "Provider": "SqlServer",
      "ConnectionString": "Server=...;Database=CCS;Trusted_Connection=True;TrustServerCertificate=True;"
    },
    "Reporting": {
      "CompanyName": "Granules India Ltd.",
      "SiteName": "Fitzpatrick CCS720 Chilsonator — CCS Line",
      "TemplateDirectory": "Templates",
      "ExportDirectory": "Reports",
      "PageSize": "A4",
      "RequireSignOff": true,
      "DraftWatermarkUntilApproved": true
    }
  }
}
```

`Provider` supports `SqlServer | PostgreSql | Sqlite | MySql`. The rich external batch tables
exist only on SQL Server; on other providers the report renders from the service tables.

---

## Template overrides (`.repx`)

1. Select a batch (or set the recipe filter) and click **Design Template**.
2. Edit the layout in the End-User Designer. Bind fields to the `BatchReportModel` members
   (e.g. `BatchId`, `RecipeName`, `Parameters`, `Phases`, `Summaries`).
3. On close, confirm the save prompt — the layout is written to
   `Templates/{RecipeType}.repx` and used automatically for every subsequent report of that
   recipe type. Delete the file to revert to the built-in layout.

---

## 21 CFR Part 11 notes

- **Audit trail** — every report action is recorded via the platform `IAuditService` into the
  SHA-256 hash-chained `AuditHistory` table. **Verify Audit Chain** re-computes the chain and
  flags any break. This app never writes a separate, divergent audit log.
- **Electronic signatures** — printing and exporting open a sign-off dialog capturing the
  signer's declared identity, the **meaning** of the signature (Reviewed / Approved / Printed
  / Exported) and a **reason**. The signature manifest (identity + meaning + reason +
  timestamp) is stored on the audit record.
- **Identity binding (integration point)** — this codebase has no user/credential store, so
  the sign-off password is an **attestation gesture only**: it is never stored or transmitted,
  and the identity is not verified. Before validated use, wire `SignOffForm.OnSign` to your
  directory (AD) or the platform user table so the signature is bound to an authenticated
  identity. The password is deliberately excluded from the audit record.
- **Archival export** — PDF export uses **PDF/A-2b** for long-term record integrity.
- **DRAFT watermark** — reports for batches without an approval are watermarked `DRAFT` until
  approved (`DraftWatermarkUntilApproved`).

> These features provide the technical controls; procedural controls, IQ/OQ/PQ and computer
> system validation remain the responsibility of the deploying organization.

---

## Project layout

```
Maximus.Reporting.Desktop/
├─ Program.cs                     # entry point: config, DI, skin, run
├─ appsettings.json               # Ccs:Database + Ccs:Reporting
├─ app.manifest                   # per-monitor-v2 DPI, Win10/11
├─ Composition/                   # AddCcsReporting DI wiring over the platform
├─ Configuration/                 # ReportingOptions (Ccs:Reporting)
├─ Data/                          # batch reader, models, external-table projection
├─ Reports/                       # theme, builder kit, BatchReportDocument, factory, template bridge
├─ Services/                      # e-signature, audit logger, PDF/XLSX export
└─ UI/                            # MainForm (ribbon shell), SignOffForm (Part 11 dialog)
```

*Velox Automation — Maximus Data Service platform.*
