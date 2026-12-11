using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Maximus.Reporting.Engine.Abstractions;

namespace Maximus.Reporting.Engine.Configuration
{
    public enum ReportScopeMode
    {
        BatchScoped,
        TimeRangeScoped,
        LogbookInteractive,
        Comparison,
        LiveSnapshot
    }

    public sealed class ReportGridColumnDef
    {
        public string FieldName { get; set; } = string.Empty;
        public string Caption { get; set; } = string.Empty;
        public int Width { get; set; } = 120;
        public string? FormatString { get; set; }
        public string Alignment { get; set; } = "Left";
        public bool Visible { get; set; } = true;
    }

    public sealed class ReportDataBindingDef
    {
        public string DatasetKey { get; set; } = string.Empty;
        public string DataSourceKey { get; set; } = "Maximus_Primary";
        public string QuerySql { get; set; } = string.Empty;
        public bool IsRequired { get; set; } = true;
    }

    public sealed class ReportCatalogEntry
    {
        public string ReportKey { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Category { get; set; } = "Batch";
        public string? Description { get; set; }
        public string? IconName { get; set; }
        public ReportScopeMode ScopeMode { get; set; } = ReportScopeMode.BatchScoped;
        public string ListDataSourceKey { get; set; } = "Maximus_Primary";
        public string? ListQuerySql { get; set; }
        public List<ReportGridColumnDef> GridColumns { get; set; } = new();
        public List<ReportDataBindingDef> DataBindings { get; set; } = new();
        public string? DefaultTemplateKey { get; set; }
        public string? DefaultRepxName { get; set; }
        public long? SiteConfigurationId { get; set; }
        public string? AllowedRolesCsv { get; set; }
        public bool RequireESignature { get; set; }
        public bool ShowInWinCC { get; set; } = true;
        public bool ShowInDesktop { get; set; } = true;
        public bool ShowInWeb { get; set; } = true;
        public int SortOrder { get; set; }
    }

    public sealed class HeaderFieldDef
    {
        public string SourceField { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Location { get; set; } = "Both"; // Cover | PageHeader | Both
        public int Column { get; set; } = 1;
        public string? FormatString { get; set; }
        public int SortOrder { get; set; }
    }

    public sealed class UnifiedReportingConfig
    {
        public string ProfileName { get; set; } = "Default";
        public string MachineCode { get; set; } = string.Empty;
        public string CompanyName { get; set; } = "Maximus Industrial Automation";
        public string SiteName { get; set; } = string.Empty;
        public string SystemName { get; set; } = "Maximus Data Service";
        public string FooterText { get; set; } = string.Empty;
        public string TemplateDirectory { get; set; } = "Templates";
        public string ExportDirectory { get; set; } = "Reports";
        public string DataSetDirectory { get; set; } = "Datasets";
        public string DateTimeFormat { get; set; } = "dd-MMM-yyyy HH:mm:ss";
        public string DateFormat { get; set; } = "dd-MMM-yyyy";
        public string TimeFormat { get; set; } = "HH:mm:ss";
        public string PageSize { get; set; } = "A4";
        public string Orientation { get; set; } = "Portrait";

        public List<DataSourceDefinition> DataSources { get; set; } = new();
        public List<ReportCatalogEntry> Reports { get; set; } = new();
        public List<HeaderFieldDef> HeaderFields { get; set; } = new();
        public Dictionary<string, ReportDataBindingDef> CustomQueries { get; set; } =
            new Dictionary<string, ReportDataBindingDef>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Plain-text INI reader supporting multiline '\' continuations and case-insensitive sections/keys.
    /// Zero external dependencies (safe inside WinCC pdlrt.exe).
    /// </summary>
    public sealed class IniConfigDocument
    {
        private readonly Dictionary<string, Dictionary<string, string>> _sections =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public string FilePath { get; }

        public IniConfigDocument(string filePath)
        {
            FilePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
            if (!File.Exists(filePath)) return;

            var current = EnsureSection(string.Empty);
            var lines = File.ReadAllLines(filePath);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;

                if (line[0] == '[' && line.EndsWith("]"))
                {
                    current = EnsureSection(line.Substring(1, line.Length - 2).Trim());
                    continue;
                }

                var eq = line.IndexOf('=');
                if (eq <= 0) continue;

                var key = line.Substring(0, eq).Trim();
                var val = line.Substring(eq + 1).Trim();

                while (val.EndsWith("\\") && i + 1 < lines.Length)
                {
                    val = val.Substring(0, val.Length - 1).TrimEnd() + " " + lines[++i].Trim();
                }

                if (val.Length >= 2 &&
                    ((val[0] == '"' && val[val.Length - 1] == '"') ||
                     (val[0] == '\'' && val[val.Length - 1] == '\'')))
                {
                    val = val.Substring(1, val.Length - 2);
                }

                current[key] = val;
            }
        }

