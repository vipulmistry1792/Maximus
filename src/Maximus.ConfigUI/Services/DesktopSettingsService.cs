using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Maximus.ConfigUI.Models;

namespace Maximus.ConfigUI.Services;

/// <summary>
/// Locates, reads, validates and writes <c>Maximus.Reporting.Desktop\appsettings.json</c> on behalf
/// of the Reporting page.
///
/// <para><b>Round-trip safety.</b> The file is edited as a <see cref="JsonNode"/> tree, not
/// deserialised into a POCO and re-serialised. Only the keys the page owns are replaced;
/// everything else — comments-as-keys, site additions, keys belonging to a newer build of the
/// desktop app — is written back exactly as it was found. Deserialise-and-rewrite would silently
/// delete anything this project does not know about, which on a validated GMP system is a
/// change nobody authorised.</para>
///
/// <para><b>Encoding.</b> Written with <see cref="JavaScriptEncoder.UnsafeRelaxedJsonEscaping"/>
/// and UTF-8 without a BOM. The default encoder would turn <c>°C</c> into <c>\u00B0C</c> and the
/// em dash in the site name into an escape sequence — still valid JSON, but the file becomes
/// unreadable for the engineer who has to diff it, and a BOM breaks some SQL/text tooling.</para>
///
/// <para><b>Atomicity.</b> Every save writes a timestamped backup first, then writes to a
/// temporary file and replaces the original, so a crash mid-write cannot leave the desktop app
/// with a truncated configuration that stops it starting.</para>
/// </summary>
public sealed class DesktopSettingsService
{
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<DesktopSettingsService> _log;

    /// <summary>Configuration key holding an explicit path to the desktop settings file.</summary>
    public const string PathConfigKey = "ConfigUI:DesktopAppSettingsPath";

    /// <summary>Environment variable alternative to <see cref="PathConfigKey"/>.</summary>
    public const string PathEnvVar = "CCS_DESKTOP_APPSETTINGS";

    private const int KeepBackups = 20;

    /// <summary>
    /// Parameters the reporting readers bind. A query naming anything else fails at runtime with
    /// "Must declare the scalar variable", which surfaces as an empty report section long after
    /// the edit — so it is rejected here instead.
    /// </summary>
    private static readonly HashSet<string> AllowedParameters = new(StringComparer.OrdinalIgnoreCase)
    {
        "BatchStart", "BatchStop", "AuditStart", "AuditStop",
        "OffsetMinutes", "BatchId", "LotNo", "ChargeNo", "MaxRows"
    };

    /// <summary>
    /// Verbs that must never appear in a report query. These strings are executed verbatim by the
    /// reporting head against a production database with the report user's rights; a report page
    /// is not a place to run DML.
    /// </summary>
    private static readonly string[] ForbiddenVerbs =
    {
        "INSERT", "UPDATE", "DELETE", "DROP", "ALTER", "CREATE", "TRUNCATE", "MERGE",
        "EXEC", "EXECUTE", "GRANT", "REVOKE", "BACKUP", "RESTORE", "SHUTDOWN", "XP_CMDSHELL"
    };

