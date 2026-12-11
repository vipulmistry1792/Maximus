//using Microsoft.EntityFrameworkCore;
//using Maximus.Configuration;
//using Maximus.Core.Abstractions;
//using Maximus.Infrastructure.Sql.Config;
//using Maximus.Infrastructure.Sql.Context;
//using Maximus.Infrastructure.Sql.Factory;
//using Maximus.ConfigUI.Services;

//var builder = WebApplication.CreateBuilder(args);

//// Bind the SAME "Ccs" section the Worker uses, so both point at one database.
//builder.Services.Configure<CcsOptions>(builder.Configuration.GetSection(CcsOptions.SectionName));
//var db = builder.Configuration.GetSection($"{CcsOptions.SectionName}:Database").Get<DatabaseOptions>() ?? new();

//builder.Services.AddDbContext<CcsDbContext>(o => CcsDbContextFactory.Configure(o, db));
//builder.Services.AddSingleton<IConfigurationStore, SqlConfigurationStore>();

//// Reads and writes Maximus.Reporting.Desktop\appsettings.json for the Reporting page. Singleton:
//// it holds no per-request state, and the file it edits is a single machine-wide resource.
//builder.Services.AddSingleton<DesktopSettingsService>();

//builder.Services.AddControllersWithViews();

//var app = builder.Build();

//// Ensure the schema exists so the UI is usable on a fresh database.
//using (var scope = app.Services.CreateScope())
//{
//    var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
//    await ctx.Database.EnsureCreatedAsync();
//}

//if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Home/Error");
//app.UseStaticFiles();
//app.UseRouting();
//app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

//app.Run();
using System.Threading.RateLimiting;
using Maximus.AI;
using Maximus.AI.Agent;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Maximus.Application.Security;
using Maximus.Configuration;
using Maximus.ConfigUI.Services;
using Maximus.Core.Abstractions;
using Maximus.Core.Security;
using Maximus.Infrastructure.Security;
using Maximus.Infrastructure.Sql.Config;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Infrastructure.Sql.Factory;
using Maximus.Licensing;
using Maximus.Notifications;

var builder = WebApplication.CreateBuilder(args);

// Bind the SAME "Ccs" section the Worker uses, so both point at one database.
builder.Services.Configure<CcsOptions>(builder.Configuration.GetSection(CcsOptions.SectionName));
builder.Services.Configure<CcsSecurityOptions>(builder.Configuration.GetSection(CcsSecurityOptions.SectionName));
builder.Services.AddSingleton<IValidateOptions<CcsOptions>, CcsOptionsValidator>();
var ccsRoot = builder.Configuration.GetSection(CcsOptions.SectionName).Get<CcsOptions>() ?? new();
var db = ccsRoot.Database;
var secOpts = builder.Configuration.GetSection(CcsSecurityOptions.SectionName).Get<CcsSecurityOptions>() ?? new();
builder.Services.AddSingleton(ccsRoot);
builder.Services.AddSingleton(secOpts);

// Security core services
builder.Services.AddSingleton<SecretProtectionService>();
builder.Services.AddSingleton<ISecretProtectionService>(sp => sp.GetRequiredService<SecretProtectionService>());
builder.Services.AddSingleton<ICredentialProvider>(sp => sp.GetRequiredService<SecretProtectionService>());
builder.Services.AddSingleton<Maximus.Core.Security.IAuthorizationService, RbacAuthorizationService>();
builder.Services.AddSingleton<IPermissionService, RbacAuthorizationService>();
builder.Services.AddSingleton<ICertificateValidationService, CertificateValidationService>();
builder.Services.AddSingleton<ISecurityAuditService, SecurityAuditService>();
builder.Services.AddSingleton<SessionRevocationRegistry>();
builder.Services.AddSingleton<ConfigUiAuthService>();

builder.Services.AddDbContext<CcsDbContext>(o => CcsDbContextFactory.Configure(o, db));
builder.Services.AddSingleton<IConfigurationStore, SqlConfigurationStore>();

// Licensing & Notifications
builder.Services.AddSingleton<INotificationService, NotificationHub>();
builder.Services.Configure<LicensingOptions>(builder.Configuration.GetSection("Ccs:Licensing"));
builder.Services.AddSingleton(sp =>
{
    var lic = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<LicensingOptions>>().Value;
#if !DEBUG
    // Release builds cannot be bypassed by editing "Enforce": false in appsettings.json.
    lic.Enforce = true;
#endif
    return lic;
});
builder.Services.AddSingleton<ILicenseAuditSink, NullLicenseAuditSink>();
builder.Services.AddSingleton<ILicenseService, LicenseService>();

// Cross-mapping validation and dynamic SQL table/schema discovery.
builder.Services.AddScoped<MappingValidator>();
builder.Services.AddScoped<ModbusFleetProvisioner>();
builder.Services.AddScoped<EnergyAnalyticsService>();
builder.Services.AddScoped<ITableSchemaService, TableSchemaService>();
builder.Services.AddSingleton<ISfcExcelParserService, SfcExcelParserService>();
builder.Services.AddSingleton<IWinCcTagExportParserService, WinCcTagExportParserService>();

