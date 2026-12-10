using System.Globalization;
using Maximus.Core.Enums;

namespace Maximus.Infrastructure.Opc.Providers;

/// <summary>
/// Shared helper for parsing enterprise industrial endpoints (including primary/backup failover
/// hosts, scheme/port extraction, query options, and payload coercion).
/// </summary>
internal static class EndpointParser
{
    public sealed record HostPort(string Host, int Port);

    public sealed record ParsedEndpoint(
        string Scheme,
        string Host,
        int? Port,
        string Path,
        IReadOnlyDictionary<string, string> Query,
        IReadOnlyList<HostPort> FailoverEndpoints);

    public static ParsedEndpoint Parse(string endpointUrl, string defaultScheme, int defaultPort = 0)
    {
        if (string.IsNullOrWhiteSpace(endpointUrl))
            throw new ArgumentException("Endpoint URL cannot be empty.", nameof(endpointUrl));

        var raw = endpointUrl.Trim();
        var scheme = defaultScheme;
        var rest = raw;

        var schemeIdx = raw.IndexOf("://", StringComparison.Ordinal);
        if (schemeIdx > 0)
        {
            scheme = raw[..schemeIdx].Trim().ToLowerInvariant();
            rest = raw[(schemeIdx + 3)..];
        }

        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var qi = rest.IndexOf('?');
        if (qi >= 0)
        {
            var qStr = rest[(qi + 1)..];
            rest = rest[..qi];
            foreach (var pair in qStr.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                var k = Uri.UnescapeDataString(pair[..eq].Trim());
                var v = Uri.UnescapeDataString(pair[(eq + 1)..].Trim());
                query[k] = v;
            }
        }

        var path = "";
        var slashIdx = rest.IndexOf('/');
        if (slashIdx >= 0)
        {
            path = rest[slashIdx..];
            rest = rest[..slashIdx];
        }

        var targets = new List<HostPort>();
        foreach (var candidate in rest.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var cleaned = candidate.Trim();
            int innerScheme = cleaned.IndexOf("://", StringComparison.Ordinal);
            if (innerScheme > 0)
                cleaned = cleaned[(innerScheme + 3)..];

            var (h, p) = SplitHostPort(cleaned);
            if (!string.IsNullOrWhiteSpace(h))
                targets.Add(new HostPort(h, p ?? defaultPort));
        }

        var primary = targets.Count > 0 ? targets[0] : new HostPort("", defaultPort);

        // Optional ?backupHost=...&backupPort=...
        if (query.TryGetValue("backupHost", out var bHost) ||
            query.TryGetValue("standbyHost", out bHost) ||
            query.TryGetValue("backup", out bHost))
        {
            if (!string.IsNullOrWhiteSpace(bHost))
            {
                var (bh, bp) = SplitHostPort(bHost.Trim());
                int backupPort = bp ?? GetInt(query, "backupPort", primary.Port > 0 ? primary.Port : defaultPort);
                if (!targets.Any(t => t.Host.Equals(bh, StringComparison.OrdinalIgnoreCase) && t.Port == backupPort))
                    targets.Add(new HostPort(bh, backupPort));
            }
        }

        int? explicitPrimaryPort = primary.Port > 0 ? primary.Port : null;
        return new ParsedEndpoint(scheme, primary.Host, explicitPrimaryPort, path, query, targets);
    }

    public static (string Host, int? Port) SplitHostPort(string rawHost)
    {
        if (string.IsNullOrWhiteSpace(rawHost))
            return ("", null);

        rawHost = rawHost.Trim();
        if (rawHost.StartsWith('['))
        {
            int closeIdx = rawHost.IndexOf(']');
            if (closeIdx > 0)
            {
                string host = rawHost[1..closeIdx];
                if (closeIdx + 1 < rawHost.Length && rawHost[closeIdx + 1] == ':' &&
                    int.TryParse(rawHost[(closeIdx + 2)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var p6))
                    return (host, p6);
                return (host, null);
            }
        }

        int colonIdx = rawHost.LastIndexOf(':');
        if (colonIdx > 0 && int.TryParse(rawHost[(colonIdx + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var p4))
            return (rawHost[..colonIdx].Trim(), p4);

        return (rawHost, null);
    }

    public static int GetInt(IReadOnlyDictionary<string, string> q, string key, int defaultValue)
        => q.TryGetValue(key, out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)
            ? i : defaultValue;

    public static double GetDouble(IReadOnlyDictionary<string, string> q, string key, double defaultValue)
        => q.TryGetValue(key, out var v) && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var d)
            ? d : defaultValue;

    public static bool GetBool(IReadOnlyDictionary<string, string> q, string key, bool defaultValue)
    {
        if (!q.TryGetValue(key, out var v)) return defaultValue;
        if (bool.TryParse(v, out var b)) return b;
        return v == "1" || v.Equals("yes", StringComparison.OrdinalIgnoreCase);
    }

    public static object? CoerceStringValue(string raw, TagDataType dataType)
    {
        var s = raw.Trim();
        switch (dataType)
        {
            case TagDataType.Bool:
                if (bool.TryParse(s, out var bv)) return bv;
                if (s == "1" || s.Equals("on", StringComparison.OrdinalIgnoreCase) || s.Equals("active", StringComparison.OrdinalIgnoreCase) || s.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
                if (s == "0" || s.Equals("off", StringComparison.OrdinalIgnoreCase) || s.Equals("inactive", StringComparison.OrdinalIgnoreCase) || s.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
                if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var bd)) return Math.Abs(bd) > 0.000001;
                return false;
            case TagDataType.Int:
                if (long.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var iv)) return (int)iv;
                if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var id)) return (int)Math.Round(id);
                return 0;
            case TagDataType.Long:
                if (long.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var lv)) return lv;
                if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var ld)) return (long)Math.Round(ld);
                return 0L;
            case TagDataType.Float:
                if (float.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var fv)) return fv;
                return 0f;
            case TagDataType.Double:
                if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var dv)) return dv;
                return 0d;
            case TagDataType.DateTime:
                if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dtv))
                    return dtv;
                return raw;
            default:
                return raw;
        }
    }
}
