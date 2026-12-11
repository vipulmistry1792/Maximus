using System.Security.Claims;
using Maximus.AI.Agent;
using Maximus.ConfigUI.Services;
using Maximus.Core.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.ConfigUI.Controllers;

[Authorize(Policy = CcsAuthPolicies.View)]
public sealed class AgentController : Controller
{
    private readonly AutonomousAiAgentService _agent;
    private readonly AgentToolRegistry _registry;
    private readonly Maximus.Core.Security.IAuthorizationService _authz;

    public AgentController(
        AutonomousAiAgentService agent,
        AgentToolRegistry registry,
        Maximus.Core.Security.IAuthorizationService authz)
    {
        _agent = agent;
        _registry = registry;
        _authz = authz;
    }

    public sealed class ChatPayload
    {
        public string Instruction { get; set; } = string.Empty;
        public string? ConversationId { get; set; }
    }

    public sealed class ConfirmPayload
    {
        public string ConfirmationToken { get; set; } = string.Empty;
    }

    [HttpGet]
    public IActionResult Capabilities()
    {
        var principal = BuildPrincipalFromHttpUser();
        var evaluator = new AgentPermissionEvaluator(_authz);
        var tools = _registry.GetAuthorizedDefinitions(principal, evaluator);

        return Json(new
        {
            user = principal.UserName,
            roles = principal.Roles,
            toolCount = tools.Count,
            tools = tools.Select(t => new { t.Name, t.Module, t.Category, t.Description, t.RequiresConfirmation })
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Chat([FromBody] ChatPayload payload, CancellationToken ct)
    {
        if (payload == null || string.IsNullOrWhiteSpace(payload.Instruction))
            return BadRequest(new { error = "Instruction is required." });

        var principal = BuildPrincipalFromHttpUser();
        var result = await _agent.RunAsync(new AgentRunRequest
        {
            Instruction = payload.Instruction,
            Principal = principal,
            ConversationId = payload.ConversationId
        }, ct).ConfigureAwait(false);

        return MapStatus(result);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm([FromBody] ConfirmPayload payload, CancellationToken ct)
    {
        if (payload == null || string.IsNullOrWhiteSpace(payload.ConfirmationToken))
            return BadRequest(new { error = "ConfirmationToken is required." });

        var principal = BuildPrincipalFromHttpUser();
        var result = await _agent.ConfirmAsync(payload.ConfirmationToken, principal, ct).ConfigureAwait(false);
        return MapStatus(result);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(string runId)
    {
        var principal = BuildPrincipalFromHttpUser();
        bool cancelled = _agent.CancelRun(runId, principal);
        return Json(new { runId, cancelled });
    }

    private IActionResult MapStatus(AgentRunResult res) =>
        res.Status switch
        {
            AgentExecutionStatus.Denied => StatusCode(403, res),
            AgentExecutionStatus.BlockedPromptInjection => BadRequest(res),
            _ => Json(res)
        };

    private SecurityPrincipal BuildPrincipalFromHttpUser()
    {
        if (User?.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(User.Identity.Name))
            return SecurityPrincipal.Anonymous;

        var roles = User.Claims
            .Where(c => c.Type == ClaimTypes.Role)
            .Select(c => c.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (roles.Length == 0)
            roles = new[] { CcsRoles.Viewer };

        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.Identity.Name;
        return new SecurityPrincipal(
            uid,
            User.Identity.Name,
            roles,
            IsAuthenticated: true,
            SourceIp: HttpContext?.Connection?.RemoteIpAddress?.ToString());
    }
}