    private static readonly Regex ParameterPattern =
        new(@"@([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Compiled);

    public DesktopSettingsService(IConfiguration config, IWebHostEnvironment env,
        ILogger<DesktopSettingsService> log)
    {
        _config = config;
        _env = env;
        _log = log;
    }

    // =====================================================================================
    //  Locating the file
    // =====================================================================================

    /// <summary>
    /// Resolves which file to edit: an explicit request wins, then the configured path, then the
    /// environment variable, then a short list of layouts this solution is deployed in.
    /// </summary>
    /// <summary>
    /// Path allowlist check preventing arbitrary file read/write traversal via the Reporting path parameter.
    /// Only appsettings*.json files inside the configured desktop path, env var path, or known CCS reporting
    /// directories are permitted.
    /// </summary>
    public bool IsAllowedSettingsPath(string? candidatePath)
    {
        if (string.IsNullOrWhiteSpace(candidatePath)) return false;
        string full;
        try { full = Path.GetFullPath(candidatePath.Trim()); }
        catch { return false; }

        var fileName = Path.GetFileName(full);
        if (!fileName.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase) ||
            !fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return false;

        var allowedRoots = new List<string>();
        void AddRoot(string? p)
        {
            if (string.IsNullOrWhiteSpace(p)) return;
            try
            {
                var d = Path.GetDirectoryName(Path.GetFullPath(p.Trim()));
                if (!string.IsNullOrEmpty(d)) allowedRoots.Add(d.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
            }
            catch { }
        }

        AddRoot(_config[PathConfigKey]);
        AddRoot(Environment.GetEnvironmentVariable(PathEnvVar));
        var root = _env.ContentRootPath;
        AddRoot(Path.Combine(root, "..", "Maximus.Reporting.Desktop", "appsettings.json"));
        AddRoot(Path.Combine(root, "..", "..", "src", "Maximus.Reporting.Desktop", "appsettings.json"));
        AddRoot(Path.Combine(root, "..", "..", "..", "src", "Maximus.Reporting.Desktop", "appsettings.json"));
        AddRoot(Path.Combine(root, "..", "Reporting", "appsettings.json"));
        AddRoot(Path.Combine(root, "Reporting", "appsettings.json"));
        AddRoot(@"C:\CCS\Reporting\appsettings.json");
        AddRoot(@"C:\Program Files\CCS\Reporting\appsettings.json");

        var fullDir = (Path.GetDirectoryName(full) ?? "").TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return allowedRoots.Any(r => fullDir.StartsWith(r, StringComparison.OrdinalIgnoreCase));
    }

    public (string? Path, List<string> Probed) Resolve(string? requested)
    {
        var probed = new List<string>();

        if (!string.IsNullOrWhiteSpace(requested))
        {
            var full = Path.GetFullPath(requested.Trim());
            probed.Add(full);
            if (!IsAllowedSettingsPath(full))
                throw new UnauthorizedAccessException($"Path '{full}' is outside permitted CCS reporting settings directories.");
            return (full, probed);
        }

        var configured = _config[PathConfigKey];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var full = Path.GetFullPath(configured);
            probed.Add(full);
            if (File.Exists(full)) return (full, probed);
        }

        var fromEnv = Environment.GetEnvironmentVariable(PathEnvVar);
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            var full = Path.GetFullPath(fromEnv);
            probed.Add(full);
            if (File.Exists(full)) return (full, probed);
        }

        // Layouts this solution actually ships in: side-by-side source tree, published output
        // next to the ConfigUI, and the two conventional install roots.
        var root = _env.ContentRootPath;
        var candidates = new[]
        {
            Path.Combine(root, "..", "Maximus.Reporting.Desktop", "appsettings.json"),
            Path.Combine(root, "..", "..", "src", "Maximus.Reporting.Desktop", "appsettings.json"),
            Path.Combine(root, "..", "..", "..", "src", "Maximus.Reporting.Desktop", "appsettings.json"),
            Path.Combine(root, "..", "Reporting", "appsettings.json"),
            Path.Combine(root, "Reporting", "appsettings.json"),
            @"C:\CCS\Reporting\appsettings.json",
            @"C:\Program Files\CCS\Reporting\appsettings.json"
        };

        foreach (var candidate in candidates)
        {
            string full;
            try { full = Path.GetFullPath(candidate); }
            catch { continue; }

            probed.Add(full);
            if (File.Exists(full)) return (full, probed);
        }

        return (null, probed);
    }

    // =====================================================================================
    //  Reading
    // =====================================================================================

    public DesktopSettingsModel Load(string? requestedPath)
    {
        var (path, probed) = Resolve(requestedPath);

        var model = new DesktopSettingsModel
        {
            FilePath = path ?? string.Empty,
            ProbedPaths = probed,
            FileExists = path is not null && File.Exists(path)
        };

        if (!model.FileExists) return model;

        try
        {
            model.LastWriteUtc = new DateTimeOffset(File.GetLastWriteTimeUtc(path!), TimeSpan.Zero);
            model.Backups = ListBackups(path!);

            var root = ReadRoot(path!);
            var ccs = root["Ccs"] as JsonObject ?? new JsonObject();

            ReadDatabase(ccs["Database"] as JsonObject, model.Database);
            ReadAudit(ccs["AuditDatabase"] as JsonObject, model.Audit);
            ReadReporting(ccs["Reporting"] as JsonObject, model.Reporting);

            model.Warnings.AddRange(Validate(model));
        }
        catch (JsonException ex)
        {
            model.Warnings.Add($"The file is not valid JSON and could not be read: {ex.Message}. " +
                               "Saving from this page would overwrite it — fix the file by hand first.");
            model.FileExists = false;
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to read desktop settings from {Path}", path);
            model.Warnings.Add($"Could not read the file: {ex.Message}");
            model.FileExists = false;
        }

        return model;
    }

