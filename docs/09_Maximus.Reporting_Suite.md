# 09 · Reporting Suite Developer Guide (`Maximus.Reporting.BlenderWinCC`, `WinCC`, `Desktop`)

- **Projects:**
  - `src\Maximus.Reporting.BlenderWinCC\Maximus.Reporting.BlenderWinCC.csproj` (`.NET Framework 4.8`, Class Library -> WinCC `.NET Control`)
  - `src\Maximus.Reporting.WinCC\Maximus.Reporting.WinCC.csproj` (`.NET Framework 4.8`, Class Library -> WinCC `.NET Control`)
  - `src\Maximus.Reporting.Desktop\Maximus.Reporting.Desktop.csproj` (`net8.0-windows`, WinForms standalone executable)

---

## Architecture (`Maximus.Reporting.BlenderWinCC` & `Maximus.Reporting.WinCC`)

Both WinCC controls are **self-contained `.NET Framework 4.8` COM-visible WinForms UserControls** (`CcsReportControl.cs`) designed to drop directly into Siemens WinCC Graphics Designer (`Insert -> Object -> .NET Controls`). They use **zero `.NET 8` / EF Core dependencies** — all database queries execute over built-in `System.Data.SqlClient`.

### Module Layout (`Maximus.Reporting.BlenderWinCC\`)

| Folder | Key Files | Purpose |
| :--- | :--- | :--- |
| Root | `CcsReportControl.cs`, `Polyfills.cs` | Hosted WinCC UI (`Batch Reports`, `Alarms`, `Audit`), toolbar, DevExpress `DocumentViewer`, status bar diagnostics (`LastError`), sign-off trigger. |
| `Configuration\` | `WinCcConfig.cs`, `IniFile.cs`, `ReportOptions.cs`, `AlarmDatabaseOptions.cs`, `AuditDatabaseOptions.cs`, `BatchDataOptions.cs`, `ReportingOptions.cs` | INI loader (priority: `%CCS_REPORTING_INI%` -> `%PROGRAMDATA%\Velox\Maximus.Reporting\*.ini` -> DLL folder -> CWD), `[ReportHeader]` visibility flags, `[Security]`. |
| `Data\` | `BatchReportReader.cs`, `AlarmReader.cs`, `AuditTrailReader.cs`, `ReportModels.cs`, `BatchReportDataSet.cs`, `BatchReportDataSetBuilder.cs`, `SqlHelper.cs` | Reads `Batch_Summary` (DB-first `ProductCode`, `PrintIntervalMin`, `NoOfStages`), `Blender_Stages`, `DataLog_Blender`, rotating WinCC alarms, and audit trail rows. |
| `Reports\` | `BatchReportDocument.cs`, `AlarmReportDocument.cs`, `AuditReportDocument.cs`, `DynamicReportDocument.cs`, `ReportFactory.cs`, `ReportBuilderKit.cs`, `ReportTheme.cs`, `ReportLogo.cs` | DevExpress `22.2.3` `XtraReport` generators supporting `Aurobindo`, `ProductionReport`, `IbcBlender`, and `CcsStandard` formats, plus 21 CFR Part 11 watermark & sign-off blocks. |
| `UI\` | `IniConfigEditorForm.cs`, `SignOffForm.cs`, `BatchBandSelectorForm.cs`, `AlarmRangeForm.cs`, `AuditRangeForm.cs`, `PasswordPromptForm.cs`, `WinCcArchiveDataPreviewForm.cs`, `WinCcArchiveTagSelectorForm.cs` | In-runtime configuration dialog (`DesignerPassword = Velox@123`), date/band selectors, and 21 CFR Part 11 sign-off workflow. |
| `Security\` / `Services\` | `WinCcUserContext.cs`, `WinCcReportServices.cs` | Captures logged-in WinCC operator username and wires data readers/exporters. |

---

## Rotating WinCC Alarm Archive Reader (`AlarmReader.cs`)

WinCC stores historical alarms across time-sliced databases (`*_ALG_yyyyMMddHHmm_yyyyMMddHHmm`). `AlarmReader` MUST:
1. Connect to `Database=master` (configured in `[Alarm] ConnectionString`).
2. Query `sys.databases` for `ONLINE` databases matching `[Alarm] DatabasePattern` (e.g. `SCADA_SERVER_HMI#SSWV_ALG_%`).
3. Convert local `fromLocal` / `toLocal` bounds using `UtcOffsetMinutes` (`-330` for IST) once: `fromUtc = fromLocal.AddMinutes(offset)`.
4. Find all segments overlapping `[fromUtc, toUtc]` and execute:
   `MsArcLong` `LEFT JOIN AlgRtTextsENU` `LEFT JOIN AlgCSDataENU` inside each segment DB (`InitialCatalog = segment`), merging all rows in chronological order.
5. Bubble any SQL/connection error to `CcsReportControl` status bar rather than silently returning 0 rows.

---

## Critical Rules & Notes

- **COM Registration:** Build `Release` via MSBuild (`msbuild ...\Maximus.Reporting.BlenderWinCC.csproj /p:Configuration=Release /t:Build`) and run `Register-WinCC-Control.bat` **as Administrator** (`RegAsm.exe /codebase /tlb`).
- **Keep `.NET 4.8` pure:** Do not introduce `Microsoft.Data.SqlClient` or Dapper into `Maximus.Reporting.BlenderWinCC` / `Maximus.Reporting.WinCC`.
- **`Maximus.Reporting.Desktop` Build Note:** Targets `net8.0-windows` and references DevExpress `>= 22.2.3`; if NuGet resolves DevExpress `25.1.x`, `PaperKind` assignments require explicit cast to `DXPaperKind` (`Maximus.Reporting.BlenderWinCC` on `.NET 4.8` pins `22.2.3` cleanly).