// Reads and writes Maximus.Reporting.Desktop\appsettings.json for the Reporting page. Singleton:
// it holds no per-request state, and the file it edits is a single machine-wide resource.
builder.Services.AddSingleton<DesktopSettingsService>();

// OPC UA and OPC DA Tag Browsing Service
builder.Services.AddSingleton<Maximus.Infrastructure.Opc.Browsing.IOpcBrowseService, Maximus.Infrastructure.Opc.Browsing.OpcBrowseService>();

// Project-Aware Autonomous AI Agent (RBAC + SecurityAudit + DPAPI/ENV credential resolution)
builder.Services.AddSingleton(sp =>
{
    var aiCfg = new AiProviderConfig();
    builder.Configuration.GetSection("Ccs:Ai").Bind(aiCfg);
    if (!string.IsNullOrWhiteSpace(aiCfg.ApiKey))
        aiCfg.ApiKey = sp.GetRequiredService<ICredentialProvider>().ResolveSecret(aiCfg.ApiKey);
    return aiCfg;
});
builder.Services.AddSingleton<IAiCompletionClient, HttpOpenAiCompatibleClient>();
builder.Services.AddSingleton<AgentOptions>();
builder.Services.AddSingleton(sp =>
{
    var reg = new AgentToolRegistry();
    ConfigUiAgentToolFactory.RegisterConfigUiTools(
        reg,
        sp.GetRequiredService<IServiceScopeFactory>(),
        sp.GetRequiredService<ISecretProtectionService>(),
        sp.GetService<ILicenseService>());
    return reg;
});
builder.Services.AddSingleton(sp => new AutonomousAiAgentService(
    sp.GetRequiredService<AgentToolRegistry>(),
    sp.GetRequiredService<AiProviderConfig>(),
    sp.GetRequiredService<IAiCompletionClient>(),
    sp.GetRequiredService<Maximus.Core.Security.IAuthorizationService>(),
    sp.GetRequiredService<ISecurityAuditService>(),
    sp.GetRequiredService<AgentOptions>()));

// Cookie Authentication + Session Revocation + Deny-By-Default RBAC Policies
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.LogoutPath = "/Account/Logout";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.Cookie.Name = "__Maximus.Auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = secOpts.EnforceHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromMinutes(Math.Max(5, secOpts.SessionTimeoutMinutes));
        o.SlidingExpiration = true;
        o.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = ctx =>
            {
                var rev = ctx.HttpContext.RequestServices.GetRequiredService<SessionRevocationRegistry>();
                if (ctx.Principal != null && rev.IsRevoked(ctx.Principal))
                {
                    ctx.RejectPrincipal();
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    if (secOpts.RequireAuthentication)
    {
        options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();
    }

    options.AddPolicy(CcsAuthPolicies.View, p => p.RequireAuthenticatedUser());
    options.AddPolicy(CcsAuthPolicies.Engineering, p => p.RequireRole(
        CcsRoles.SuperAdmin, CcsRoles.SystemAdmin, CcsRoles.Engineer));
    options.AddPolicy(CcsAuthPolicies.DeviceWrite, p => p.RequireRole(
        CcsRoles.SuperAdmin, CcsRoles.SystemAdmin, CcsRoles.Engineer, CcsRoles.Operator, CcsRoles.Maintenance));
    options.AddPolicy(CcsAuthPolicies.LicenseAdmin, p => p.RequireRole(
        CcsRoles.SuperAdmin, CcsRoles.SystemAdmin));
    options.AddPolicy(CcsAuthPolicies.SecurityAdmin, p => p.RequireRole(
        CcsRoles.SuperAdmin, CcsRoles.SecurityAdmin));
    options.AddPolicy(CcsAuthPolicies.AuditView, p => p.RequireRole(
        CcsRoles.SuperAdmin, CcsRoles.SystemAdmin, CcsRoles.SecurityAdmin, CcsRoles.Auditor));
});

// Rate Limiting (global per-IP + strict login brute-force throttling)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", httpCtx => RateLimitPartition.GetFixedWindowLimiter(
        httpCtx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(3, secOpts.LoginRateLimitPerMinute),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpCtx =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpCtx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(30, secOpts.RateLimitPermitPerMinute),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 10
            }));
});

if (secOpts.AllowedCorsOrigins.Length > 0)
{
    builder.Services.AddCors(o => o.AddPolicy("RestrictedCors", p =>
        p.WithOrigins(secOpts.AllowedCorsOrigins).AllowAnyHeader().AllowAnyMethod()));
}

builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "RequestVerificationToken";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = secOpts.EnforceHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
});

builder.Services.AddSingleton<Maximus.ConfigUI.Filters.ReadOnlyUnlicensedFilter>();
builder.Services.AddControllersWithViews(o =>
{
    o.Filters.AddService<Maximus.ConfigUI.Filters.ReadOnlyUnlicensedFilter>();
});

