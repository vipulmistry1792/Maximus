using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Maximus.Core.Security;

namespace Maximus.Infrastructure.Security;

/// <summary>
/// OS-backed Windows DPAPI secret protection + environment-variable credential indirection +
/// log/connection-string redaction service. Never logs secrets in plaintext.
/// </summary>
public sealed class SecretProtectionService : ISecretProtectionService, ICredentialProvider
{
    public const string DpapiPrefix = "dpapi:";
    public const string EnvPrefix = "env:";
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Maximus.DataService::Secrets::v1");

    private static readonly Regex ConnPwdRe = new(
        @"(Password|Pwd)\s*=\s*[^;""'\r\n]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex UriCredRe = new(
        @"://([^:/@\s]+):([^/@\s]+)@",
        RegexOptions.Compiled);

    private static readonly Regex JsonSecretRe = new(
        @"""(password|secret|privateKey|apiKey|token|connectionString)""\s*:\s*""[^""]+""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public bool IsProtected(string? value)
        => !string.IsNullOrWhiteSpace(value) &&
           (value.StartsWith(DpapiPrefix, StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith(EnvPrefix, StringComparison.OrdinalIgnoreCase));

    public string Protect(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext)) return string.Empty;
        if (plaintext.StartsWith(DpapiPrefix, StringComparison.OrdinalIgnoreCase))
            return plaintext;

        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Windows DPAPI secret encryption is only supported on Windows hosts; use env:VAR_NAME on Linux.");

        byte[] raw = Encoding.UTF8.GetBytes(plaintext);
        byte[] cipher = ProtectedData.Protect(raw, Entropy, DataProtectionScope.LocalMachine);
        return DpapiPrefix + Convert.ToBase64String(cipher);
    }

    public string Unprotect(string protectedOrPlaintext)
    {
        if (string.IsNullOrEmpty(protectedOrPlaintext)) return string.Empty;

        if (protectedOrPlaintext.StartsWith(EnvPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var varName = protectedOrPlaintext[EnvPrefix.Length..].Trim();
            return Environment.GetEnvironmentVariable(varName)
                ?? throw new InvalidOperationException($"Referenced secret environment variable '{varName}' is not set.");
        }

        if (protectedOrPlaintext.StartsWith(DpapiPrefix, StringComparison.OrdinalIgnoreCase))
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("Windows DPAPI secret decryption requires Windows.");

            byte[] cipher = Convert.FromBase64String(protectedOrPlaintext[DpapiPrefix.Length..]);
            byte[] plain = ProtectedData.Unprotect(cipher, Entropy, DataProtectionScope.LocalMachine);
            return Encoding.UTF8.GetString(plain);
        }

        return protectedOrPlaintext;
    }

    public string ResolveSecret(string? valueOrReference)
        => string.IsNullOrWhiteSpace(valueOrReference) ? string.Empty : Unprotect(valueOrReference);

    public string ResolveConnectionString(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return string.Empty;

        // Whole connection string protected via dpapi: or env:
        var resolved = Unprotect(connectionString);

        // Or inline Password=dpapi:... / Password=env:... inside connection string
        resolved = Regex.Replace(resolved, @"(Password|Pwd)\s*=\s*(dpapi:[^;]+|env:[A-Za-z0-9_]+)", m =>
        {
            var key = m.Groups[1].Value;
            var val = Unprotect(m.Groups[2].Value);
            return $"{key}={val}";
        }, RegexOptions.IgnoreCase);

        return resolved;
    }

    public string RedactConnectionString(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return string.Empty;
        return ConnPwdRe.Replace(connectionString, "$1=***REDACTED***");
    }

    public string RedactSecrets(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var s = ConnPwdRe.Replace(text, "$1=***REDACTED***");
        s = UriCredRe.Replace(s, "://$1:***REDACTED***@");
        s = JsonSecretRe.Replace(s, "\"$1\":\"***REDACTED***\"");
        return s;
    }
}