        private Dictionary<string, string> EnsureSection(string name)
        {
            if (!_sections.TryGetValue(name, out var s))
            {
                s = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _sections[name] = s;
            }
            return s;
        }

        public IEnumerable<string> SectionNames => _sections.Keys;

        public IReadOnlyDictionary<string, string> GetSection(string section) =>
            _sections.TryGetValue(section, out var s)
                ? s
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string? Get(string section, string key) =>
            _sections.TryGetValue(section, out var s) && s.TryGetValue(key, out var v) ? v : null;

        public string GetOrDefault(string section, string key, string fallback) =>
            Get(section, key) ?? fallback;

        public int GetInt(string section, string key, int fallback) =>
            int.TryParse(Get(section, key), out var n) ? n : fallback;

        public bool GetBool(string section, string key, bool fallback)
        {
            var v = Get(section, key)?.Trim().ToLowerInvariant();
            if (v == null) return fallback;
            if (v is "true" or "yes" or "1" or "on") return true;
            if (v is "false" or "no" or "0" or "off") return false;
            return fallback;
        }
    }

    /// <summary>
    /// Hydrates <see cref="UnifiedReportingConfig"/> from a WinCC INI file.
    /// Reads new [Maximus] / [DataSource.*] / [Report.*] / [CustomQueries] sections while
    /// maintaining full backward compatibility with legacy [CCS] / [Audit] / [Alarm] / [WinCcArchive].
    /// </summary>
    public static class UnifiedIniLoader
    {
        public static UnifiedReportingConfig Load(string iniPath)
        {
            var ini = new IniConfigDocument(iniPath);
            var cfg = new UnifiedReportingConfig();

            // Prefer [Maximus], fall back to [CCS]
            var primarySection = ini.GetSection("Maximus").Count > 0 ? "Maximus" : "CCS";

            cfg.MachineCode = ini.Get("Report", "Machine")
                              ?? ini.Get(primarySection, "Machine")
                              ?? string.Empty;
            cfg.CompanyName = ini.GetOrDefault("Report", "CompanyName", cfg.CompanyName);
            cfg.SiteName = ini.GetOrDefault("Report", "SiteName", cfg.SiteName);
            cfg.SystemName = ini.GetOrDefault("Report", "SystemName", cfg.SystemName);
            cfg.FooterText = ini.GetOrDefault("Report", "FooterText", cfg.FooterText);
            cfg.TemplateDirectory = ini.GetOrDefault("Report", "TemplateDirectory", cfg.TemplateDirectory);
            cfg.ExportDirectory = ini.GetOrDefault("Report", "ExportDirectory", cfg.ExportDirectory);
            cfg.DataSetDirectory = ini.GetOrDefault("Report", "DataSetDirectory", cfg.DataSetDirectory);
            cfg.DateTimeFormat = ini.GetOrDefault("Report", "DateTimeFormat", cfg.DateTimeFormat);
            cfg.DateFormat = ini.GetOrDefault("Report", "DateFormat", cfg.DateFormat);
            cfg.TimeFormat = ini.GetOrDefault("Report", "TimeFormat", cfg.TimeFormat);
            cfg.PageSize = ini.GetOrDefault("Report", "PageSize", cfg.PageSize);
            cfg.Orientation = ini.GetOrDefault("Report", "Orientation", cfg.Orientation);

            // 1. Named [DataSource.<Key>] sections
            foreach (var sec in ini.SectionNames.Where(s => s.StartsWith("DataSource.", StringComparison.OrdinalIgnoreCase)))
            {
                var key = sec.Substring("DataSource.".Length).Trim();
                if (string.IsNullOrWhiteSpace(key)) continue;

                var providerRaw = ini.GetOrDefault(sec, "Provider", "SqlServer");
                if (!Enum.TryParse<DataSourceProviderType>(providerRaw, ignoreCase: true, out var providerType))
                    providerType = DataSourceProviderType.SqlServer;

                var ds = new DataSourceDefinition
                {
                    DataSourceKey = key,
                    DisplayName = ini.GetOrDefault(sec, "DisplayName", key),
                    ProviderType = providerType,
                    ConnectionString = ini.GetOrDefault(sec, "ConnectionString", string.Empty),
                    FailoverConnectionString = ini.Get(sec, "FailoverConnectionString"),
                    UtcOffsetMinutes = ini.GetInt(sec, "UtcOffsetMinutes", 0),
                    CommandTimeoutSeconds = ini.GetInt(sec, "CommandTimeoutSeconds", 60),
                    IsReadOnly = ini.GetBool(sec, "IsReadOnly", true),
                    IsActive = ini.GetBool(sec, "IsActive", true)
                };

                foreach (var kv in ini.GetSection(sec))
                {
                    ds.Properties[kv.Key] = kv.Value;
                }

                cfg.DataSources.Add(ds);
            }

            // 2. Backward-compatible legacy [Maximus]/[CCS], [Audit], [Alarm], [WinCcArchive]
            var primaryConn = ini.Get(primarySection, "ConnectionString");
            if (!string.IsNullOrWhiteSpace(primaryConn) &&
                !cfg.DataSources.Any(d => d.DataSourceKey.Equals("Maximus_Primary", StringComparison.OrdinalIgnoreCase)))
            {
                cfg.DataSources.Add(new DataSourceDefinition
                {
                    DataSourceKey = "Maximus_Primary",
                    DisplayName = "Primary Database",
                    ProviderType = DataSourceProviderType.SqlServer,
                    ConnectionString = primaryConn!,
                    FailoverConnectionString = ini.Get(primarySection, "FailoverConnectionString"),
                    CommandTimeoutSeconds = ini.GetInt(primarySection, "CommandTimeoutSeconds", 60),
                    UtcOffsetMinutes = 0,
                    IsActive = true
                });
            }

            var auditConn = ini.Get("Audit", "ConnectionString");
            if (!string.IsNullOrWhiteSpace(auditConn) &&
                ini.GetBool("Audit", "Enabled", true) &&
                !cfg.DataSources.Any(d => d.DataSourceKey.Equals("WinCC_Audit", StringComparison.OrdinalIgnoreCase)))
            {
                cfg.DataSources.Add(new DataSourceDefinition
                {
                    DataSourceKey = "WinCC_Audit",
                    DisplayName = "WinCC Audit Trail",
                    ProviderType = DataSourceProviderType.WinCcAudit,
                    ConnectionString = auditConn!,
                    UtcOffsetMinutes = ini.GetInt("Audit", "UtcOffsetMinutes", -330),
                    CommandTimeoutSeconds = ini.GetInt("Audit", "CommandTimeoutSeconds", 60),
                    IsActive = true
                });
            }

            var alarmConn = ini.Get("Alarm", "ConnectionString");
            if (!string.IsNullOrWhiteSpace(alarmConn) &&
                ini.GetBool("Alarm", "Enabled", true) &&
                !cfg.DataSources.Any(d => d.DataSourceKey.Equals("WinCC_Alarms", StringComparison.OrdinalIgnoreCase)))
            {
                var alarmDs = new DataSourceDefinition
                {
                    DataSourceKey = "WinCC_Alarms",
                    DisplayName = "WinCC Rotating Alarm Archive",
                    ProviderType = DataSourceProviderType.WinCcAlarmArchive,
                    ConnectionString = alarmConn!,
                    UtcOffsetMinutes = ini.GetInt("Alarm", "UtcOffsetMinutes", -330),
                    CommandTimeoutSeconds = ini.GetInt("Alarm", "CommandTimeoutSeconds", 60),
                    IsActive = true
                };
                alarmDs.Properties["DatabasePattern"] = ini.GetOrDefault("Alarm", "DatabasePattern", "%_ALG_%");
                alarmDs.Properties["AlarmTable"] = ini.GetOrDefault("Alarm", "AlarmTable", "MsArcLong");
                cfg.DataSources.Add(alarmDs);
            }

            var archiveMode = ini.Get("WinCcArchive", "Mode");
            var archiveConn = ini.Get("WinCcArchive", "ConnectionString");
            if (string.Equals(archiveMode, "WinCcArchive", StringComparison.OrdinalIgnoreCase) &&
                (!string.IsNullOrWhiteSpace(archiveConn) || !string.IsNullOrWhiteSpace(primaryConn)) &&
                !cfg.DataSources.Any(d => d.DataSourceKey.Equals("WinCC_TagArchive", StringComparison.OrdinalIgnoreCase)))
            {
                var tagDs = new DataSourceDefinition
                {
                    DataSourceKey = "WinCC_TagArchive",
                    DisplayName = "WinCC Process Tag Archive",
                    ProviderType = DataSourceProviderType.WinCcTagArchive,
                    ConnectionString = !string.IsNullOrWhiteSpace(archiveConn) ? archiveConn! : primaryConn ?? string.Empty,
                    IsActive = true
                };
                tagDs.Properties["LinkedServerName"] = ini.GetOrDefault("WinCcArchive", "LinkedServerName", "LnkRtDb_WinCCOLEDB");
                tagDs.Properties["Timestep"] = ini.GetOrDefault("WinCcArchive", "Timestep", "TIMESTEP=60,2");
                tagDs.Properties["AggregationMode"] = ini.GetOrDefault("WinCcArchive", "AggregationMode", "1");
                cfg.DataSources.Add(tagDs);
            }

            // 3. [CustomQueries] — supports "QuerySql" or "DataSourceKey | QuerySql"
            foreach (var kv in ini.GetSection("CustomQueries"))
            {
                if (string.IsNullOrWhiteSpace(kv.Key) || string.IsNullOrWhiteSpace(kv.Value)) continue;
                var raw = kv.Value.Trim();
                var dsKey = "Maximus_Primary";
                var sql = raw;
                var pipeIdx = raw.IndexOf('|');
                if (pipeIdx > 0)
                {
                    var candidateDs = raw.Substring(0, pipeIdx).Trim();
                    var candidateSql = raw.Substring(pipeIdx + 1).Trim();
                    if (!candidateDs.Contains(" ") && candidateSql.Length > 0)
                    {
                        dsKey = candidateDs;
                        sql = candidateSql;
                    }
                }

                cfg.CustomQueries[kv.Key] = new ReportDataBindingDef
                {
                    DatasetKey = kv.Key,
                    DataSourceKey = dsKey,
                    QuerySql = sql
                };
            }

            // 4. [Report.<Key>] catalog entries
            int sort = 1;
            foreach (var sec in ini.SectionNames.Where(s => s.StartsWith("Report.", StringComparison.OrdinalIgnoreCase)))
            {
                var key = sec.Substring("Report.".Length).Trim();
                if (string.IsNullOrWhiteSpace(key)) continue;

                var scopeRaw = ini.GetOrDefault(sec, "ScopeMode", "BatchScoped");
                if (!Enum.TryParse<ReportScopeMode>(scopeRaw, ignoreCase: true, out var scopeMode))
                    scopeMode = ReportScopeMode.BatchScoped;

                var entry = new ReportCatalogEntry
                {
                    ReportKey = key,
                    DisplayName = ini.GetOrDefault(sec, "DisplayName", key),
                    Category = ini.GetOrDefault(sec, "Category", "Custom"),
                    ScopeMode = scopeMode,
                    ListDataSourceKey = ini.GetOrDefault(sec, "ListDataSourceKey", "Maximus_Primary"),
                    ListQuerySql = ini.Get(sec, "ListQuery"),
                    DefaultTemplateKey = ini.Get(sec, "TemplateKey"),
                    DefaultRepxName = ini.Get(sec, "Repx"),
                    RequireESignature = ini.GetBool(sec, "RequireESignature", false),
                    SortOrder = ini.GetInt(sec, "SortOrder", sort++)
                };

                var colsRaw = ini.Get(sec, "GridColumns");
                if (!string.IsNullOrWhiteSpace(colsRaw))
                {
                    foreach (var token in colsRaw!.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = token.Split(':');
                        entry.GridColumns.Add(new ReportGridColumnDef
                        {
                            FieldName = parts[0].Trim(),
                            Caption = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : parts[0].Trim(),
                            FormatString = parts.Length > 2 && !string.IsNullOrWhiteSpace(parts[2]) ? parts[2].Trim() : null,
                            Width = parts.Length > 3 && int.TryParse(parts[3], out var w) ? w : 120,
                            Visible = parts.Length <= 4 || !bool.TryParse(parts[4], out var v) || v
                        });
                    }
                }

                cfg.Reports.Add(entry);
            }

            return cfg;
        }
    }
}
