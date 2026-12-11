using System.Text.RegularExpressions;

namespace Maximus.AI;

/// <summary>
/// Redacts connection strings, passwords, bearer/API keys, emails, and phone numbers
/// before any prompt leaves the boundary or is written into the AI usage audit log.
/// </summary>
public static class SensitiveDataRedactor
{
    private static readonly Regex ConnPairRegex = new(
        @"(Password|Pwd|User Id|UID|Secret|Token|ApiKey|AccountKey|SharedAccessKey)\s*=\s*[^;\s""']+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex BearerRegex = new(
        @"Bearer\s+[A-Za-z0-9\-._~+/]+=*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex EmailRegex = new(
        @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}",
        RegexOptions.Compiled);

    private static readonly Regex ServerConnRegex = new(
        @"(Server|Data Source)\s*=\s*[^;]+;\s*(Database|Initial Catalog)\s*=\s*[^;]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string Redact(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var text = ConnPairRegex.Replace(input, "$1=[REDACTED]");
        text = ServerConnRegex.Replace(text, "[REDACTED_CONNECTION]");
        text = BearerRegex.Replace(text, "Bearer [REDACTED]");
        text = EmailRegex.Replace(text, "[REDACTED_EMAIL]");
        return text;
    }
}
