using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Maximus.Auth.Core.Models;

namespace Maximus.Auth.WinCC.Configuration;

public sealed class AuthConfig
{
    public DatabaseOptions Database { get; set; } = new();
    public WinCcAuditOptions AuditDatabase { get; set; } = new();
    public WinCcOptions WinCC { get; set; } = new();
    public SecurityOptions Security { get; set; } = new();

    public sealed class DatabaseOptions
    {
        public string ConnectionString { get; set; } = "Server=localhost;Database=CCS_720;Integrated Security=True;TrustServerCertificate=True;";
        public int CommandTimeoutSeconds { get; set; } = 30;
    }

    public sealed class WinCcOptions
    {
        public string Station { get; set; } = Environment.MachineName;
        public int AutoLogoutMinutes { get; set; } = 15;
        public bool SyncWinCcTags { get; set; } = true;
        public int LoginDialogAutoCloseSeconds { get; set; } = 60;
        public bool AutoCloseOnLogin { get; set; } = true;
        public string LoginScreenItemName { get; set; } = "Login";
        public string LoginScreenName { get; set; } = "0_Main_overview";
    }

    public sealed class SecurityOptions
    {
        public int DefaultGroupId { get; set; } = 1;
        public bool RequireCurrentPasswordOnChange { get; set; } = true;
        public string HashAlgorithm { get; set; } = "CAPICOM_SHA1";
    }
}

public static class AuthIniConfigReader
{
    public static string ResolveConfigPath(string? explicitPath = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
            return Path.GetFullPath(explicitPath);

        // 1. Check environment variable
        var envPath = Environment.GetEnvironmentVariable("CCS_AUTH_INI");
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
            return Path.GetFullPath(envPath);

        // 2. Current AppDomain / DLL BaseDirectory
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var cand1 = Path.Combine(baseDir, "Maximus.Auth.WinCC.ini");
        if (File.Exists(cand1)) return cand1;

        // 3. Parent / WinCC project bin folder
        var parentDir = Directory.GetParent(baseDir)?.FullName;
        if (!string.IsNullOrEmpty(parentDir))
        {
            var cand2 = Path.Combine(parentDir, "bin", "Maximus.Auth.WinCC.ini");
            if (File.Exists(cand2)) return cand2;
            var cand3 = Path.Combine(parentDir, "Maximus.Auth.WinCC.ini");
            if (File.Exists(cand3)) return cand3;
        }

        // 4. Fallback beside Reporting INI if present
        var reportingIni = Path.Combine(baseDir, "Maximus.Reporting.WinCC.ini");
        if (File.Exists(reportingIni))
        {
            var authBeside = Path.Combine(Path.GetDirectoryName(reportingIni)!, "Maximus.Auth.WinCC.ini");
            if (File.Exists(authBeside)) return authBeside;
        }

        // Default fallback to cand1
        return cand1;
    }