    private static JsonObject ReadRoot(string path)
    {
        var text = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(text)) return new JsonObject();

        // The same leniency the .NET configuration provider applies, so a file that the desktop
        // app loads happily does not fail to load here over a trailing comma.
        var node = JsonNode.Parse(text, nodeOptions: null, documentOptions: new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        });

        return node as JsonObject ?? new JsonObject();
    }

    private static void ReadDatabase(JsonObject? o, DesktopDatabaseSection s)
    {
        if (o is null) return;
        s.Provider = Str(o, "Provider", s.Provider);
        s.ConnectionString = Str(o, "ConnectionString", s.ConnectionString);
        s.CommandTimeoutSeconds = (int)(Num(o, "CommandTimeoutSeconds") ?? s.CommandTimeoutSeconds);
        s.AlarmOffsetMinutes = (int)(Num(o, "AlarmOffsetMinutes") ?? s.AlarmOffsetMinutes);
        s.AlarmsQuery = Str(o, "AlarmsQuery", s.AlarmsQuery);
        s.TrendOffsetMinutes = (int)(Num(o, "TrendOffsetMinutes") ?? s.TrendOffsetMinutes);
        s.TrendsQuery = Str(o, "TrendsQuery", s.TrendsQuery);
        s.MaxTrendRows = (int)(Num(o, "MaxTrendRows") ?? s.MaxTrendRows);
        s.MaxTrendSeries = (int)(Num(o, "MaxTrendSeries") ?? s.MaxTrendSeries);
        s.TrendTagOrderText = ArrayToText(o["TrendTagOrder"] as JsonArray);
    }

    private static void ReadAudit(JsonObject? o, DesktopAuditSection s)
    {
        if (o is null) return;
        s.Enabled = Flag(o, "Enabled") ?? s.Enabled;
        s.Provider = Str(o, "Provider", s.Provider);
        s.ConnectionString = Str(o, "ConnectionString", s.ConnectionString);
        s.CommandTimeoutSeconds = (int)(Num(o, "CommandTimeoutSeconds") ?? s.CommandTimeoutSeconds);
        s.UtcOffsetMinutes = (int)(Num(o, "UtcOffsetMinutes") ?? s.UtcOffsetMinutes);
        s.AuditQuery = Str(o, "AuditQuery", s.AuditQuery);
        s.AlarmsQuery = Str(o, "AlarmsQuery", s.AlarmsQuery);
        s.TrendsQuery = Str(o, "TrendsQuery", s.TrendsQuery);
        s.MaxTrendRows = (int)(Num(o, "MaxTrendRows") ?? s.MaxTrendRows);
    }

    private static void ReadReporting(JsonObject? o, DesktopReportingSection s)
    {
        if (o is null) return;

        s.CompanyName = Str(o, "CompanyName", s.CompanyName);
        s.SiteName = Str(o, "SiteName", s.SiteName);
        s.SystemName = Str(o, "SystemName", s.SystemName);
        s.LogoPath = Str(o, "LogoPath", string.Empty);

        s.EquipmentNamesText = DictToText(o["EquipmentNameByRecipeType"] as JsonObject);
        s.DefaultEquipmentName = Str(o, "DefaultEquipmentName", s.DefaultEquipmentName);
        s.MachineModel = Str(o, "MachineModel", s.MachineModel);
        s.SerialNumber = Str(o, "SerialNumber", s.SerialNumber);
        s.PageHeaderModelCaption = Str(o, "PageHeaderModelCaption", s.PageHeaderModelCaption);

        s.PrintCoverPage = Flag(o, "PrintCoverPage") ?? s.PrintCoverPage;
        s.ShowEmptySections = Flag(o, "ShowEmptySections") ?? s.ShowEmptySections;
        s.NoDataText = Str(o, "NoDataText", s.NoDataText);
        s.PageBreakBeforeAlarms = Flag(o, "PageBreakBeforeAlarms") ?? s.PageBreakBeforeAlarms;
        s.PageBreakBeforeAudit = Flag(o, "PageBreakBeforeAudit") ?? s.PageBreakBeforeAudit;
        s.PageBreakBeforeSetpoints = Flag(o, "PageBreakBeforeSetpoints") ?? s.PageBreakBeforeSetpoints;
        s.ShowTrendCharts = Flag(o, "ShowTrendCharts") ?? s.ShowTrendCharts;
        s.TrendChartHeight = (float)(Num(o, "TrendChartHeight") ?? s.TrendChartHeight);

        s.TagDescriptionsText = DictToText(o["TagDescriptions"] as JsonObject);

        s.TemperatureUnits = Str(o, "TemperatureUnits", s.TemperatureUnits);
        s.PressureUnits = Str(o, "PressureUnits", s.PressureUnits);
        s.FlowUnits = Str(o, "FlowUnits", s.FlowUnits);
        s.DurationUnits = Str(o, "DurationUnits", s.DurationUnits);
        s.SetpointColumnsPerRow = (int)(Num(o, "SetpointColumnsPerRow") ?? s.SetpointColumnsPerRow);

        s.DateFormat = Str(o, "DateFormat", s.DateFormat);
        s.TimeFormat = Str(o, "TimeFormat", s.TimeFormat);
        s.DateTimeFormat = Str(o, "DateTimeFormat", s.DateTimeFormat);
        s.NumberFormat = Str(o, "NumberFormat", s.NumberFormat);

        s.Skin = Str(o, "Skin", s.Skin);
        s.TemplateDirectory = Str(o, "TemplateDirectory", s.TemplateDirectory);
        s.ExportDirectory = Str(o, "ExportDirectory", s.ExportDirectory);
        s.DataSetDirectory = Str(o, "DataSetDirectory", s.DataSetDirectory);
        s.ExportDataSetOnGenerate = Flag(o, "ExportDataSetOnGenerate") ?? s.ExportDataSetOnGenerate;
        s.PageSize = Str(o, "PageSize", s.PageSize);

        s.RequireSignOff = Flag(o, "RequireSignOff") ?? s.RequireSignOff;
        s.DraftWatermarkUntilApproved = Flag(o, "DraftWatermarkUntilApproved") ?? s.DraftWatermarkUntilApproved;

        s.ShowLogoInPageHeader = Flag(o, "ShowLogoInPageHeader") ?? s.ShowLogoInPageHeader;
        s.LogoHeaderHeight = (float)(Num(o, "LogoHeaderHeight") ?? s.LogoHeaderHeight);
        s.LogoHeaderWidth = (float)(Num(o, "LogoHeaderWidth") ?? s.LogoHeaderWidth);
        s.LogoCoverHeight = (float)(Num(o, "LogoCoverHeight") ?? s.LogoCoverHeight);
        s.LogoCoverWidth = (float)(Num(o, "LogoCoverWidth") ?? s.LogoCoverWidth);
    }

    // =====================================================================================
    //  Validation
    // =====================================================================================

    /// <summary>
    /// Hard errors — a save is refused while any of these stand. Returned as
    /// (field, message) so the controller can attach them to the right input.
    /// </summary>
    public List<(string Field, string Message)> ValidateForSave(DesktopSettingsModel m)
    {
        var errors = new List<(string Field, string Message)>();

        if (string.IsNullOrWhiteSpace(m.FilePath))
            errors.Add((nameof(m.FilePath), "A path to the desktop appsettings.json is required."));
        else
        {
            var name = Path.GetFileName(m.FilePath);
            if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                errors.Add((nameof(m.FilePath), "The target must be a .json file."));
            else if (!name.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase))
                errors.Add((nameof(m.FilePath),
                    "The file name must start with 'appsettings' — this page will not write anywhere else."));

            var dir = Path.GetDirectoryName(Path.GetFullPath(m.FilePath));
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                errors.Add((nameof(m.FilePath), $"The folder '{dir}' does not exist."));
        }

        AddQueryErrors(errors, "Database.AlarmsQuery", m.Database.AlarmsQuery);
        AddQueryErrors(errors, "Database.TrendsQuery", m.Database.TrendsQuery);
        AddQueryErrors(errors, "Audit.AuditQuery", m.Audit.AuditQuery);
        AddQueryErrors(errors, "Audit.AlarmsQuery", m.Audit.AlarmsQuery);
        AddQueryErrors(errors, "Audit.TrendsQuery", m.Audit.TrendsQuery);

        if (m.Database.MaxTrendRows < 0)
            errors.Add(("Database.MaxTrendRows", "Max trend rows cannot be negative."));
        if (m.Database.MaxTrendSeries < 0)
            errors.Add(("Database.MaxTrendSeries", "Max trend series cannot be negative."));
        if (m.Reporting.SetpointColumnsPerRow is < 1 or > 10)
            errors.Add(("Reporting.SetpointColumnsPerRow", "Setpoint columns per row must be between 1 and 10."));
        if (m.Reporting.TrendChartHeight <= 0)
            errors.Add(("Reporting.TrendChartHeight", "Trend chart height must be greater than zero."));

        foreach (var (field, text) in new[]
                 {
                     ("Reporting.DateFormat", m.Reporting.DateFormat),
                     ("Reporting.TimeFormat", m.Reporting.TimeFormat),
                     ("Reporting.DateTimeFormat", m.Reporting.DateTimeFormat)
                 })
        {
            if (string.IsNullOrWhiteSpace(text)) continue;
            try { _ = DateTimeOffset.Now.ToString(text, CultureInfo.InvariantCulture); }
            catch (FormatException) { errors.Add((field, $"'{text}' is not a valid .NET date/time format string.")); }
        }

        if (!string.IsNullOrWhiteSpace(m.Reporting.NumberFormat))
        {
            try { _ = (1234.5).ToString(m.Reporting.NumberFormat, CultureInfo.InvariantCulture); }
            catch (FormatException) { errors.Add(("Reporting.NumberFormat", "Not a valid .NET numeric format string.")); }
        }

        if (m.Audit.Enabled && string.IsNullOrWhiteSpace(m.Audit.ConnectionString))
            errors.Add(("Audit.ConnectionString",
                "The audit database is enabled but has no connection string. Disable it, or supply one."));

        return errors;
    }

    private static void AddQueryErrors(List<(string Field, string Message)> errors, string field, string? sql)
    {
        if (string.IsNullOrWhiteSpace(sql)) return;   // blank = section simply stays empty

        var trimmed = sql.TrimStart();
        if (!trimmed.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("WITH", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add((field, "A report query must begin with SELECT or WITH."));
        }

        foreach (var verb in ForbiddenVerbs)
        {
            if (Regex.IsMatch(sql, $@"\b{Regex.Escape(verb)}\b", RegexOptions.IgnoreCase))
            {
                errors.Add((field, $"'{verb}' is not allowed in a report query — this runs read-only " +
                                   "against the production database."));
                break;
            }
        }

        foreach (Match match in ParameterPattern.Matches(sql))
        {
            var name = match.Groups[1].Value;
            if (!AllowedParameters.Contains(name))
            {
                errors.Add((field, $"@{name} is not a parameter the reporting head binds. " +
                                   $"Allowed: {string.Join(", ", AllowedParameters.Select(p => "@" + p))}."));
                break;
            }
        }
    }

    /// <summary>Non-fatal observations shown above the form.</summary>
    public List<string> Validate(DesktopSettingsModel m)
    {
        var warnings = new List<string>();

        void RequireAliases(string what, string? sql, params string[] aliases)
        {
            if (string.IsNullOrWhiteSpace(sql)) return;
            var missing = aliases
                .Where(a => !sql.Contains($"[{a}]", StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (missing.Count > 0)
                warnings.Add($"{what} does not project [{string.Join("], [", missing)}] — " +
                             "those columns will print blank.");
        }

        RequireAliases("The batch alarms query", m.Database.AlarmsQuery,
            "Date", "Time", "Type", "Status", "Message text");
        RequireAliases("The batch trends query", m.Database.TrendsQuery,
            "Tag", "Time", "Value");
        RequireAliases("The audit trail query", m.Audit.AuditQuery,
            "Date", "Time", "Event", "Old Value", "New Value", "User");

        if (!string.IsNullOrWhiteSpace(m.Database.TrendsQuery)
            && m.Database.TrendsQuery.Contains("TOP", StringComparison.OrdinalIgnoreCase)
            && !m.Database.TrendsQuery.Contains("@MaxRows", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add("The trends query uses a literal TOP rather than TOP (@MaxRows), so the " +
                         "'Max trend rows' setting below has no effect on it.");
        }

        if (m.Audit.Enabled && m.Audit.UtcOffsetMinutes == 0)
        {
            warnings.Add("The audit database offset is 0. cl_traildata stores UTC, so on an IST site " +
                         "this shifts every audit entry by 5½ hours — the expected value is -330.");
        }

        if (m.Database.AlarmOffsetMinutes != 0)
        {
            warnings.Add("The alarm offset is not 0. AlarmHistory is written by this platform on the " +
                         "operator's local clock, so a non-zero offset will drop alarms out of the " +
                         "batch window unless you have repointed the query at a UTC archive.");
        }

        if (m.Reporting.RequireSignOff && !m.Reporting.DraftWatermarkUntilApproved)
        {
            warnings.Add("Sign-off is required but the DRAFT watermark is off, so an unapproved report " +
                         "prints looking identical to an approved one.");
        }

        if (!string.IsNullOrWhiteSpace(m.Reporting.LogoPath) && !File.Exists(m.Reporting.LogoPath))
            warnings.Add($"The logo file '{m.Reporting.LogoPath}' was not found from this machine. " +
                         "If the path is local to the reporting PC, ignore this.");

        return warnings;
    }

    // =====================================================================================
    //  Writing
    // =====================================================================================

    /// <summary>
    /// Writes the edited values back, preserving every key this page does not own. Returns the
    /// backup path that was taken first.
    /// </summary>
    public string? Save(DesktopSettingsModel m, string user)
    {
        var path = Path.GetFullPath(m.FilePath);
        if (!IsAllowedSettingsPath(path))
            throw new UnauthorizedAccessException($"Path '{path}' is outside permitted CCS reporting settings directories.");

        var root = File.Exists(path) ? ReadRoot(path) : new JsonObject();
        var ccs = SectionOf(root, "Ccs");

        WriteDatabase(SectionOf(ccs, "Database"), m.Database);
        WriteAudit(SectionOf(ccs, "AuditDatabase"), m.Audit);
        WriteReporting(SectionOf(ccs, "Reporting"), m.Reporting);

        var json = root.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });

        var backup = File.Exists(path) ? Backup(path) : null;
        WriteAtomic(path, json);
        PruneBackups(path);

        _log.LogInformation("{User} saved the reporting desktop settings to {Path} (backup: {Backup}).",
            user, path, backup ?? "none — new file");

        return backup;
    }

    private static void WriteDatabase(JsonObject o, DesktopDatabaseSection s)
    {
        o["Provider"] = s.Provider;
        o["ConnectionString"] = s.ConnectionString;
        o["CommandTimeoutSeconds"] = s.CommandTimeoutSeconds;
        o["AlarmOffsetMinutes"] = s.AlarmOffsetMinutes;
        o["AlarmsQuery"] = Collapse(s.AlarmsQuery);
        o["TrendOffsetMinutes"] = s.TrendOffsetMinutes;
        o["TrendsQuery"] = Collapse(s.TrendsQuery);
        o["MaxTrendRows"] = s.MaxTrendRows;
        o["MaxTrendSeries"] = s.MaxTrendSeries;
        o["TrendTagOrder"] = TextToArray(s.TrendTagOrderText);
    }

    private static void WriteAudit(JsonObject o, DesktopAuditSection s)
    {
        o["Enabled"] = s.Enabled;
        o["Provider"] = s.Provider;
        o["ConnectionString"] = s.ConnectionString;
        o["CommandTimeoutSeconds"] = s.CommandTimeoutSeconds;
        o["UtcOffsetMinutes"] = s.UtcOffsetMinutes;
        o["AuditQuery"] = Collapse(s.AuditQuery);
        o["AlarmsQuery"] = Collapse(s.AlarmsQuery);
        o["TrendsQuery"] = Collapse(s.TrendsQuery);
        o["MaxTrendRows"] = s.MaxTrendRows;
    }

    private static void WriteReporting(JsonObject o, DesktopReportingSection s)
    {
        o["CompanyName"] = s.CompanyName;
        o["SiteName"] = s.SiteName;
        o["SystemName"] = s.SystemName;

        // Written as a real JSON null rather than "" so ReportingOptions.LogoPath stays null and
        // the cover page skips the image block instead of trying to load an empty path.
        if (string.IsNullOrWhiteSpace(s.LogoPath)) o["LogoPath"] = null;
        else o["LogoPath"] = s.LogoPath;

        o["EquipmentNameByRecipeType"] = TextToDict(s.EquipmentNamesText);
        o["DefaultEquipmentName"] = s.DefaultEquipmentName;
        o["MachineModel"] = s.MachineModel;
        o["SerialNumber"] = s.SerialNumber;
        o["PageHeaderModelCaption"] = s.PageHeaderModelCaption;

        o["PrintCoverPage"] = s.PrintCoverPage;
        o["ShowEmptySections"] = s.ShowEmptySections;
        o["NoDataText"] = s.NoDataText;
        o["PageBreakBeforeAlarms"] = s.PageBreakBeforeAlarms;
        o["PageBreakBeforeAudit"] = s.PageBreakBeforeAudit;
        o["PageBreakBeforeSetpoints"] = s.PageBreakBeforeSetpoints;
        o["ShowTrendCharts"] = s.ShowTrendCharts;
        o["TrendChartHeight"] = s.TrendChartHeight;

        o["TagDescriptions"] = TextToDict(s.TagDescriptionsText);

        o["TemperatureUnits"] = s.TemperatureUnits;
        o["PressureUnits"] = s.PressureUnits;
        o["FlowUnits"] = s.FlowUnits;
        o["DurationUnits"] = s.DurationUnits;
        o["SetpointColumnsPerRow"] = s.SetpointColumnsPerRow;

        o["DateFormat"] = s.DateFormat;
        o["TimeFormat"] = s.TimeFormat;
        o["DateTimeFormat"] = s.DateTimeFormat;
        o["NumberFormat"] = s.NumberFormat;

        o["Skin"] = s.Skin;
        o["TemplateDirectory"] = s.TemplateDirectory;
        o["ExportDirectory"] = s.ExportDirectory;
        o["DataSetDirectory"] = s.DataSetDirectory;
        o["ExportDataSetOnGenerate"] = s.ExportDataSetOnGenerate;
        o["PageSize"] = s.PageSize;

        o["RequireSignOff"] = s.RequireSignOff;
        o["DraftWatermarkUntilApproved"] = s.DraftWatermarkUntilApproved;

        o["ShowLogoInPageHeader"] = s.ShowLogoInPageHeader;
        o["LogoHeaderHeight"] = s.LogoHeaderHeight;
        o["LogoHeaderWidth"] = s.LogoHeaderWidth;
        o["LogoCoverHeight"] = s.LogoCoverHeight;
        o["LogoCoverWidth"] = s.LogoCoverWidth;
    }

    private static void WriteAtomic(string path, string json)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        if (File.Exists(path))
        {
            // File.Replace keeps the original's ACLs, which matters on a locked-down GMP host
            // where the reporting service account has read rights granted explicitly.
            File.Replace(tmp, path, destinationBackupFileName: null, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(tmp, path);
        }
    }

    private static string Backup(string path)
    {
        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var backup = Path.Combine(dir, $"{name}.backup-{stamp}{ext}");

        File.Copy(path, backup, overwrite: true);
        return backup;
    }

    public List<string> ListBackups(string path)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return new List<string>();

            var name = Path.GetFileNameWithoutExtension(path);
            var ext = Path.GetExtension(path);

            return Directory.GetFiles(dir, $"{name}.backup-*{ext}")
                .OrderByDescending(f => f, StringComparer.Ordinal)
                .Take(KeepBackups)
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    private void PruneBackups(string path)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (string.IsNullOrWhiteSpace(dir)) return;

            var name = Path.GetFileNameWithoutExtension(path);
            var ext = Path.GetExtension(path);

            var stale = Directory.GetFiles(dir, $"{name}.backup-*{ext}")
                .OrderByDescending(f => f, StringComparer.Ordinal)
                .Skip(KeepBackups);

            foreach (var f in stale) File.Delete(f);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not prune old backups next to {Path}.", path);
        }
    }

    /// <summary>Restores a previously written backup over the live file (taking a backup first).</summary>
    public void Restore(string livePath, string backupPath, string user)
    {
        var live = Path.GetFullPath(livePath);
        var backup = Path.GetFullPath(backupPath);

        var dir = Path.GetDirectoryName(live);
        if (dir is null || !backup.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("A backup can only be restored from the same folder as the live file.");

        if (!File.Exists(backup))
            throw new FileNotFoundException("That backup no longer exists.", backup);

        // Parse it before installing it: restoring a corrupt file would stop the desktop app
        // starting, and the operator would have no obvious way back.
        var text = File.ReadAllText(backup);
        _ = JsonNode.Parse(text, nodeOptions: null, documentOptions: new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        });

        if (File.Exists(live)) Backup(live);
        WriteAtomic(live, text);
        PruneBackups(live);

        _log.LogWarning("{User} restored {Backup} over {Live}.", user, backup, live);
    }

    // =====================================================================================
    //  JSON helpers
    // =====================================================================================

    private static JsonObject SectionOf(JsonObject parent, string name)
    {
        if (parent[name] is JsonObject existing) return existing;
        var created = new JsonObject();
        parent[name] = created;
        return created;
    }

    private static string Str(JsonObject o, string key, string fallback)
    {
        if (o[key] is not JsonValue v) return fallback;
        if (v.TryGetValue<string>(out var s)) return s ?? fallback;
        return v.ToString();
    }

    private static double? Num(JsonObject o, string key)
    {
        if (o[key] is not JsonValue v) return null;
        if (v.TryGetValue<double>(out var d)) return d;
        if (v.TryGetValue<string>(out var s)
            && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return null;
    }

    private static bool? Flag(JsonObject o, string key)
    {
        if (o[key] is not JsonValue v) return null;
        if (v.TryGetValue<bool>(out var b)) return b;
        if (v.TryGetValue<string>(out var s) && bool.TryParse(s, out var parsed)) return parsed;
        return null;
    }

    private static string DictToText(JsonObject? o)
    {
        if (o is null) return string.Empty;
        var sb = new StringBuilder();
        foreach (var kv in o)
            sb.AppendLine($"{kv.Key}={kv.Value?.ToString() ?? string.Empty}");
        return sb.ToString().TrimEnd();
    }

    private static JsonObject TextToDict(string? text)
    {
        var o = new JsonObject();
        if (string.IsNullOrWhiteSpace(text)) return o;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim().TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith('#')) continue;

            var i = line.IndexOf('=');
            if (i <= 0) continue;                       // no key, or "=value" — skip silently

            var key = line[..i].Trim();
            var value = line[(i + 1)..].Trim();
            if (key.Length == 0) continue;

            o[key] = value;                             // last one wins, as in a .NET dictionary
        }
        return o;
    }

    private static string ArrayToText(JsonArray? a)
    {
        if (a is null) return string.Empty;
        return string.Join(Environment.NewLine,
            a.Select(n => n?.ToString() ?? string.Empty).Where(s => s.Length > 0));
    }

    private static JsonArray TextToArray(string? text)
    {
        var a = new JsonArray();
        if (string.IsNullOrWhiteSpace(text)) return a;

        // Tolerate both "one per line" and comma-separated, because operators paste both.
        foreach (var item in text.Split(new[] { '\n', '\r', ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var t = item.Trim();
            if (t.Length > 0) a.Add(t);
        }
        return a;
    }

    /// <summary>
    /// Flattens a multi-line SQL string into one line. The textareas let an engineer format a
    /// query readably, but embedded newlines become <c>\r\n</c> escapes in the JSON, which makes
    /// the file painful to diff and to hand-edit. SQL does not care.
    /// </summary>
    private static string Collapse(string? sql)
    {
        if (string.IsNullOrWhiteSpace(sql)) return string.Empty;
        return Regex.Replace(sql.Trim(), @"\s+", " ");
    }
}
