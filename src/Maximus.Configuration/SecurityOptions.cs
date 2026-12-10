using Maximus.Core.Enums;
using Maximus.Core.Security;
using Microsoft.Extensions.Options;

namespace Maximus.Configuration;

/// <summary>Strongly-typed enterprise security settings bound from <c>Ccs:Security</c>.</summary>
public sealed class CcsSecurityOptions
{
    public const string SectionName = "Ccs:Security";

    /// <summary>Enforce authentication on ConfigUI and admin interfaces (deny-by-default).</summary>
    public bool RequireAuthentication { get; set; } = true;

    /// <summary>Allow Windows Integrated Authentication fallback if configured.</summary>
    public bool AllowWindowsAuthentication { get; set; } = false;

    /// <summary>Session idle timeout before automatic expiry.</summary>
    public int SessionTimeoutMinutes { get; set; } = 15;

    /// <summary>Enforce HTTPS redirection &amp; HSTS (set true behind TLS reverse proxy or Kestrel TLS).</summary>
    public bool EnforceHttps { get; set; } = false;

    /// <summary>Allowed CORS origins (empty = CORS disabled / same-origin only).</summary>
    public string[] AllowedCorsOrigins { get; set; } = Array.Empty<string>();

    /// <summary>Max HTTP requests per minute per client IP on ConfigUI.</summary>
    public int RateLimitPermitPerMinute { get; set; } = 120;

    /// <summary>Max login attempts per minute per client IP.</summary>
    public int LoginRateLimitPerMinute { get; set; } = 10;

    /// <summary>Bind health/metrics port on Worker to localhost only unless explicitly configured.</summary>
    public bool RestrictHealthEndpointToLoopback { get; set; } = true;

    /// <summary>Protect simulation separation so SimulationMode cannot accidentally run in Production.</summary>
    public bool AllowSimulationModeInProduction { get; set; } = false;

    /// <summary>Central Industrial Write Authorization Gateway toggle.</summary>
    public bool EnableWriteAuthorizationGateway { get; set; } = true;

    /// <summary>Fail-closed if write authorization validation encounters missing metadata.</summary>
    public bool FailClosedOnWritePolicyViolation { get; set; } = true;

    /// <summary>Maximum PLC/protocol writes allowed per minute per device.</summary>
    public int MaxWriteRatePerMinute { get; set; } = 120;

    /// <summary>Maximum single batch write size permitted.</summary>
    public int MaxWriteBatchSize { get; set; } = 50;

    /// <summary>Tag names or glob prefixes requiring secondary operator confirmation before write.</summary>
    public string[] RequireDualSignOffTags { get; set; } = Array.Empty<string>();

    /// <summary>NodeId/address patterns unconditionally blocked from remote write-back.</summary>
    public string[] BlockedWriteNodePatterns { get; set; } = Array.Empty<string>();

    /// <summary>Allowed device IDs when restricting writes by policy (empty = allow configured DB servers).</summary>
    public string[] AllowedWriteDeviceIds { get; set; } = Array.Empty<string>();

    /// <summary>Warn when X.509 certificates expire within N days.</summary>
    public int CertificateExpiryWarningDays { get; set; } = 30;

    /// <summary>Reject untrusted / self-signed certificates by default.</summary>
    public bool AllowUntrustedCertificates { get; set; } = false;

    /// <summary>Authorized roles allowed to write ConfigUI administrative settings.</summary>
    public string[] AdminRoles { get; set; } = { CcsRoles.SuperAdmin, CcsRoles.SystemAdmin, CcsRoles.SecurityAdmin };

    /// <summary>Environment tag (Development | Staging | Production).</summary>
    public string EnvironmentName { get; set; } = "Production";
}

/// <summary>Startup validation for <see cref="CcsOptions"/> + <see cref="CcsSecurityOptions"/>.</summary>
public sealed class CcsOptionsValidator : IValidateOptions<CcsOptions>
{
    private static readonly string[] SupportedProviders = { "SqlServer", "MSSQL", "PostgreSql", "Postgres", "Npgsql", "Sqlite", "MySql", "MariaDb" };

    public ValidateOptionsResult Validate(string? name, CcsOptions options)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(options.Database.Provider) ||
            !SupportedProviders.Contains(options.Database.Provider.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            errors.Add($"Unsupported Ccs:Database:Provider '{options.Database.Provider}'.");
        }

        if (string.IsNullOrWhiteSpace(options.Database.ConnectionString))
        {
            errors.Add("Ccs:Database:ConnectionString cannot be empty.");
        }

        if (options.Service.HealthPort is < 1 or > 65535)
        {
            errors.Add($"Ccs:Service:HealthPort {options.Service.HealthPort} is out of valid TCP port range (1..65535).");
        }

        if (options.Pipeline.QueueCapacity < 100 || options.Pipeline.BatchSize < 1)
        {
            errors.Add("Ccs:Pipeline QueueCapacity (>=100) and BatchSize (>=1) must be positive.");
        }

        foreach (var s in options.OpcServers)
        {
            if (!DomainValidation.IsSafeBusinessKey(s.ServerId))
                errors.Add($"Invalid ServerId '{s.ServerId}'.");

            if (s.Protocol != OpcProtocol.Simulation && string.IsNullOrWhiteSpace(s.EndpointUrl))
                errors.Add($"Server '{s.ServerId}' with protocol {s.Protocol} requires an EndpointUrl.");
        }

        return errors.Count > 0
            ? ValidateOptionsResult.Fail(errors)
            : ValidateOptionsResult.Success;
    }
}
