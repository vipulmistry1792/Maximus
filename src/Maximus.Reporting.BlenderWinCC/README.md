# Maximus.Reporting.BlenderWinCC — v2 (WinCC-embedded CCS reporter)

WinCC-embeddable .NET Framework 4.8 UserControl that mirrors the **Maximus.Reporting.Desktop**
application shell one-for-one: the same DevExpress Ribbon, the same three pages,
the same batch/alarm workspaces, the same DevExpress `BatchReportDocument` /
`AlarmReportDocument` / `AuditReportDocument` layouts. Operators trained on the
Desktop tool need no retraining when they use this inside WinCC.

## Layout

```
┌──────────────────────────────────────────────────────────────────────┐
│  Ribbon: [Batch Reports]  [Alarms]  [Audit]                          │
├──────────────────────────────────────────────────────────────────────┤
│  Tabs:   [ Batches ]  [ Alarms ]                                     │
│                                                                      │
│  Batches tab:                                                        │
│  ┌──────────────────────────────────────────────────────────────┐    │
│  │ Recipe [All ▾]  From [__]  To [__]  Batch ID [_____] [Search]│    │
│  ├──────────────────────────────────────────────────────────────┤    │
│  │  Id | Batch Number | Batch ID | Recipe | Product |  … grid  │    │
│  └──────────────────────────────────────────────────────────────┘    │
│                                                                      │
│  Alarms tab: full alarm grid populated by the Alarms ribbon page.    │
├──────────────────────────────────────────────────────────────────────┤
│  Status bar                                                          │
└──────────────────────────────────────────────────────────────────────┘
```

## Ribbon pages (identical to Desktop)

**Batch Reports**
- *Data* — Refresh · Clear
- *Report* — Preview · Print · Export PDF
- *Compliance* — Checked By · Approved By  (enabled by selected batch's
  Checked_By / Approved_By state, separation-of-duties enforced)

**Alarms**
- *Scope* — Selected Batch · Date Range…
- *View* — Refresh · Clear
- *Alarm Report* — Preview · Export PDF

**Audit**
- *Audit Report* — Preview · Print · Export PDF

Preview uses DevExpress `ShowRibbonPreviewDialog()` (modal, same as Desktop).
Print uses `PrintDialog()`. Export goes through the Windows Save-File dialog.

## Configuration — INI, not WinCC properties

Everything is read from `Maximus.Reporting.BlenderWinCC.ini`. Nothing on the WinCC
property page. Search order:

1. `%CCS_REPORTING_INI%`
2. `%PROGRAMDATA%\Velox\Maximus.Reporting\Maximus.Reporting.BlenderWinCC.ini`   (recommended)
3. Next to `Maximus.Reporting.BlenderWinCC.dll`
4. WinCC picture folder / current working directory

Sections: `[CCS]`, `[Audit]`, `[Alarm]`, `[Report]`, optional `[Queries]` for
SQL overrides without rebuild. See `Maximus.Reporting.BlenderWinCC.ini.sample`.

## Where the SQL lives

Every query is **hardcoded** in the DLL (verbatim from Desktop's
`appsettings.json`) so a fresh install works out of the box. Any query can be
**overridden from the INI** via `[Queries]` keys — the DLL uses the override
when present, otherwise the baked default. No rebuild. Trailing `\` continues
onto the next line so multi-line SQL stays readable.

## Deployment

1. Build Release.
2. Copy `bin\Release\Maximus.Reporting.BlenderWinCC.dll` + DevExpress 22.2 assemblies +
   `Microsoft.Data.SqlClient.dll` + `Dapper.dll` to the WinCC machine
   (e.g. `C:\Program Files\Velox\Maximus.Reporting.BlenderWinCC\`).
3. Copy `Maximus.Reporting.BlenderWinCC.ini.sample` to
   `%PROGRAMDATA%\Velox\Maximus.Reporting\Maximus.Reporting.BlenderWinCC.ini` and edit.
4. Right-click `Register-WinCC-Control.bat` → **Run as administrator**.
5. WinCC Graphics Designer → **Insert → Object → .NET Controls →
   `CcsReportControl`**. That's it.

## Runtime prerequisites

- .NET Framework 4.8 (required by WinCC Classic V7.5+).
- DevExpress 22.2 assemblies (`DevExpress.Win`, `DevExpress.Win.Reporting`,
  `DevExpress.Reporting.Core`) beside the DLL.
- **No** `Microsoft.Data.SqlClient` / `Dapper` / `System.Runtime.CompilerServices.Unsafe`
  / SNI natives required. SQL access uses `System.Data.SqlClient` which is
  built into .NET Framework 4.8 (`System.Data.dll`). This matters because
  WinCC loads the assembly in-process and does NOT apply the DLL's binding
  redirects — anything from the "modern BCL" NuGet chain fails at load time
  with `FileLoadException: System.Runtime.CompilerServices.Unsafe`.

## Project Structure

```
Maximus.Reporting.BlenderWinCC/
├── Configuration/               # Options classes, INI reader/writer, WinCC archive options
│   ├── AlarmDatabaseOptions.cs
│   ├── AuditDatabaseOptions.cs
│   ├── BatchDataOptions.cs
│   ├── IniFile.cs
│   ├── ReportOptions.cs
│   ├── ReportingOptions.cs
│   └── WinCcConfig.cs
├── Data/                        # SQL data readers, ADO.NET DataSets, and report entities
│   ├── AlarmReader.cs
│   ├── AuditTrailReader.cs
│   ├── BatchReportDataSet.cs
│   ├── BatchReportDataSetBuilder.cs
│   ├── BatchReportReader.cs
│   ├── DynamicReportModels.cs
│   ├── ExternalBatchProjection.cs
│   ├── IAlarmReader.cs
│   ├── IAuditTrailReader.cs
│   ├── IBatchReportReader.cs
│   ├── ReportModels.cs
│   └── SqlHelper.cs
├── Reports/                     # DevExpress XtraReports document generators & themes
│   ├── AlarmReportDocument.cs
│   ├── AuditReportDocument.cs
│   ├── BatchReportDocument.cs
│   ├── DynamicReportDocument.cs
│   ├── ReportBuilderKit.cs
│   ├── ReportFactory.cs
│   ├── ReportLogo.cs
│   └── ReportTheme.cs
├── Security/                    # 21 CFR Part 11 electronic signatures & WinCC user context
│   └── WinCcUserContext.cs
├── Services/                    # Report service abstractions
│   └── WinCcReportServices.cs
├── UI/                          # Interactive WinForms dialogs & INI editor
│   ├── AlarmRangeForm.cs
│   ├── AuditRangeForm.cs
│   ├── BatchBandSelectorForm.cs
│   ├── IniConfigEditorForm.cs
│   ├── PasswordPromptForm.cs
│   ├── SignOffForm.cs
│   ├── WinCcArchiveDataPreviewForm.cs
│   └── WinCcArchiveTagSelectorForm.cs
├── CcsReportControl.cs          # WinCC ActiveX/COM UserControl entry point
├── Polyfills.cs
├── Maximus.Reporting.BlenderWinCC.ini
├── Maximus.Reporting.BlenderWinCC.ini.sample
└── Register-WinCC-Control.bat
```
