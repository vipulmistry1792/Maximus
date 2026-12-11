using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Packaging
{
    public sealed class MaxPackageManifest
    {
        public string PackageVersion { get; set; } = "1.0";
        public DateTimeOffset ExportedAtUtc { get; set; } = DateTimeOffset.UtcNow;
        public string ExportedBy { get; set; } = Environment.UserName;
        public string ProfileName { get; set; } = "Default";
        public int DataSourceCount { get; set; }
        public int ReportCount { get; set; }
        public int TemplateCount { get; set; }
        public int RepxCount { get; set; }
        public int DashboardCount { get; set; }
    }

    public sealed class MaxPackageImportResult
    {
        public MaxPackageManifest Manifest { get; set; } = new();
        public UnifiedReportingConfig Config { get; set; } = new();
        public List<ReportTemplateModel> Templates { get; set; } = new();
        public List<DashboardDefinition> Dashboards { get; set; } = new();
        public List<string> ImportedRepxFiles { get; set; } = new();
    }

    /// <summary>
    /// Exports and imports portable <c>.maxpkg</c> (.zip) customer configuration bundles
    /// containing sanitized DataSources, ReportDefinitions, Templates, Dashboards, and <c>.repx</c> files.
    /// </summary>
    public static class PackageBundleService
    {
        private static readonly Regex SecretPairRegex = new(
            @"(Password|Pwd|Secret|Token|ApiKey)\s*=\s*[^;]*",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static byte[] ExportPackage(
            UnifiedReportingConfig config,
            IEnumerable<ReportTemplateModel>? templates = null,
            IEnumerable<DashboardDefinition>? dashboards = null,
            string? repxDirectory = null,
            string? exportedBy = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            var sanitizedConfig = SanitizeConfig(config);
            var tplList = templates?.ToList() ?? new List<ReportTemplateModel>();
            var dashList = dashboards?.ToList() ?? new List<DashboardDefinition>();
            var repxFiles = (!string.IsNullOrWhiteSpace(repxDirectory) && Directory.Exists(repxDirectory))
                ? Directory.GetFiles(repxDirectory, "*.repx")
                : Array.Empty<string>();

            var manifest = new MaxPackageManifest
            {
                ExportedAtUtc = DateTimeOffset.UtcNow,
                ExportedBy = string.IsNullOrWhiteSpace(exportedBy) ? Environment.UserName : exportedBy!,
                ProfileName = sanitizedConfig.ProfileName,
                DataSourceCount = sanitizedConfig.DataSources.Count,
                ReportCount = sanitizedConfig.Reports.Count,
                TemplateCount = tplList.Count,
                RepxCount = repxFiles.Length,
                DashboardCount = dashList.Count
            };

            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                WriteJsonEntry(zip, "manifest.json", manifest);
                WriteJsonEntry(zip, "config/reporting-config.json", sanitizedConfig);

                foreach (var tpl in tplList)
                {
                    var key = string.IsNullOrWhiteSpace(tpl.TemplateKey) ? $"tpl_{tpl.Id}" : tpl.TemplateKey;
                    WriteJsonEntry(zip, $"templates/{key}.json", tpl);
                }

                foreach (var d in dashList)
                {
                    var key = string.IsNullOrWhiteSpace(d.DashboardKey) ? "dash" : d.DashboardKey;
                    WriteJsonEntry(zip, $"dashboards/{key}.json", d);
                }

                foreach (var repxPath in repxFiles)
                {
                    var entry = zip.CreateEntry($"repx/{Path.GetFileName(repxPath)}");
                    using var es = entry.Open();
                    using var fs = File.OpenRead(repxPath);
                    fs.CopyTo(es);
                }
            }

            return ms.ToArray();
        }

        public static MaxPackageImportResult ImportPackage(Stream packageStream, string? targetRepxDirectory = null)
        {
            if (packageStream == null) throw new ArgumentNullException(nameof(packageStream));
            var result = new MaxPackageImportResult();

            using var zip = new ZipArchive(packageStream, ZipArchiveMode.Read, leaveOpen: true);

            var manifestEntry = zip.GetEntry("manifest.json");
            if (manifestEntry != null)
                result.Manifest = ReadJsonEntry<MaxPackageManifest>(manifestEntry) ?? new MaxPackageManifest();

            var cfgEntry = zip.GetEntry("config/reporting-config.json");
            if (cfgEntry != null)
                result.Config = ReadJsonEntry<UnifiedReportingConfig>(cfgEntry) ?? new UnifiedReportingConfig();

            foreach (var entry in zip.Entries)
            {
                if (entry.FullName.StartsWith("templates/", StringComparison.OrdinalIgnoreCase) &&
                    entry.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    var tpl = ReadJsonEntry<ReportTemplateModel>(entry);
                    if (tpl != null) result.Templates.Add(tpl);
                }
                else if (entry.FullName.StartsWith("dashboards/", StringComparison.OrdinalIgnoreCase) &&
                         entry.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    var dash = ReadJsonEntry<DashboardDefinition>(entry);
                    if (dash != null) result.Dashboards.Add(dash);
                }
                else if (entry.FullName.StartsWith("repx/", StringComparison.OrdinalIgnoreCase) &&
                         entry.FullName.EndsWith(".repx", StringComparison.OrdinalIgnoreCase) &&
                         !string.IsNullOrWhiteSpace(targetRepxDirectory))
                {
                    if (!Directory.Exists(targetRepxDirectory!))
                        Directory.CreateDirectory(targetRepxDirectory!);
                    var fileName = Path.GetFileName(entry.FullName);
                    var dest = Path.Combine(targetRepxDirectory!, fileName);
                    using var es = entry.Open();
                    using var fs = File.Create(dest);
                    es.CopyTo(fs);
                    result.ImportedRepxFiles.Add(dest);
                }
            }

            return result;
        }

        public static UnifiedReportingConfig SanitizeConfig(UnifiedReportingConfig src)
        {
            var copy = new UnifiedReportingConfig
            {
                ProfileName = src.ProfileName,
                MachineCode = src.MachineCode,
                CompanyName = src.CompanyName,
                SiteName = src.SiteName,
                SystemName = src.SystemName,
                FooterText = src.FooterText,
                TemplateDirectory = src.TemplateDirectory,
                ExportDirectory = src.ExportDirectory,
                DataSetDirectory = src.DataSetDirectory,
                DateTimeFormat = src.DateTimeFormat,
                DateFormat = src.DateFormat,
                TimeFormat = src.TimeFormat,
                PageSize = src.PageSize,
                Orientation = src.Orientation,
                Reports = src.Reports.ToList(),
                HeaderFields = src.HeaderFields.ToList(),
                CustomQueries = new Dictionary<string, ReportDataBindingDef>(src.CustomQueries, StringComparer.OrdinalIgnoreCase)
            };

            foreach (var ds in src.DataSources)
            {
                var safeDs = new DataSourceDefinition
                {
                    DataSourceKey = ds.DataSourceKey,
                    DisplayName = ds.DisplayName,
                    ProviderType = ds.ProviderType,
                    ConnectionString = SanitizeConnectionString(ds.ConnectionString),
                    FailoverConnectionString = ds.FailoverConnectionString == null ? null : SanitizeConnectionString(ds.FailoverConnectionString),
                    UtcOffsetMinutes = ds.UtcOffsetMinutes,
                    CommandTimeoutSeconds = ds.CommandTimeoutSeconds,
                    IsReadOnly = ds.IsReadOnly,
                    IsActive = ds.IsActive
                };
                foreach (var kv in ds.Properties)
                {
                    safeDs.Properties[kv.Key] = kv.Key.IndexOf("Token", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                kv.Key.IndexOf("Key", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                kv.Key.IndexOf("Password", StringComparison.OrdinalIgnoreCase) >= 0
                        ? "***"
                        : kv.Value;
                }
                copy.DataSources.Add(safeDs);
            }

            return copy;
        }

        public static string SanitizeConnectionString(string? cs)
        {
            if (string.IsNullOrWhiteSpace(cs)) return string.Empty;
            return SecretPairRegex.Replace(cs!, "$1=***");
        }

        private static void WriteJsonEntry<T>(ZipArchive zip, string entryPath, T value)
        {
            var entry = zip.CreateEntry(entryPath);
            using var sw = new StreamWriter(entry.Open(), Encoding.UTF8);
            sw.Write(JsonHelper.Serialize(value));
        }

        private static T? ReadJsonEntry<T>(ZipArchiveEntry entry)
        {
            using var sr = new StreamReader(entry.Open(), Encoding.UTF8);
            return JsonHelper.Deserialize<T>(sr.ReadToEnd());
        }
    }
}