var app = builder.Build();

// ============================================================================
//  STARTUP GUARD  
// ============================================================================
//
// EnsureCreatedAsync was actively dangerous here, for three reasons:
//
//   1. It creates a database from the EF MODEL when none exists. The CCS schema is not built
//      that way — db\01..09*.sql create it, including the external batch tables
//      (Batch_Data_Prod / _CIP / _SIP / _Drain, BatchHistory, BatchSummary) that no EF entity
//      describes. So on a wrong or empty target it produced a PARTIAL database that looked
//      healthy in the UI and could never serve the service.
//
//   2. Combined with the connection string defect it hid a serious misconfiguration. ConfigUI
//      pointed at "Server=localhost" while the Worker connects to "Server=.\WINCC" — two
//      different SQL Server instances on the same host. EnsureCreated silently CREATED an
//      empty CCS database on the wrong instance, so the UI opened cleanly with empty lists
//      and every edit went somewhere the service never reads.
//
//   3. It permanently blocks EF Migrations on that database.
//
// The replacement verifies the target instead of manufacturing it, and says plainly what is
// wrong when the check fails.
using (var scope = app.Services.CreateScope())
{
    var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
    var ccsOpts = scope.ServiceProvider.GetRequiredService<Maximus.Configuration.CcsOptions>();
    var log = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");

    var csb = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = db.ConnectionString };
    string GetCsb(params string[] keys) => keys
        .Select(k => csb.TryGetValue(k, out var v) ? v?.ToString() : null)
        .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";
    var ds = GetCsb("Data Source", "Server", "Host");
    var cat = GetCsb("Initial Catalog", "Database", "Service Name", "User ID");
    var target = string.IsNullOrEmpty(cat) ? ds : $"{ds}/{cat}";

    try
    {
        if (!await ctx.Database.CanConnectAsync())
            throw new InvalidOperationException($"Cannot connect to {target}.");
    }
    catch (Exception ex)
    {
        log.LogCritical(ex,
            "ConfigUI cannot reach the configuration database at {Target}. Check that " +
            "Ccs:Database:ConnectionString in this application's appsettings.json is BYTE-FOR-BYTE " +
            "identical to the one in src\\Maximus.Worker\\appsettings.json. Editing configuration in a " +
            "different database than the service reads is silent and total data loss for every change " +
            "made here.", target);
        throw;
    }

    // Safety healing: auto-heal schema (adds EnableTagKey, EnableTagValue, normalizes nulls)
    // Runs BEFORE reading TagWriteMapping or TagMaster so missing columns never cause SqlException.
    await Maximus.Infrastructure.Sql.Provisioning.DatabaseSchemaHealer.HealSchemaAsync(
        ctx,
        log,
        includeEnergyManagement: ccsOpts.Service.EnableEnergyManagement);

    // Refresh licensing state immediately on startup so header & read-only guard reflect the real status.
    var licStartup = app.Services.GetService<Maximus.Licensing.ILicenseService>();
    licStartup?.Refresh();

    // The service's own tables must already exist. If they do not, this is the wrong database.
    var requireProvisioned = builder.Configuration.GetValue("ConfigUI:RequireProvisionedDatabase", true);
    if (requireProvisioned)
    {
        var tagCount = await ctx.TagMaster.CountAsync();
        var mappingCount = await ctx.TagWriteMapping.CountAsync();

        if (tagCount == 0 && mappingCount == 0)
        {
            log.LogCritical(
                "Connected to {Target}, but TagMaster and TagWriteMapping are both EMPTY. This is " +
                "almost certainly the wrong SQL Server instance or database — the previous default " +
                "was 'Server=localhost' while the service uses 'Server=.\\WINCC', which is a " +
                "different instance. Verify the connection string, or set " +
                "ConfigUI:RequireProvisionedDatabase to false if you really are standing up a new site.",
                target);

            throw new InvalidOperationException(
                $"Refusing to start against an unprovisioned database ({target}). See the log above.");
        }

        log.LogInformation("ConfigUI connected to {Target}: {Tags} tag(s), {Mappings} write mapping(s).",
            target, tagCount, mappingCount);
    }
    else
    {
        log.LogWarning("ConfigUI connected to {Target} with the provisioning check DISABLED.", target);
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    if (secOpts.EnforceHttps) app.UseHsts();
}

if (secOpts.EnforceHttps)
    app.UseHttpsRedirection();

// Security response headers
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    ctx.Response.Headers["X-XSS-Protection"] = "0";
    ctx.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none';";
    if (ctx.User?.Identity?.IsAuthenticated == true)
        ctx.Response.Headers["Cache-Control"] = "no-store";
    await next();
});

app.UseStaticFiles();
app.UseRouting();

if (secOpts.AllowedCorsOrigins.Length > 0)
    app.UseCors("RestrictedCors");

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
