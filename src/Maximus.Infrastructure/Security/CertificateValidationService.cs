using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Maximus.Core.Security;

namespace Maximus.Infrastructure.Security;

/// <summary>
/// Centralized X.509 certificate validation checking validity dates, impending expiration,
/// chain/trust status, and optional hostname/SAN verification.
/// </summary>
public sealed class CertificateValidationService : ICertificateValidationService
{
    public CertificateCheckResult Validate(CertificateCheckRequest request)
    {
        if (request.Certificate is null)
            return new CertificateCheckResult(false, false, "No X.509 certificate was presented.");

        var now = DateTime.UtcNow;
        var cert = request.Certificate;

        if (now < cert.NotBefore.ToUniversalTime())
            return new CertificateCheckResult(false, false, $"Certificate '{cert.Subject}' is not valid until {cert.NotBefore:yyyy-MM-dd}.");

        if (now > cert.NotAfter.ToUniversalTime())
            return new CertificateCheckResult(false, false, $"Certificate '{cert.Subject}' expired on {cert.NotAfter:yyyy-MM-dd}.");

        bool expiringSoon = (cert.NotAfter.ToUniversalTime() - now).TotalDays <= Math.Max(1, request.ExpiryWarningDays);

        if (request.RequireChainValidation && request.SslPolicyErrors != SslPolicyErrors.None)
        {
            var chainDetails = request.Chain?.ChainStatus is { Length: > 0 } cs
                ? string.Join(", ", cs.Select(s => $"{s.Status}: {s.StatusInformation.Trim()}"))
                : request.SslPolicyErrors.ToString();

            return new CertificateCheckResult(false, expiringSoon, $"Certificate chain validation failed: {chainDetails}");
        }

        if (request.RequireChainValidation && !string.IsNullOrWhiteSpace(request.ExpectedHost))
        {
            if (!MatchesHost(cert, request.ExpectedHost))
                return new CertificateCheckResult(false, expiringSoon,
                    $"Certificate identity '{cert.Subject}' does not match expected host '{request.ExpectedHost}'.");
        }

        return new CertificateCheckResult(true, expiringSoon, expiringSoon ? "Valid (expiring soon)" : "Valid");
    }

    private static bool MatchesHost(X509Certificate2 cert, string expectedHost)
    {
        var san = cert.GetNameInfo(X509NameType.DnsFromAlternativeName, forIssuer: false);
        if (!string.IsNullOrWhiteSpace(san) &&
            (san.Equals(expectedHost, StringComparison.OrdinalIgnoreCase) || WildcardMatch(san, expectedHost)))
            return true;

        var dnsName = cert.GetNameInfo(X509NameType.DnsName, forIssuer: false);
        if (!string.IsNullOrWhiteSpace(dnsName) &&
            (dnsName.Equals(expectedHost, StringComparison.OrdinalIgnoreCase) || WildcardMatch(dnsName, expectedHost)))
            return true;

        return false;
    }

    private static bool WildcardMatch(string pattern, string host)
    {
        if (!pattern.StartsWith("*.", StringComparison.Ordinal)) return false;
        var suffix = pattern[1..]; // ".domain.tld"
        return host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && host.Length > suffix.Length;
    }
}
