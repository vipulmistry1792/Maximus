using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Reports
{
    /// <summary>
    /// Resolves dynamic tokens (<c>{Header.*}</c>, <c>{INI.*}</c>, <c>{Site.*}</c>,
    /// <c>{Report.*}</c>, <c>{Filter.*}</c>, and <c>Const:...</c>) for Cover Pages,
    /// Repeating Page Headers, Footers, and KeyValueGrids.
    /// </summary>
    public static class TokenResolver
    {
        private static readonly Regex TokenPattern = new(@"\{([A-Za-z0-9_.]+)(?::([^}]+))?\}", RegexOptions.Compiled);

        public static string Resolve(
            string? input,
            UniversalReportPayload payload,
            UnifiedReportingConfig? config = null,
            IDictionary<string, object?>? filters = null)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            if (input!.StartsWith("Const:", StringComparison.OrdinalIgnoreCase))
                return input.Substring("Const:".Length).Trim();

            return TokenPattern.Replace(input, match =>
            {
                var fullKey = match.Groups[1].Value;
                var format = match.Groups[2].Success ? match.Groups[2].Value : null;
                var val = ResolveKey(fullKey, payload, config, filters);
                return FormatValue(val, format, config?.DateTimeFormat);
            });
        }

        public static object? ResolveFieldOrToken(
            string sourceField,
            UniversalReportPayload payload,
            UnifiedReportingConfig? config = null)
        {
            if (string.IsNullOrWhiteSpace(sourceField)) return null;
            if (sourceField.StartsWith("Const:", StringComparison.OrdinalIgnoreCase))
                return sourceField.Substring("Const:".Length).Trim();
            if (sourceField.Contains("{"))
                return Resolve(sourceField, payload, config);
            if (payload.Raw.TryGetValue(sourceField, out var rawVal))
                return rawVal;

            return ResolveKey(sourceField, payload, config, null);
        }

        public static string FormatValue(object? value, string? format, string? defaultDateTimeFormat = null)
        {
            if (value == null || value is DBNull) return string.Empty;
            if (value is DateTime dt)
                return dt.ToString(string.IsNullOrWhiteSpace(format) ? (defaultDateTimeFormat ?? "dd-MMM-yyyy HH:mm:ss") : format, CultureInfo.InvariantCulture);
            if (value is DateTimeOffset dto)
                return dto.ToString(string.IsNullOrWhiteSpace(format) ? (defaultDateTimeFormat ?? "dd-MMM-yyyy HH:mm:ss") : format, CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(format) && value is IFormattable formattable)
                return formattable.ToString(format, CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static object? ResolveKey(
            string key,
            UniversalReportPayload payload,
            UnifiedReportingConfig? config,
            IDictionary<string, object?>? filters)
        {
            var dot = key.IndexOf('.');
            var prefix = dot > 0 ? key.Substring(0, dot) : string.Empty;
            var name = dot > 0 ? key.Substring(dot + 1) : key;

            if (prefix.Equals("Header", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(prefix))
            {
                if (payload.Raw.TryGetValue(name, out var rv)) return rv;
                switch (name.ToUpperInvariant())
                {
                    case "BATCHID":
                    case "BATCH_ID": return payload.BatchId;
                    case "LOTNO":
                    case "LOT_NO": return payload.LotNo;
                    case "MACHINE": return payload.Machine;
                    case "RECIPETYPE": return payload.RecipeType;
                    case "PRINTEDBY": return payload.PrintedBy;
                    case "PRINTEDON": return payload.PrintedOn;
                    case "CHECKEDBY": return payload.CheckedBy;
                    case "APPROVEDBY": return payload.ApprovedBy;
                }
            }

            if (prefix.Equals("Site", StringComparison.OrdinalIgnoreCase))
            {
                return name.ToUpperInvariant() switch
                {
                    "COMPANYNAME" => payload.SiteConfiguration?.CompanyName ?? config?.CompanyName,
                    "SITENAME" => payload.SiteConfiguration?.SiteName ?? config?.SiteName,
                    "SITECODE" => payload.SiteConfiguration?.SiteCode,
                    "FACILITYCODE" => payload.SiteConfiguration?.FacilityCode,
                    "FOOTERTEXT" => payload.SiteConfiguration?.FooterText ?? config?.FooterText,
                    _ => null
                };
            }

            if (prefix.Equals("INI", StringComparison.OrdinalIgnoreCase) && config != null)
            {
                return name.ToUpperInvariant() switch
                {
                    "COMPANYNAME" => config.CompanyName,
                    "SITENAME" => config.SiteName,
                    "SYSTEMNAME" => config.SystemName,
                    "MACHINECODE" or "MACHINE" => config.MachineCode,
                    "PROFILENAME" => config.ProfileName,
                    "FOOTERTEXT" => config.FooterText,
                    _ => null
                };
            }

            if (prefix.Equals("Report", StringComparison.OrdinalIgnoreCase))
            {
                return name.ToUpperInvariant() switch
                {
                    "REPORTKEY" => payload.ReportKey,
                    "DISPLAYNAME" or "TITLE" => payload.DisplayTitle,
                    "TEMPLATEKEY" => payload.Template?.TemplateKey ?? payload.TemplateKey,
                    "REVISION" => payload.Template?.Revision ?? 1,
                    _ => null
                };
            }

            if (prefix.Equals("Filter", StringComparison.OrdinalIgnoreCase))
            {
                if (filters != null && filters.TryGetValue(name, out var fv)) return fv;
                return name.ToUpperInvariant() switch
                {
                    "FROM" => payload.FromTime,
                    "TO" => payload.ToTime,
                    _ => null
                };
            }

            return null;
        }
    }
}
