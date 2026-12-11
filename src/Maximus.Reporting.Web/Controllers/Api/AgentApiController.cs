using System.Security.Claims;
using Maximus.AI.Agent;
using Maximus.Core.Security;
using Maximus.Reporting.Engine.Security;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers.Api;

[ApiController]
[Route("api/ai/agent")]
public sealed class AgentApiController : ControllerBase
{
    private readonly AutonomousAiAgentService _agent;
    private readonly AgentToolRegistry _registry;

    public AgentApiController(AutonomousAiAgentService agent, AgentToolRegistry registry)
    {
        _agent = agent;
        _registry = registry;
    }

    public sealed class AgentChatRequest
    {
        public string Instruction { get; set; } = string.Empty;
        public string? ConversationId { get; set; }
        public string? DeviceId { get; set; }
    }

    public sealed class AgentConfirmRequest
    {
        public string ConfirmationToken { get; set; } = string.Empty;
    }

    [HttpGet("capabilities")]
    public IActionResult GetCapabilities()
    {
        var (principal, _) = ResolveCallerIdentity();
        var evaluator = new AgentPermissionEvaluator();
        var authorized = _registry.GetAuthorizedDefinitions(principal, evaluator);
        return Ok(new
        {
            user = principal.UserName,
            roles = principal.Roles,
            toolCount = authorized.Count,
            tools = authorized.Select(t => new
            {
                t.Name,
                t.Module,
                t.Category,
                t.Description,
                riskTier = t.RiskTier.ToString(),
                t.RequiresConfirmation,
                t.Parameters
            })
        });
    }

    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] AgentChatRequest req, CancellationToken ct)
    {
        if (req == null || string.IsNullOrWhiteSpace(req.Instruction))
            return BadRequest(new { error = "Instruction is required." });

        var (principal, tenant) = ResolveCallerIdentity();
        var result = await _agent.RunAsync(new AgentRunRequest
        {
            Instruction = req.Instruction,
            Principal = principal,
            Tenant = tenant,
            ConversationId = req.ConversationId,
            DeviceId = req.DeviceId
        }, ct).ConfigureAwait(false);

        return MapResultStatus(result);
    }

    [HttpPost("confirm")]
    public async Task<IActionResult> Confirm([FromBody] AgentConfirmRequest req, CancellationToken ct)
    {
        if (req == null || string.IsNullOrWhiteSpace(req.ConfirmationToken))
            return BadRequest(new { error = "ConfirmationToken is required." });

        var (principal, _) = ResolveCallerIdentity();
        var result = await _agent.ConfirmAsync(req.ConfirmationToken, principal, ct).ConfigureAwait(false);
        return MapResultStatus(result);
    }

    [HttpPost("cancel/{runId}")]
    public IActionResult Cancel(string runId)
    {
        var (principal, _) = ResolveCallerIdentity();
        bool cancelled = _agent.CancelRun(runId, principal);
        return Ok(new { runId, cancelled });
    }

    [HttpGet("history/{conversationId}")]
    public IActionResult History(string conversationId)
    {
        var (principal, _) = ResolveCallerIdentity();
        var history = _agent.GetConversationHistory(conversationId, principal);
        return Ok(new { conversationId, turns = history });
    }

    private IActionResult MapResultStatus(AgentRunResult result) =>
        result.Status switch
        {
            AgentExecutionStatus.Denied => StatusCode(403, result),
            AgentExecutionStatus.BlockedPromptInjection => BadRequest(result),
            _ => Ok(result)
        };

    private (SecurityPrincipal Principal, TenantContext Tenant) ResolveCallerIdentity()
    {
        if (User?.Identity?.IsAuthenticated == true)
        {
            var user = User.Identity.Name ?? "user";
            var roles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (roles.Length == 0) roles = new[] { CcsRoles.Viewer };
            var ip = HttpContext?.Connection?.RemoteIpAddress?.ToString();

            var principal = new SecurityPrincipal(user, user, roles, IsAuthenticated: true, SourceIp: ip);
            var tenant = new TenantContext
            {
                UserName = user,
                IsAuthenticated = true,
                Roles = new HashSet<string>(roles, StringComparer.OrdinalIgnoreCase)
            };
            if (long.TryParse(Request?.Headers["X-Maximus-SiteId"].FirstOrDefault(), out var authSite))
            {
                tenant.ActiveSiteId = authSite;
                tenant.AllowedSiteIds.Add(authSite);
            }
            return (principal, tenant);
        }

        // Local web workbench fallback (mirrors ReportingApiController.ResolveTenantContext, capped safely to non-admin roles unless authenticated)
        var hdrUser = Request?.Headers["X-Maximus-User"].FirstOrDefault();
        var hdrRoles = Request?.Headers["X-Maximus-Roles"].FirstOrDefault();
        var hdrSite = Request?.Headers["X-Maximus-SiteId"].FirstOrDefault();

        var localUser = string.IsNullOrWhiteSpace(hdrUser) ? "local-operator" : hdrUser!.Trim();
        var requestedRoles = string.IsNullOrWhiteSpace(hdrRoles)
            ? new[] { CcsRoles.Operator }
            : hdrRoles!.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();

        // Defense-in-depth: disallow unauthenticated header spoofing into SuperAdmin/SecurityAdmin
        var safeRoles = requestedRoles
            .Where(r => !r.Equals(CcsRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase) &&
                        !r.Equals(CcsRoles.SecurityAdmin, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (safeRoles.Length == 0) safeRoles = new[] { CcsRoles.Viewer };

        var fallbackPrincipal = new SecurityPrincipal(localUser, localUser, safeRoles, IsAuthenticated: true,
            SourceIp: HttpContext?.Connection?.RemoteIpAddress?.ToString());
        var fallbackTenant = new TenantContext
        {
            UserName = localUser,
            IsAuthenticated = true,
            Roles = new HashSet<string>(safeRoles, StringComparer.OrdinalIgnoreCase)
        };
        if (long.TryParse(hdrSite, out var sid))
        {
            fallbackTenant.ActiveSiteId = sid;
            fallbackTenant.AllowedSiteIds.Add(sid);
        }

        return (fallbackPrincipal, fallbackTenant);
    }
}