    public static AuthConfig Load(string? filePath = null)
    {
        var path = ResolveConfigPath(filePath);
        var config = new AuthConfig();
        if (!File.Exists(path))
            return config;

        var sections = ParseIniFile(path);

        string Read(string section, string key, string fallback = "")
        {
            if (sections.TryGetValue(section, out var keys) && keys.TryGetValue(key, out var val))
                return val;
            return fallback;
        }

        int ReadInt(string section, string key, int fallback)
        {
            var str = Read(section, key, fallback.ToString());
            return int.TryParse(str, out var v) ? v : fallback;
        }

        bool ReadBool(string section, string key, bool fallback)
        {
            var str = Read(section, key, fallback.ToString());
            return bool.TryParse(str, out var v) ? v : fallback;
        }

        // [Database]
        var conn = ResolveSecret(Read("Database", "ConnectionString", ""));
        if (!string.IsNullOrWhiteSpace(conn))
            config.Database.ConnectionString = conn;
        config.Database.CommandTimeoutSeconds = ReadInt("Database", "CommandTimeoutSeconds", 30);

        // [AuditDatabase] — WinCC CL_TRAILDATA Table Integration
        config.AuditDatabase.Enabled = ReadBool("AuditDatabase", "Enabled", true);
        var auditConn = ResolveSecret(Read("AuditDatabase", "ConnectionString", ""));
        if (string.IsNullOrWhiteSpace(auditConn))
        {
            // If empty in [AuditDatabase], check [Audit] section (same as Maximus.Reporting.WinCC.ini)
            auditConn = ResolveSecret(Read("Audit", "ConnectionString", ""));
        }

        if (!string.IsNullOrWhiteSpace(auditConn))
            config.AuditDatabase.ConnectionString = auditConn;

        config.AuditDatabase.Provider = Read("AuditDatabase", "Provider", Read("Audit", "Provider", "SqlServer"));
        config.AuditDatabase.TableName = Read("AuditDatabase", "TableName", "CL_TRAILDATA");
        config.AuditDatabase.ProjectId = Read("AuditDatabase", "ProjectID", "CF88CFB9-B13F-47E7-84AE-79BA0ACA02C1");
        config.AuditDatabase.ProjectName = Read("AuditDatabase", "ProjectName", "CCS720");

        var tzStr = Read("AuditDatabase", "TimeZoneOffset", "");
        if (float.TryParse(tzStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var tzVal))
        {
            config.AuditDatabase.TimeZoneOffset = tzVal;
            config.AuditDatabase.TimeZoneOffsetMinutes = (int)(tzVal * 60f);
        }
        else
        {
            var tzOffset = ReadInt("AuditDatabase", "TimeZoneOffsetMinutes", ReadInt("Audit", "UtcOffsetMinutes", 330));
            config.AuditDatabase.TimeZoneOffsetMinutes = tzOffset;
            config.AuditDatabase.TimeZoneOffset = Math.Abs(tzOffset) > 24 ? (Math.Abs(tzOffset) / 60.0f) : Math.Abs(tzOffset);
        }

        // [WinCC]
        var station = Read("WinCC", "Station", Read("AuditDatabase", "Station", "CCS720"));
        config.WinCC.Station = string.IsNullOrWhiteSpace(station) ? "CCS720" : station;
        config.AuditDatabase.StationName = config.WinCC.Station;
        config.WinCC.AutoLogoutMinutes = ReadInt("WinCC", "AutoLogoutMinutes", 15);
        config.WinCC.SyncWinCcTags = ReadBool("WinCC", "SyncWinCcTags", true);
        config.WinCC.LoginDialogAutoCloseSeconds = ReadInt("WinCC", "LoginDialogAutoCloseSeconds", 60);
        config.WinCC.AutoCloseOnLogin = ReadBool("WinCC", "AutoCloseOnLogin", true);
        config.WinCC.LoginScreenItemName = Read("WinCC", "LoginScreenItemName", "Login");
        config.WinCC.LoginScreenName = Read("WinCC", "LoginScreenName", "0_Main_overview");

        // [Security]
        config.Security.DefaultGroupId = ReadInt("Security", "DefaultGroupId", 1);
        config.Security.RequireCurrentPasswordOnChange = ReadBool("Security", "RequireCurrentPasswordOnChange", true);
        config.Security.HashAlgorithm = Read("Security", "HashAlgorithm", "CAPICOM_SHA1");

        return config;
    }

    private static string ResolveSecret(string value)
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

        // Also resolve inline Password=dpapi:...; or Password=env:...; inside SQL connection strings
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

    private static Dictionary<string, Dictionary<string, string>> ParseIniFile(string path)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var currentSection = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        result[""] = currentSection;

        foreach (var rawLine in File.ReadAllLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#"))
                continue;

            if (line.StartsWith("[") && line.EndsWith("]"))
            {
                var sectionName = line.Substring(1, line.Length - 2).Trim();
                if (!result.TryGetValue(sectionName, out currentSection))
                {
                    currentSection = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    result[sectionName] = currentSection;
                }
                continue;
            }

            var eqIdx = line.IndexOf('=');
            if (eqIdx > 0)
            {
                var key = line.Substring(0, eqIdx).Trim();
                var val = line.Substring(eqIdx + 1).Trim();

                if (val.Length >= 2 &&
                    ((val.StartsWith("\"") && val.EndsWith("\"")) ||
                     (val.StartsWith("'") && val.EndsWith("'"))))
                {
                    val = val.Substring(1, val.Length - 2).Trim();
                }

                currentSection[key] = val;
            }
        }

        return result;
    }
}
