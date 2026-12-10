using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using static Maximus.Reporting.BlenderWinCC.Configuration.ReportingOptions;

namespace Maximus.Reporting.BlenderWinCC.Configuration
{
    /// <summary>
    /// Minimal INI reader — plain text, section headers in <c>[Brackets]</c>,
    /// <c>key = value</c> lines, <c>;</c> or <c>#</c> comments. No external dependency,
    /// no COM (avoids the fragility of kernel32 <c>GetPrivateProfileString</c> in a
    /// WinCC-hosted assembly). Values are kept as strings; callers convert.
    /// </summary>
    public sealed class IniFile
    {
        private readonly Dictionary<string, Dictionary<string, string>> _sections =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public string Path { get; }

        public IniFile(string path)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
            if (!File.Exists(path)) return;

            var current = Ensure(string.Empty);
            var lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                var raw = lines[i];
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line[0] == ';' || line[0] == '#') continue;

                if (line[0] == '[' && line.EndsWith("]"))
                {
                    var name = line.Substring(1, line.Length - 2).Trim();
                    current = Ensure(name);
                    continue;
                }

                var eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim();
                var val = line.Substring(eq + 1).Trim();

                // Multi-line: trailing '\' continues onto the next physical line.
                // Useful for readable SQL overrides in [Queries].
                while (val.EndsWith("\\") && i + 1 < lines.Length)
                {
                    val = val.Substring(0, val.Length - 1).TrimEnd();
                    val += " " + lines[++i].Trim();
                }

                // Strip surrounding quotes so connection strings with '=' inside
                // can be wrapped for clarity.
                if (val.Length >= 2 &&
                    ((val[0] == '"' && val[val.Length - 1] == '"') ||
                     (val[0] == '\'' && val[val.Length - 1] == '\'')))
                    val = val.Substring(1, val.Length - 2);

