using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;

namespace Maximus.Infrastructure.Logging;

/// <summary>
/// Redacts connection-string passwords, URI credentials, and secret JSON properties from
/// structured Serilog event properties before any sink writes to console, file, or SQL.
/// </summary>
public sealed class SecretRedactingEnricher : ILogEventEnricher
{
    private static readonly Regex ConnPwdRe = new(@"(Password|Pwd)\s*=\s*[^;""'\r\n]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex UriCredRe = new(@"://([^:/@\s]+):([^/@\s]+)@", RegexOptions.Compiled);

    public static string Redact(string? input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var s = ConnPwdRe.Replace(input, "$1=***REDACTED***");
        return UriCredRe.Replace(s, "://$1:***REDACTED***@");
    }

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        foreach (var kv in logEvent.Properties.ToArray())
        {
            if (kv.Value is ScalarValue sv && sv.Value is string s)
            {
                if (kv.Key.Contains("Password", StringComparison.OrdinalIgnoreCase) ||
                    kv.Key.Contains("Secret", StringComparison.OrdinalIgnoreCase) ||
                    kv.Key.Contains("PrivateKey", StringComparison.OrdinalIgnoreCase))
                {
                    logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(kv.Key, "***REDACTED***"));
                }
                else
                {
                    var redacted = Redact(s);
                    if (!ReferenceEquals(redacted, s) && !string.Equals(redacted, s, StringComparison.Ordinal))
                        logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(kv.Key, redacted));
                }
            }
        }
    }
}