                current[key] = val;
            }
        }

        private Dictionary<string, string> Ensure(string section)
        {
            if (!_sections.TryGetValue(section, out var s))
            {
                s = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _sections[section] = s;
            }
            return s;
        }

        public string? Get(string section, string key)
        {
            if (_sections.TryGetValue(section, out var s) &&
                s.TryGetValue(key, out var v))
                return v;
            return null;
        }

        public string GetOrDefault(string section, string key, string fallback) =>
            Get(section, key) ?? fallback;

        public string Get(string section, string key, string fallback) =>
            Get(section, key) ?? fallback;

        public decimal GetDecimal(string section, string key, decimal fallback) =>
            decimal.TryParse(Get(section, key), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : fallback;

        public int GetInt(string section, string key, int fallback) =>
            int.TryParse(Get(section, key), out var n) ? n : fallback;

        public float GetFloat(string section, string key, float fallback) =>
            float.TryParse(Get(section, key), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : fallback;

        public bool GetBool(string section, string key, bool fallback)
        {
            var v = Get(section, key);
            if (v == null) return fallback;
            v = v.Trim().ToLowerInvariant();
            if (v == "true" || v == "yes" || v == "1" || v == "on") return true;
            if (v == "false" || v == "no" || v == "0" || v == "off") return false;
            return fallback;
        }

        /// <summary>
        /// Standard search order for the INI, in this precedence:
        /// <list type="number">
        /// <item>Environment variable <c>CCS_REPORTING_INI</c> (absolute path).</item>
        /// <item><c>%PROGRAMDATA%\Velox\Maximus.Reporting\Maximus.Reporting.BlenderWinCC.ini</c>.</item>
        /// <item>Next to the DLL: <c>&lt;dll folder&gt;\Maximus.Reporting.BlenderWinCC.ini</c>.</item>
        /// <item>WinCC picture folder: <c>&lt;current dir&gt;\Maximus.Reporting.BlenderWinCC.ini</c>.</item>
        /// </list>
        /// Returns the first path that exists, or the ProgramData path (so an
        /// error message can say where the file should live) when none are found.
        /// </summary>

        /// <summary>
        /// Returns all key-value pairs in <paramref name="section"/>, or <c>null</c> when
        /// the section is absent. Used for open-ended sections like <c>[TagDescriptions]</c>
        /// where the key names are not known at compile time.
        /// </summary>
        public IReadOnlyDictionary<string, string>? GetSection(string section) =>
            _sections.TryGetValue(section, out var s)
                ? s
                : (IReadOnlyDictionary<string, string>?)null;

        public static string ResolveDefaultPath()
        {
            var env = Environment.GetEnvironmentVariable("CCS_REPORTING_INI");
            if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return env;

            var programData = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Velox", "Maximus.Reporting", "Maximus.Reporting.BlenderWinCC.ini");
            if (File.Exists(programData)) return programData;

            var dllFolder = System.IO.Path.GetDirectoryName(
                typeof(IniFile).Assembly.Location) ?? AppDomain.CurrentDomain.BaseDirectory;
            var beside = System.IO.Path.Combine(dllFolder, "Maximus.Reporting.BlenderWinCC.ini");
            if (File.Exists(beside)) return beside;

            var beside2 = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "Maximus.Reporting.BlenderWinCC.ini");
            if (File.Exists(beside2)) return beside2;

            // Not found — return the canonical location for the error message.
            return programData;
        }
    }

    /// <summary>
    /// Loads a <see cref="WinCcConfig"/> from an INI file. See
    /// <c>Maximus.Reporting.BlenderWinCC.ini.sample</c> for the expected sections and keys.
    /// </summary>
    public static class WinCcConfigLoader
    {
        public static WinCcConfig Load(string? path = null)
        {
            var iniPath = path ?? IniFile.ResolveDefaultPath();
            if (!File.Exists(iniPath))
                throw new FileNotFoundException(
                    "Reporting configuration INI not found. Expected at: " + iniPath +
                    ". Copy Maximus.Reporting.BlenderWinCC.ini.sample there and edit connection strings.",
                    iniPath);

            var ini = new IniFile(iniPath);
            var cfg = new WinCcConfig();

            // ---- [CCS] ---------------------------------------------------------
            cfg.Batch.Provider = ini.GetOrDefault("CCS", "Provider", cfg.Batch.Provider);
            cfg.Batch.Machine = ini.GetOrDefault("CCS", "Machine", cfg.Batch.Machine);
            cfg.Batch.ConnectionString = ResolveSecret(ini.GetOrDefault("CCS", "ConnectionString", string.Empty));
            cfg.Batch.CommandTimeoutSeconds = ini.GetInt("CCS", "CommandTimeoutSeconds", 60);
            cfg.Batch.AlarmOffsetMinutes = ini.GetInt("CCS", "AlarmOffsetMinutes", -330);
            cfg.Batch.TrendOffsetMinutes = ini.GetInt("CCS", "TrendOffsetMinutes", -330);
            cfg.Batch.MaxRecipeParameterId = ini.GetInt("CCS", "MaxRecipeParameterId", 100);
            cfg.Batch.MaxTrendRows = ini.GetInt("CCS", "MaxTrendRows", 5000);
            cfg.Batch.MaxTrendSeries = ini.GetInt("CCS", "MaxTrendSeries", 12);

            var trendTags = ini.Get("CCS", "TrendTagOrder");
            if (!string.IsNullOrWhiteSpace(trendTags))
            {
                cfg.Batch.TrendTagOrder.Clear();
                foreach (var tag in trendTags!.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                    cfg.Batch.TrendTagOrder.Add(tag.Trim());
            }

            // ---- [Audit] -------------------------------------------------------
            cfg.Audit.Provider = ini.GetOrDefault("Audit", "Provider", cfg.Audit.Provider);
            cfg.Audit.Enabled = ini.GetBool("Audit", "Enabled", true);
            cfg.Audit.ConnectionString = ResolveSecret(ini.GetOrDefault("Audit", "ConnectionString", string.Empty));
            if (string.IsNullOrWhiteSpace(cfg.Audit.ConnectionString) && !string.IsNullOrWhiteSpace(cfg.Batch.ConnectionString))
            {
                cfg.Audit.ConnectionString = cfg.Batch.ConnectionString;
            }
            cfg.Audit.UtcOffsetMinutes = ini.GetInt("Audit", "UtcOffsetMinutes", -330);

            // ---- [Alarm] -------------------------------------------------------
            cfg.Alarm.Provider = ini.GetOrDefault("Alarm", "Provider", cfg.Alarm.Provider);
            cfg.Alarm.AlarmTable = ini.GetOrDefault("Alarm", "AlarmTable", cfg.Alarm.AlarmTable);
            cfg.Alarm.Enabled = ini.GetBool("Alarm", "Enabled", true);
            cfg.Alarm.ConnectionString = ResolveSecret(ini.GetOrDefault("Alarm", "ConnectionString", string.Empty));
            if (string.IsNullOrWhiteSpace(cfg.Alarm.ConnectionString) && !string.IsNullOrWhiteSpace(cfg.Batch.ConnectionString))
            {
                try
                {
                    var builder = new System.Data.SqlClient.SqlConnectionStringBuilder(cfg.Batch.ConnectionString.Trim())
                    {
                        InitialCatalog = "master"
                    };
                    cfg.Alarm.ConnectionString = builder.ConnectionString;
                }
                catch
                {
                    cfg.Alarm.ConnectionString = cfg.Batch.ConnectionString;
                }
            }
            cfg.Alarm.DatabasePattern = ini.GetOrDefault("Alarm", "DatabasePattern", "%_ALG_%");
            cfg.Alarm.UtcOffsetMinutes = ini.GetInt("Alarm", "UtcOffsetMinutes", -330);

            // ---- [Report] ------------------------------------------------------
            cfg.Report.MachineModel = ini.GetOrDefault("Report", "Machine", cfg.Report.MachineModel);
            cfg.Report.SiteName = ini.GetOrDefault("Report", "SiteName", cfg.Report.SiteName);
            cfg.Report.SerialNumber = ini.GetOrDefault("Report", "SerialNumber", cfg.Report.SerialNumber);
            cfg.Report.EquipmentId = (ini.Get("Report", "EquipmentId")
                ?? ini.Get("Report", "Equipment_Id")
                ?? cfg.Report.EquipmentId).Trim();
            cfg.Report.LogoPath = ini.Get("Report", "LogoPath");
            cfg.Report.CustomerLogoPath = ini.Get("Report", "CustomerLogoPath") ?? ini.Get("Report", "SecondaryLogoPath");
            cfg.Report.PageHeaderModelCaption = ini.GetOrDefault("Report", "ModelCaption", "Machine Model");
            var leftLogo = ini.Get("Report", "LeftLogoPath");
            var rightLogo = ini.Get("Report", "RightLogoPath");
            if (leftLogo != null) cfg.Report.LeftLogoPath = leftLogo;
            if (rightLogo != null) cfg.Report.RightLogoPath = rightLogo;

            // Identity / branding
            cfg.Report.CompanyName = ini.GetOrDefault("Report", "CompanyName", cfg.Report.CompanyName);
            cfg.Report.SystemName = ini.GetOrDefault("Report", "SystemName", cfg.Report.SystemName);
            cfg.Report.EquipmentName = (ini.Get("Report", "EquipmentName")
                ?? ini.Get("Report", "Equipment")
                ?? cfg.Report.EquipmentName).Trim();
            cfg.Report.FooterText = ini.GetOrDefault("Report", "FooterText", cfg.Report.FooterText);
            cfg.Report.BlenderReportFormat = ini.GetOrDefault("Report", "BlenderReportFormat",
                ini.GetOrDefault("Report", "ReportFormat", cfg.Report.BlenderReportFormat));
            cfg.Report.ReportTitle = ini.GetOrDefault("Report", "ReportTitle", cfg.Report.ReportTitle);
            cfg.Report.ProductCode = ini.GetOrDefault("Report", "ProductCode", cfg.Report.ProductCode);
            cfg.Report.PrintIntervalMin = ini.GetOrDefault("Report", "PrintIntervalMin", cfg.Report.PrintIntervalMin);

            // Units strip
            cfg.Report.TemperatureUnits = ini.GetOrDefault("Report", "TemperatureUnits", cfg.Report.TemperatureUnits);
            cfg.Report.PressureUnits = ini.GetOrDefault("Report", "PressureUnits", cfg.Report.PressureUnits);
            cfg.Report.FlowUnits = ini.GetOrDefault("Report", "FlowUnits", cfg.Report.FlowUnits);
            cfg.Report.DurationUnits = ini.GetOrDefault("Report", "DurationUnits", cfg.Report.DurationUnits);
            cfg.Report.SpeedUnits = ini.GetOrDefault("Report", "SpeedUnits", cfg.Report.SpeedUnits);
            cfg.Report.CurrentUnits = ini.GetOrDefault("Report", "CurrentUnits", cfg.Report.CurrentUnits);
            cfg.Report.ForceUnits = ini.GetOrDefault("Report", "ForceUnits", cfg.Report.ForceUnits);
            cfg.Report.GapUnits = ini.GetOrDefault("Report", "GapUnits", cfg.Report.GapUnits);

            // Formatting
            cfg.Report.DateFormat = ini.GetOrDefault("Report", "DateFormat", cfg.Report.DateFormat);
            cfg.Report.TimeFormat = ini.GetOrDefault("Report", "TimeFormat", cfg.Report.TimeFormat);
            cfg.Report.DateTimeFormat = ini.GetOrDefault("Report", "DateTimeFormat", cfg.Report.DateTimeFormat);
            cfg.Report.NumberFormat = ini.GetOrDefault("Report", "NumberFormat", cfg.Report.NumberFormat);

            // Behaviour flags
            cfg.Report.PrintCoverPage = ini.GetBool("Report", "PrintCoverPage", cfg.Report.PrintCoverPage);
            cfg.Report.ShowEmptySections = ini.GetBool("Report", "ShowEmptySections", cfg.Report.ShowEmptySections);
            cfg.Report.ShowLogoInPageHeader = ini.GetBool("Report", "ShowLogoInPageHeader", cfg.Report.ShowLogoInPageHeader);
            cfg.Report.ShowBatchSize = ini.GetBool("Report", "ShowBatchSize", cfg.Report.ShowBatchSize);
            cfg.Report.ShowLotNo = ini.GetBool("Report", "ShowLotNo", cfg.Report.ShowLotNo);
            cfg.Report.ShowTrendCharts = ini.GetBool("Report", "ShowTrendCharts", cfg.Report.ShowTrendCharts);
            cfg.Report.PageBreakBeforeAlarms = ini.GetBool("Report", "PageBreakBeforeAlarms", cfg.Report.PageBreakBeforeAlarms);
            cfg.Report.PageBreakBeforeAudit = ini.GetBool("Report", "PageBreakBeforeAudit", cfg.Report.PageBreakBeforeAudit);
            cfg.Report.PageBreakBeforeSetpoints = ini.GetBool("Report", "PageBreakBeforeSetpoints", cfg.Report.PageBreakBeforeSetpoints);
            cfg.Report.RequireSignOff = ini.GetBool("Report", "RequireSignOff", cfg.Report.RequireSignOff);
            cfg.Report.DraftWatermarkUntilApproved = ini.GetBool("Report", "DraftWatermarkUntilApproved", cfg.Report.DraftWatermarkUntilApproved);

            cfg.Report.LogoHeaderHeight = ini.GetInt("Report", "LogoHeaderHeight", (int)cfg.Report.LogoHeaderHeight);
            cfg.Report.LogoHeaderWidth = ini.GetInt("Report", "LogoHeaderWidth", (int)cfg.Report.LogoHeaderWidth);
            cfg.Report.LogoCoverHeight = ini.GetInt("Report", "LogoCoverHeight", (int)cfg.Report.LogoCoverHeight);
            cfg.Report.LogoCoverWidth = ini.GetInt("Report", "LogoCoverWidth", (int)cfg.Report.LogoCoverWidth);
            cfg.Report.TrendChartHeight = ini.GetInt("Report", "TrendChartHeight", (int)cfg.Report.TrendChartHeight);
            cfg.Report.SetpointColumnsPerRow = ini.GetInt("Report", "SetpointColumnsPerRow", cfg.Report.SetpointColumnsPerRow);

            cfg.Report.NoDataText = ini.GetOrDefault("Report", "NoDataText", cfg.Report.NoDataText);
            cfg.Report.PageSize = ini.GetOrDefault("Report", "PageSize", cfg.Report.PageSize);
            cfg.Report.Skin = ini.GetOrDefault("Report", "Skin", cfg.Report.Skin);
            cfg.Report.TemplateDirectory = ini.GetOrDefault("Report", "TemplateDirectory", cfg.Report.TemplateDirectory);
            cfg.Report.ExportDirectory = ini.GetOrDefault("Report", "ExportDirectory", cfg.Report.ExportDirectory);
            cfg.Report.DataSetDirectory = ini.GetOrDefault("Report", "DataSetDirectory", cfg.Report.DataSetDirectory);
            cfg.Report.ExportDataSetOnGenerate = ini.GetBool("Report", "ExportDataSetOnGenerate", cfg.Report.ExportDataSetOnGenerate);
            cfg.Report.PageBreakBeforeDataLog = ini.GetBool("Report", "PageBreakBeforeDataLog", cfg.Report.PageBreakBeforeDataLog);
            cfg.Report.PageBreakBeforeReasonForChange = ini.GetBool("Report", "PageBreakBeforeReasonForChange", cfg.Report.PageBreakBeforeReasonForChange);
            cfg.Report.EnableDynamicReporting = ini.GetBool("Report", "EnableDynamicReporting", cfg.Report.EnableDynamicReporting);

            // ---- [ReportHeader] — metadata field visibility across all reports -
            var rh = cfg.Report.HeaderColumns;
            rh.ShowEquipmentName = ini.GetBool("ReportHeader", "ShowEquipmentName", rh.ShowEquipmentName);
            rh.ShowEquipmentId = ini.GetBool("ReportHeader", "ShowEquipmentId", rh.ShowEquipmentId);
            rh.ShowMachineModel = ini.GetBool("ReportHeader", "ShowMachineModel", rh.ShowMachineModel);
            rh.ShowSerialNumber = ini.GetBool("ReportHeader", "ShowSerialNumber", rh.ShowSerialNumber);
            rh.ShowSystemName = ini.GetBool("ReportHeader", "ShowSystemName", rh.ShowSystemName);
            rh.ShowRecipeName = ini.GetBool("ReportHeader", "ShowRecipeName", rh.ShowRecipeName);
            rh.ShowProductName = ini.GetBool("ReportHeader", "ShowProductName", rh.ShowProductName);
            rh.ShowProductCode = ini.GetBool("ReportHeader", "ShowProductCode", rh.ShowProductCode);
            rh.ShowBatchNumber = ini.GetBool("ReportHeader", "ShowBatchNumber", rh.ShowBatchNumber);
            rh.ShowStartTime = ini.GetBool("ReportHeader", "ShowStartTime", rh.ShowStartTime);
            rh.ShowEndTime = ini.GetBool("ReportHeader", "ShowEndTime", rh.ShowEndTime);
            rh.ShowStartUser = ini.GetBool("ReportHeader", "ShowStartUser", rh.ShowStartUser);
            rh.ShowEndUser = ini.GetBool("ReportHeader", "ShowEndUser", rh.ShowEndUser);
            rh.ShowDuration = ini.GetBool("ReportHeader", "ShowDuration", rh.ShowDuration);
            rh.ShowPrintInterval = ini.GetBool("ReportHeader", "ShowPrintInterval", rh.ShowPrintInterval);
            rh.ShowNoOfStages = ini.GetBool("ReportHeader", "ShowNoOfStages", rh.ShowNoOfStages);
            rh.ShowPrintedBy = ini.GetBool("ReportHeader", "ShowPrintedBy", rh.ShowPrintedBy);
            // Allow [ReportHeader] ShowBatchSize / ShowLotNo to override [Report] if explicitly set in INI
            cfg.Report.ShowBatchSize = ini.GetBool("ReportHeader", "ShowBatchSize", cfg.Report.ShowBatchSize);
            cfg.Report.ShowLotNo = ini.GetBool("ReportHeader", "ShowLotNo", cfg.Report.ShowLotNo);

            // ---- [DataLog] -----------------------------------------------------
            var dl = cfg.Report.DataLogColumns;
            var nf = cfg.Report.DataLogNumberFormats;

            dl.Date =
                ini.GetBool("DataLog", "ShowDate", dl.Date);

            dl.Time =
                ini.GetBool("DataLog", "ShowTime", dl.Time);

            dl.HFSAmp =
                ini.GetBool("DataLog", "ShowHFSAmp", dl.HFSAmp);

            dl.HFSRpm =
                ini.GetBool("DataLog", "ShowHFSRpm", dl.HFSRpm);

            dl.VFSAmp =
                ini.GetBool("DataLog", "ShowVFSAmp", dl.VFSAmp);

            dl.VFSRpm =
                ini.GetBool("DataLog", "ShowVFSRpm", dl.VFSRpm);

            dl.IFSAmp =
                ini.GetBool("DataLog", "ShowIFSAmp", dl.IFSAmp);

            dl.IFSRpm =
                ini.GetBool("DataLog", "ShowIFSRpm", dl.IFSRpm);

            dl.SBAmp =
                ini.GetBool("DataLog", "ShowSBAmp", dl.SBAmp);

            dl.SBRpm =
                ini.GetBool("DataLog", "ShowSBRpm", dl.SBRpm);

            dl.RollsAmp =
                ini.GetBool("DataLog", "ShowRollsAmp", dl.RollsAmp);

            dl.RollsRpm =
                ini.GetBool("DataLog", "ShowRollsRpm", dl.RollsRpm);

            dl.MillAmp =
                ini.GetBool("DataLog", "ShowMillAmp", dl.MillAmp);

            dl.MillRpm =
                ini.GetBool("DataLog", "ShowMillRpm", dl.MillRpm);

            dl.RollForce =
                ini.GetBool("DataLog", "ShowRollForce", dl.RollForce);

            dl.RollGap =
                ini.GetBool("DataLog", "ShowRollGap", dl.RollGap);

            dl.WaterInlet =
                ini.GetBool("DataLog", "ShowWaterInlet", ini.GetBool("DataLog", "ShowWaterInletTemp", ini.GetBool("DataLog", "WaterInlet", dl.WaterInlet)));

            dl.WaterOutlet =
                ini.GetBool("DataLog", "ShowWaterOutlet", ini.GetBool("DataLog", "ShowWaterOutletTemp", ini.GetBool("DataLog", "WaterOutlet", dl.WaterOutlet)));

            dl.VacuumDeaeration =
                ini.GetBool("DataLog", "ShowVacuumDeaeration", ini.GetBool("DataLog", "ShowVacuumDeAeration", ini.GetBool("DataLog", "ShowVacuum", ini.GetBool("DataLog", "VacuumDeaeration", dl.VacuumDeaeration))));

            // Captions
            dl.WaterInletCaption =
                ini.GetOrDefault("DataLog", "WaterInletCaption", dl.WaterInletCaption);

            dl.WaterOutletCaption =
                ini.GetOrDefault("DataLog", "WaterOutletCaption", dl.WaterOutletCaption);

            dl.VacuumDeaerationCaption =
                ini.GetOrDefault("DataLog", "VacuumDeaerationCaption", dl.VacuumDeaerationCaption);

            // Number formats
            nf.Amp =
                ini.GetOrDefault("DataLog", "AmpFormat", nf.Amp);

            nf.Rpm =
                ini.GetOrDefault("DataLog", "RpmFormat", nf.Rpm);

            nf.RollForce =
                ini.GetOrDefault("DataLog", "RollForceFormat", nf.RollForce);

            nf.RollGap =
                ini.GetOrDefault("DataLog", "RollGapFormat", nf.RollGap);

            nf.WaterInlet =
                ini.GetOrDefault("DataLog", "WaterInletFormat", ini.GetOrDefault("DataLog", "WaterInletTempFormat", nf.WaterInlet));

            nf.WaterOutlet =
                ini.GetOrDefault("DataLog", "WaterOutletFormat", ini.GetOrDefault("DataLog", "WaterOutletTempFormat", nf.WaterOutlet));

            nf.VacuumDeaeration =
                ini.GetOrDefault("DataLog", "VacuumDeaerationFormat", ini.GetOrDefault("DataLog", "VacuumFormat", nf.VacuumDeaeration));

            dl.ShowCustomColumns = ini.GetBool("DataLog", "ShowCustomColumns", dl.ShowCustomColumns);

            // Dynamic Custom Columns: Name:Caption:Format:Width:Visible, Name2:Caption2...
            var customColsStr = ini.GetOrDefault("DataLog", "CustomColumns", "");
            dl.CustomColumns.Clear();
            if (!string.IsNullOrWhiteSpace(customColsStr))
            {
                var entries = customColsStr.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var entry in entries)
                {
                    var parts = entry.Trim().Split(':');
                    if (parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0]))
                    {
                        var name = parts[0].Trim();
                        var caption = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : name;
                        var format = parts.Length > 2 && !string.IsNullOrWhiteSpace(parts[2]) ? parts[2].Trim() : "0.0";
                        float width = 1.10f;
                        if (parts.Length > 3 && float.TryParse(parts[3].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var w))
                        {
                            width = w;
                        }
                        bool visible = true;
                        if (parts.Length > 4 && !string.IsNullOrWhiteSpace(parts[4]))
                        {
                            var vStr = parts[4].Trim();
                            if (bool.TryParse(vStr, out var vBool))
                                visible = vBool;
                            else if (vStr == "0" || vStr.Equals("no", StringComparison.OrdinalIgnoreCase) || vStr.Equals("false", StringComparison.OrdinalIgnoreCase))
                                visible = false;
                        }
                        dl.CustomColumns.Add(new ReportingOptions.DataLogCustomColumn
                        {
                            Name = name,
                            Caption = caption,
                            Format = format,
                            Width = width,
                            Visible = visible
                        });
                    }
                }
            }

            // ---- [BatchReport] — band-selector popup flags ---------------------
            var bp = cfg.Report.BatchPopup;
            bp.AskOnPreview = ini.GetBool("BatchReport", "AskPopupPreview", bp.AskOnPreview);
            bp.AskOnPrint = ini.GetBool("BatchReport", "AskPopupPrint", bp.AskOnPrint);
            bp.AskOnExport = ini.GetBool("BatchReport", "AskPopupExport", bp.AskOnExport);

            bp.DefaultCoverPage = ini.GetBool("BatchReport", "DefaultCoverPage", bp.DefaultCoverPage);
            bp.DefaultBatchSummary = ini.GetBool("BatchReport", "DefaultBatchSummary", bp.DefaultBatchSummary);
            bp.DefaultRecipeParameters = ini.GetBool("BatchReport", "DefaultRecipeParameters", bp.DefaultRecipeParameters);
            bp.DefaultDataLog = ini.GetBool("BatchReport", "DefaultDataLog", bp.DefaultDataLog);
            bp.DefaultAlarms = ini.GetBool("BatchReport", "DefaultAlarms", bp.DefaultAlarms);
            bp.DefaultReasonForChange = ini.GetBool("BatchReport", "DefaultReasonForChange", bp.DefaultReasonForChange);
            bp.DefaultAuditTrail = ini.GetBool("BatchReport", "DefaultAuditTrail", bp.DefaultAuditTrail);
            bp.DefaultTrendCharts = ini.GetBool("BatchReport", "DefaultTrendCharts", bp.DefaultTrendCharts);
            bp.DefaultElectronicSignatures = ini.GetBool("BatchReport", "DefaultElectronicSignatures", bp.DefaultElectronicSignatures);

            // ---- [AuditColumns] — audit report column visibility ---------------
            var ac = cfg.Report.AuditColumns;
            ac.Date = ini.GetBool("AuditColumns", "Date", ac.Date);
            ac.Time = ini.GetBool("AuditColumns", "Time", ac.Time);
            ac.OldValue = ini.GetBool("AuditColumns", "OldValue", ac.OldValue);
            ac.NewValue = ini.GetBool("AuditColumns", "NewValue", ac.NewValue);
            ac.Comment = ini.GetBool("AuditColumns", "Comment", ac.Comment);
            ac.Tags = ini.GetBool("AuditColumns", "Tags", ac.Tags);
            ac.Event = ini.GetBool("AuditColumns", "Event", ac.Event);
            ac.User = ini.GetBool("AuditColumns", "User", ac.User);

            ac.ID = ini.GetBool("AuditColumns", "ID", ac.ID);
            ac.ProjectID = ini.GetBool("AuditColumns", "ProjectID", ac.ProjectID);
            ac.ProjectName = ini.GetBool("AuditColumns", "ProjectName", ac.ProjectName);
            ac.DateTime = ini.GetBool("AuditColumns", "DateTime", ac.DateTime);
            ac.TimeZoneOffset = ini.GetBool("AuditColumns", "TimeZoneOffset", ac.TimeZoneOffset);
            ac.WindowsUser = ini.GetBool("AuditColumns", "WindowsUser", ac.WindowsUser);
            ac.ApplicationUser = ini.GetBool("AuditColumns", "ApplicationUser", ac.ApplicationUser);
            ac.ComputerName = ini.GetBool("AuditColumns", "ComputerName", ac.ComputerName);
            ac.CategoryID = ini.GetBool("AuditColumns", "CategoryID", ac.CategoryID);
            ac.SubCategoryID = ini.GetBool("AuditColumns", "SubCategoryID", ac.SubCategoryID);
            ac.TargetID = ini.GetBool("AuditColumns", "TargetID", ac.TargetID);
            ac.TargetName = ini.GetBool("AuditColumns", "TargetName", ac.TargetName);
            ac.SpecificChangeID = ini.GetBool("AuditColumns", "SpecificChangeID", ac.SpecificChangeID);
            ac.ModificationID = ini.GetBool("AuditColumns", "ModificationID", ac.ModificationID);
            ac.OperatorMsgID = ini.GetBool("AuditColumns", "OperatorMsgID", ac.OperatorMsgID);
            ac.Reason = ini.GetBool("AuditColumns", "Reason", ac.Reason);
            ac.AuditType = ini.GetBool("AuditColumns", "AuditType", ac.AuditType);
            ac.Legacy_ProjectGUID = ini.GetBool("AuditColumns", "Legacy_ProjectGUID", ac.Legacy_ProjectGUID);
            ac.Legacy_DatabaseName = ini.GetBool("AuditColumns", "Legacy_DatabaseName", ac.Legacy_DatabaseName);
            ac.Legacy_ApplicationName = ini.GetBool("AuditColumns", "Legacy_ApplicationName", ac.Legacy_ApplicationName);
            ac.Legacy_TableName = ini.GetBool("AuditColumns", "Legacy_TableName", ac.Legacy_TableName);
            ac.Legacy_FieldName = ini.GetBool("AuditColumns", "Legacy_FieldName", ac.Legacy_FieldName);
            ac.Legacy_EventType = ini.GetBool("AuditColumns", "Legacy_EventType", ac.Legacy_EventType);
            ac.Legacy_EventItem = ini.GetBool("AuditColumns", "Legacy_EventItem", ac.Legacy_EventItem);
            ac.LocalIPAddress = ini.GetBool("AuditColumns", "LocalIPAddress", ac.LocalIPAddress);
            ac.RemoteIPAddress = ini.GetBool("AuditColumns", "RemoteIPAddress", ac.RemoteIPAddress);
            ac.ProductName = ini.GetBool("AuditColumns", "ProductName", ac.ProductName);
            ac.ApplicationName = ini.GetBool("AuditColumns", "ApplicationName", ac.ApplicationName);
            ac.TrackingCheckSum = ini.GetBool("AuditColumns", "TrackingCheckSum", ac.TrackingCheckSum);
            ac.TrailID = ini.GetBool("AuditColumns", "TrailID", ac.TrailID);
            ac.Misc = ini.GetBool("AuditColumns", "Misc", ac.Misc);


            // ---- [Filter] ───────────────────────────────────────────────────
            var fi = cfg.Report.Filter;
            fi.DefaultDaysBack = ini.GetInt("Filter", "DefaultDaysBack", fi.DefaultDaysBack);
            fi.MaxBatchRows = ini.GetInt("Filter", "MaxBatchRows", fi.MaxBatchRows);

            // ---- [BatchGrid] — batch browser column visibility/captions ─────
            var bg = cfg.Report.BatchGrid;
            void ReadBatchCol(ReportingOptions.BatchGridColumn col, string key)
            {
                col.Visible = ini.GetBool("BatchGrid", "Show" + key, col.Visible);
                var cap = ini.Get("BatchGrid", key + "Caption");
                if (cap != null) col.Caption = cap;
                var w = ini.GetInt("BatchGrid", key + "Width", 0);
                if (w > 0) col.Width = w;
            }
            ReadBatchCol(bg.BatchNumber, "BatchNumber");
            ReadBatchCol(bg.RecipeName, "RecipeName");
            ReadBatchCol(bg.ProductName, "ProductName");
            ReadBatchCol(bg.BatchStart, "BatchStart");
            ReadBatchCol(bg.StartUser, "StartUser");
            ReadBatchCol(bg.BatchEnd, "BatchEnd");
            ReadBatchCol(bg.EndUser, "EndUser");
            ReadBatchCol(bg.CheckedBy, "CheckedBy");
            ReadBatchCol(bg.CheckedDate, "CheckedDate");
            ReadBatchCol(bg.ApprovedBy, "ApprovedBy");
            ReadBatchCol(bg.ApprovedDate, "ApprovedDate");

            // ---- [AlarmGrid] — alarm workspace grid ─────────────────────────
            var ag = cfg.Report.AlarmGrid;
            ag.ShowDate = ini.GetBool("AlarmGrid", "ShowDate", ag.ShowDate);
            ag.DateCaption = ini.GetOrDefault("AlarmGrid", "DateCaption", ag.DateCaption);
            ag.DateWidth = ini.GetInt("AlarmGrid", "DateWidth", ag.DateWidth);
            ag.ShowTime = ini.GetBool("AlarmGrid", "ShowTime", ag.ShowTime);
            ag.TimeCaption = ini.GetOrDefault("AlarmGrid", "TimeCaption", ag.TimeCaption);
            ag.TimeWidth = ini.GetInt("AlarmGrid", "TimeWidth", ag.TimeWidth);
            ag.ShowType = ini.GetBool("AlarmGrid", "ShowType", ag.ShowType);
            ag.TypeCaption = ini.GetOrDefault("AlarmGrid", "TypeCaption", ag.TypeCaption);
            ag.TypeWidth = ini.GetInt("AlarmGrid", "TypeWidth", ag.TypeWidth);
            ag.ShowStatus = ini.GetBool("AlarmGrid", "ShowStatus", ag.ShowStatus);
            ag.StatusCaption = ini.GetOrDefault("AlarmGrid", "StatusCaption", ag.StatusCaption);
            ag.StatusWidth = ini.GetInt("AlarmGrid", "StatusWidth", ag.StatusWidth);
            ag.ShowMessage = ini.GetBool("AlarmGrid", "ShowMessage", ag.ShowMessage);
            ag.MessageCaption = ini.GetOrDefault("AlarmGrid", "MessageCaption", ag.MessageCaption);
            ag.MessageWidth = ini.GetInt("AlarmGrid", "MessageWidth", ag.MessageWidth);
            ag.ShowSource = ini.GetBool("AlarmGrid", "ShowSource", ag.ShowSource);
            ag.SourceCaption = ini.GetOrDefault("AlarmGrid", "SourceCaption", ag.SourceCaption);
            ag.SourceWidth = ini.GetInt("AlarmGrid", "SourceWidth", ag.SourceWidth);
            ag.ShowPriority = ini.GetBool("AlarmGrid", "ShowPriority", ag.ShowPriority);
            ag.PriorityCaption = ini.GetOrDefault("AlarmGrid", "PriorityCaption", ag.PriorityCaption);
            ag.PriorityWidth = ini.GetInt("AlarmGrid", "PriorityWidth", ag.PriorityWidth);
            ag.ShowUser = ini.GetBool("AlarmGrid", "ShowUser", ag.ShowUser);
            ag.UserCaption = ini.GetOrDefault("AlarmGrid", "UserCaption", ag.UserCaption);
            ag.UserWidth = ini.GetInt("AlarmGrid", "UserWidth", ag.UserWidth);

            // ---- [AlarmReport] — alarm report column visibility (batch & standalone)
            var ar = cfg.Report.AlarmReportColumns;
            ar.ShowSr = ini.GetBool("AlarmReport", "ShowSr", ar.ShowSr);
            ar.ShowDate = ini.GetBool("AlarmReport", "ShowDate", ar.ShowDate);
            ar.ShowTime = ini.GetBool("AlarmReport", "ShowTime", ar.ShowTime);
            ar.ShowType = ini.GetBool("AlarmReport", "ShowType", ar.ShowType);
            ar.ShowStatus = ini.GetBool("AlarmReport", "ShowStatus", ar.ShowStatus);
            ar.ShowMessage = ini.GetBool("AlarmReport", "ShowMessage", ar.ShowMessage);
            ar.ShowSource = ini.GetBool("AlarmReport", "ShowSource", ar.ShowSource);
            ar.ShowDuration = ini.GetBool("AlarmReport", "ShowDuration", ar.ShowDuration);
            ar.ShowPriority = ini.GetBool("AlarmReport", "ShowPriority", ar.ShowPriority);
            ar.ShowUser = ini.GetBool("AlarmReport", "ShowUser", ar.ShowUser);

            // ---- [MachineProfile] — drive set for the report ─────────────────
            // Applies to the machine set in [Report] Machine = ...
            {
                bool hasProfileKey =
                    ini.Get("MachineProfile", "Drives") != null ||
                    ini.Get("MachineProfile", "ShowRollForce") != null ||
                    ini.Get("MachineProfile", "ShowRollGap") != null ||
                    ini.Get("MachineProfile", "ShowRollGapControl") != null ||
                    ini.Get("MachineProfile", "ShowLoadTrend") != null ||
                    ini.Get("MachineProfile", "ShowSpeedTrend") != null;

                if (hasProfileKey)
                {
                    var existing = cfg.Report.ProfileFor(cfg.Report.MachineModel);
                    var drivesRaw = ini.Get("MachineProfile", "Drives");
                    var drives = drivesRaw != null
                        ? drivesRaw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                                   .Select(d => d.Trim()).Where(d => d.Length > 0).ToList()
                        : new System.Collections.Generic.List<string>(existing.Drives);

                    var overrideProfile = new MachineReportProfile
                    {
                        Drives = drives,
                        ShowRollForce = ini.GetBool("MachineProfile", "ShowRollForce", existing.ShowRollForce),
                        ShowRollGap = ini.GetBool("MachineProfile", "ShowRollGap", existing.ShowRollGap),
                        ShowRollGapControl = ini.GetBool("MachineProfile", "ShowRollGapControl", existing.ShowRollGapControl),
                        ShowLoadTrend = ini.GetBool("MachineProfile", "ShowLoadTrend", existing.ShowLoadTrend),
                        ShowSpeedTrend = ini.GetBool("MachineProfile", "ShowSpeedTrend", existing.ShowSpeedTrend),
                    };
                    cfg.Report.MachineProfiles[cfg.Report.MachineModel] = overrideProfile;
                }
            }

            // ---- [TagDescriptions] — drive display names ─────────────────────
            {
                var tagSec = ini.GetSection("TagDescriptions");
                if (tagSec != null)
                    foreach (var kv in tagSec)
                        cfg.Report.TagDescriptions[kv.Key] = kv.Value;
            }

            // ---- [SignOff] ───────────────────────────────────────────────────
            var so = cfg.Report.SignOff;
            so.CheckedByLabel = ini.GetOrDefault("SignOff", "CheckedByLabel", so.CheckedByLabel);
            so.ApprovedByLabel = ini.GetOrDefault("SignOff", "ApprovedByLabel", so.ApprovedByLabel);

            // ---- [Export] ───────────────────────────────────────────────────
            var ex = cfg.Report.Export;
            ex.AutoExportDirectory = ini.GetOrDefault("Export", "AutoExportDirectory", ex.AutoExportDirectory);
            ex.FileNamePattern = ini.GetOrDefault("Export", "FileNamePattern", ex.FileNamePattern);
            ex.OpenFolderAfterExport = ini.GetBool("Export", "OpenFolderAfterExport", ex.OpenFolderAfterExport);

            // ---- [UI] ───────────────────────────────────────────────────────
            var ui = cfg.Report.UI;
            ui.DefaultTab = ini.GetOrDefault("UI", "DefaultTab", ui.DefaultTab);
            ui.ShowAlarmTab = ini.GetBool("UI", "ShowAlarmTab", ui.ShowAlarmTab);

            // ---- [Sections] — section heading labels ────────────────────────
            var sec = cfg.Report.Sections;
            sec.BatchSummaryTitle = ini.GetOrDefault("Sections", "BatchSummaryTitle", sec.BatchSummaryTitle);
            sec.RecipeParametersTitle = ini.GetOrDefault("Sections", "RecipeParametersTitle", sec.RecipeParametersTitle);
            sec.DataLogTitle = ini.GetOrDefault("Sections", "DataLogTitle", sec.DataLogTitle);
            sec.AlarmsTitle = ini.GetOrDefault("Sections", "AlarmsTitle", sec.AlarmsTitle);
            sec.ReasonForChangeTitle = ini.GetOrDefault("Sections", "ReasonForChangeTitle", sec.ReasonForChangeTitle);
            sec.AuditTitle = ini.GetOrDefault("Sections", "AuditTitle", sec.AuditTitle);

            // ---- [Watermark] ────────────────────────────────────────────────
            cfg.Report.WatermarkText = ini.GetOrDefault("Watermark", "Text", cfg.Report.WatermarkText);

            // ---- [Queries] — OPTIONAL SQL OVERRIDES -----------------------------
            // Every query the DLL ships with is overridable here without a rebuild.
            // Use a multi-line INI value (see the sample) or keep the line short.
            // If a key is absent, the hardcoded default (from
            // Maximus.Reporting.Desktop's appsettings.json) is used.
            cfg.Batch.BatchListQuery = ini.GetOrDefault("Queries", "BatchList", cfg.Batch.BatchListQuery);
            cfg.Batch.BatchHeaderQuery = ini.GetOrDefault("Queries", "BatchHeader", cfg.Batch.BatchHeaderQuery);
            cfg.Batch.DataLogQuery = ini.GetOrDefault("Queries", "DataLog", cfg.Batch.DataLogQuery);
            cfg.Batch.RecipeParametersQuery = ini.GetOrDefault("Queries", "RecipeParameters", cfg.Batch.RecipeParametersQuery);
            cfg.Batch.BlenderStagesQuery = ini.GetOrDefault("Queries", "BlenderStages", cfg.Batch.BlenderStagesQuery);
            cfg.Batch.AlarmsQuery = ini.GetOrDefault("Queries", "CcsAlarms", cfg.Batch.AlarmsQuery);
            cfg.Batch.TrendsQuery = ini.GetOrDefault("Queries", "Trends", cfg.Batch.TrendsQuery);
            cfg.Audit.AuditQuery = ini.GetOrDefault("Queries", "Audit", cfg.Audit.AuditQuery);
            cfg.Alarm.AlarmQuery = ini.GetOrDefault("Queries", "WinCcAlarms", cfg.Alarm.AlarmQuery);
            cfg.Alarm.ReasonForChangeQuery = ini.GetOrDefault("Queries", "ReasonForChange", cfg.Alarm.ReasonForChangeQuery);

            
            // ---- [Security] — report designer password & permissions --------
            var secOpt = cfg.Report.Security;
            secOpt.DesignerPassword = ResolveSecret(ini.GetOrDefault("Security", "DesignerPassword", secOpt.DesignerPassword));
            secOpt.AllowReportDesign = ini.GetBool("Security", "AllowReportDesign", secOpt.AllowReportDesign);

            // ---- [Theme] — corporate colors, fonts and margins ----------------
            var th = cfg.Report.Theme;
            th.PrimaryColor = ini.GetOrDefault("Theme", "PrimaryColor", th.PrimaryColor);
            th.AccentColor = ini.GetOrDefault("Theme", "AccentColor", th.AccentColor);
            th.HeaderFillColor = ini.GetOrDefault("Theme", "HeaderFillColor", th.HeaderFillColor);
            th.ZebraRowColor = ini.GetOrDefault("Theme", "ZebraRowColor", th.ZebraRowColor);
            th.LineColor = ini.GetOrDefault("Theme", "LineColor", th.LineColor);
            th.AlarmColor = ini.GetOrDefault("Theme", "AlarmColor", th.AlarmColor);
            th.FontFamily = ini.GetOrDefault("Theme", "FontFamily", th.FontFamily);
            th.CoverTitleFontSize = ini.GetFloat("Theme", "CoverTitleFontSize", th.CoverTitleFontSize);
            th.SectionHeadingFontSize = ini.GetFloat("Theme", "SectionHeadingFontSize", th.SectionHeadingFontSize);
            th.BodyFontSize = ini.GetFloat("Theme", "BodyFontSize", th.BodyFontSize);
            th.ColumnHeaderFontSize = ini.GetFloat("Theme", "ColumnHeaderFontSize", th.ColumnHeaderFontSize);
            th.MarginLeft = ini.GetInt("Theme", "MarginLeft", th.MarginLeft);
            th.MarginRight = ini.GetInt("Theme", "MarginRight", th.MarginRight);
            th.MarginTop = ini.GetInt("Theme", "MarginTop", th.MarginTop);
            th.MarginBottom = ini.GetInt("Theme", "MarginBottom", th.MarginBottom);

            // ---- [WinCcArchive] — Native WinCC Tag Logging Archive (CC_SP_ReadTags)
            var wca = cfg.Report.WinCcArchive;
            var modeStr = ini.GetOrDefault("WinCcArchive", "Mode", "Sql");
            wca.Mode = modeStr.Equals("WinCcArchive", StringComparison.OrdinalIgnoreCase) ||
                       modeStr.Equals("WinCC", StringComparison.OrdinalIgnoreCase) ||
                       modeStr.Equals("Archive", StringComparison.OrdinalIgnoreCase)
                ? TrendSourceMode.WinCcArchive
                : TrendSourceMode.Sql;

            wca.ConnectionString = ResolveSecret(ini.GetOrDefault("WinCcArchive", "ConnectionString", wca.ConnectionString));
            wca.LinkedServerName = ini.GetOrDefault("WinCcArchive", "LinkedServerName", wca.LinkedServerName);
            wca.IntervalSeconds = ini.GetInt("WinCcArchive", "IntervalSeconds", wca.IntervalSeconds);
            wca.AggregationMode = ini.GetInt("WinCcArchive", "AggregationMode", wca.AggregationMode);
            wca.Timestep = ini.GetOrDefault("WinCcArchive", "Timestep", wca.Timestep);
            wca.TestTimeBegin = ini.GetOrDefault("WinCcArchive", "TestTimeBegin", wca.TestTimeBegin);
            wca.TestTimeEnd = ini.GetOrDefault("WinCcArchive", "TestTimeEnd", wca.TestTimeEnd);
            wca.TagIds = ini.GetOrDefault("WinCcArchive", "TagIDs",
                         ini.GetOrDefault("WinCcArchive", "ValueIDs",
                         ini.GetOrDefault("WinCcArchiveTags", "ValueIDs", wca.TagIds)));

            // ---- [WinCcArchiveRecipeTags] — Recipe-wise ValueID lists (e.g. Production = 348;1;2;3)
            var wcaRecipeTags = ini.GetSection("WinCcArchiveRecipeTags");
            if (wcaRecipeTags != null)
            {
                foreach (var kv in wcaRecipeTags)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                    {
                        wca.RecipeTagIds[kv.Key.Trim()] = kv.Value.Trim();
                    }
                }
            }

            // ---- [WinCcArchiveTags] — ValueID = ValueName metadata mapping
            var wcaTags = ini.GetSection("WinCcArchiveTags");
            if (wcaTags != null)
            {
                foreach (var kv in wcaTags)
                {
                    if (int.TryParse(kv.Key.Trim(), out var vid) && !string.IsNullOrWhiteSpace(kv.Value))
                    {
                        var name = kv.Value.Trim();
                        wca.ValueIdToName[vid] = name;
                        wca.TagNameToId[name] = vid;
                    }
                }
            }

            // ---- [TrendCharts] - Dynamic multi-series & multi-page trend charts configuration
            int chartCount = ini.GetInt("TrendCharts", "ChartCount", 0);
            var trendChartsSec = ini.GetSection("TrendCharts");
            cfg.Report.TrendDataSource = ini.GetOrDefault("TrendCharts", "TrendDataSource",
                                         ini.GetOrDefault("Report", "TrendDataSource", "Auto"));

            if (chartCount <= 0 && trendChartsSec != null)
            {
                for (int i = 1; i <= 50; i++)
                {
                    if (trendChartsSec.ContainsKey($"Chart{i}_Tags") || trendChartsSec.ContainsKey($"Chart{i}_Title"))
                        chartCount = i;
                }
            }

            for (int i = 1; i <= chartCount; i++)
            {
                string pfx = $"Chart{i}_";
                string tagsRaw = ini.GetOrDefault("TrendCharts", pfx + "Tags", "");
                string title = ini.GetOrDefault("TrendCharts", pfx + "Title", $"Trend Chart {i}");
                string yAxis = ini.GetOrDefault("TrendCharts", pfx + "YAxisTitle", "");
                string src = ini.GetOrDefault("TrendCharts", pfx + "Source", cfg.Report.TrendDataSource);
                float height = (float)ini.GetInt("TrendCharts", pfx + "Height", 450);
                bool pageBreak = ini.GetBool("TrendCharts", pfx + "PageBreak", true);

                if (!string.IsNullOrWhiteSpace(tagsRaw) || !string.IsNullOrWhiteSpace(title))
                {
                    var tagList = tagsRaw.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                                         .Select(t => t.Trim())
                                         .Where(t => !string.IsNullOrWhiteSpace(t))
                                         .ToList();

                    cfg.Report.DynamicTrendCharts.Add(new Data.TrendChartDefinition
                    {
                        Title = title,
                        Tags = tagList,
                        YAxisTitle = yAxis,
                        Source = src,
                        Height = height <= 0 ? 450f : height,
                        PageBreakBefore = pageBreak
                    });
                }
            }

            return cfg;
        }

        internal static string ResolveSecret(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return value;
            var trimmed = value.Trim();

            if (trimmed.StartsWith("env:", StringComparison.OrdinalIgnoreCase))
            {
                var envName = trimmed.Substring(4).Trim();
                return Environment.GetEnvironmentVariable(envName) ?? string.Empty;
            }

            if (trimmed.StartsWith("dpapi:", StringComparison.OrdinalIgnoreCase))
            {
                var payload = trimmed.Substring(6).Trim();
                var cipher = Convert.FromBase64String(payload);
                var plain = ProtectedData.Unprotect(cipher, Encoding.UTF8.GetBytes("Maximus.DataService::Secrets::v1"), DataProtectionScope.LocalMachine);
                return Encoding.UTF8.GetString(plain);
            }

            var parts = trimmed.Split(';');
            var changed = false;
            for (int i = 0; i < parts.Length; i++)
            {
                var eq = parts[i].IndexOf('=');
                if (eq <= 0) continue;
                var k = parts[i].Substring(0, eq).Trim();
                var v = parts[i].Substring(eq + 1).Trim();
                if (v.StartsWith("dpapi:", StringComparison.OrdinalIgnoreCase) || v.StartsWith("env:", StringComparison.OrdinalIgnoreCase))
                {
                    parts[i] = k + "=" + ResolveSecret(v);
                    changed = true;
                }
            }
            return changed ? string.Join(";", parts) : value;
        }
    }
}
