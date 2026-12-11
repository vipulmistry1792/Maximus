using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Core.Security;
using Maximus.Reporting.Engine.Security;

namespace Maximus.AI.Agent;

public enum AgentRiskTier
{
    Read = 0,
    Compute = 1,
    Mutating = 2,
    HighRisk = 3
}

public enum AgentExecutionStatus
{
    Completed = 0,
    AwaitingConfirmation = 1,
    MissingInformation = 2,
    Denied = 3,
    ValidationError = 4,
    Failed = 5,
    Cancelled = 6,
    BlockedPromptInjection = 7
}

public sealed class AgentOptions
{
    public int MaxStepsPerRun { get; set; } = 6;
    public int MaxRetriesForReadTools { get; set; } = 2;
    public int ToolTimeoutSeconds { get; set; } = 30;
    public int ConversationHistoryLimit { get; set; } = 20;
    public int ConfirmationExpiryMinutes { get; set; } = 10;
    public bool EnablePromptInjectionGuard { get; set; } = true;
    public bool FailClosedOnMissingPermissionService { get; set; } = false;
}

public sealed class AgentParameterSchema
{
    public string Name { get; init; } = string.Empty;
    public string Type { get; init; } = "string"; // string | int | double | bool | json
    public bool Required { get; init; }
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string>? AllowedValues { get; init; }
    public object? DefaultValue { get; init; }
}

public sealed class AgentToolDefinition
{
    public string Name { get; init; } = string.Empty;
    public string Module { get; init; } = string.Empty;
    public string Category { get; init; } = "Read"; // Read | Search | Export | Import | Calculate | Create | Update | Approve | Verify | Process
    public string Description { get; init; } = string.Empty;
    public IReadOnlyList<string> Keywords { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> RequiredPermissions { get; init; } = Array.Empty<string>();
    public AgentRiskTier RiskTier { get; init; } = AgentRiskTier.Read;
    public bool RequiresConfirmation { get; init; }
    public bool IsIdempotentRead { get; init; } = true;
    public IReadOnlyList<AgentParameterSchema> Parameters { get; init; } = Array.Empty<AgentParameterSchema>();
}

public sealed class AgentExecutionContext
{
    public SecurityPrincipal Principal { get; init; } = SecurityPrincipal.Anonymous;
    public TenantContext? Tenant { get; init; }
    public string ConversationId { get; init; } = string.Empty;
    public string RunId { get; init; } = string.Empty;
    public bool IsConfirmedAction { get; init; }
    public string? DeviceId { get; init; }
    public CancellationToken CancellationToken { get; init; }
}

public sealed class AgentToolResult
{
    public bool Success { get; init; }
    public string Summary { get; init; } = string.Empty;
    public object? Data { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }
    public bool IsTransientFailure { get; init; }
    public TimeSpan Duration { get; init; }

    public static AgentToolResult Ok(string summary, object? data = null) => new()
    {
        Success = true,
        Summary = summary,
        Data = data
    };

    public static AgentToolResult Fail(string errorCode, string errorMessage, bool isTransient = false) => new()
    {
        Success = false,
        ErrorCode = errorCode,
        ErrorMessage = errorMessage,
        Summary = errorMessage,
        IsTransientFailure = isTransient
    };
}

/// <summary>
/// Runtime application tool executed exclusively by <see cref="AutonomousAiAgentService"/>
/// after prompt-safety, parameter validation, RBAC permission, and confirmation checks.
/// </summary>
public interface IAgentTool
{
    AgentToolDefinition Definition { get; }

    Task<AgentToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        AgentExecutionContext context);
}

public sealed class AgentPlannedStep
{
    public string ToolName { get; init; } = string.Empty;
    public Dictionary<string, object?> Arguments { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class AgentPlan
{
    public string DetectedModule { get; init; } = "General";
    public string DetectedIntent { get; init; } = "Unknown";
    public string Reasoning { get; init; } = string.Empty;
    public List<AgentPlannedStep> Steps { get; init; } = new();
    public List<string> MissingInformation { get; init; } = new();
    public bool UsedLlmPlanner { get; init; }
}

public sealed class AgentStepTrace
{
    public int StepNumber { get; init; }
    public string ToolName { get; init; } = string.Empty;
    public string Module { get; init; } = string.Empty;
    public Dictionary<string, object?> Arguments { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public string AuthorizationOutcome { get; init; } = string.Empty;
    public bool Succeeded { get; init; }
    public int Attempts { get; init; } = 1;
    public string Summary { get; init; } = string.Empty;
    public object? Data { get; init; }
    public string? ErrorCode { get; init; }
    public TimeSpan Duration { get; init; }
}

public sealed class PendingAgentConfirmation
{
    public string Token { get; init; } = string.Empty;
    public string ConversationId { get; init; } = string.Empty;
    public string UserId { get; init; } = string.Empty;
    public string ToolName { get; init; } = string.Empty;
    public string Module { get; init; } = string.Empty;
    public string HumanSummary { get; init; } = string.Empty;
    public Dictionary<string, object?> Arguments { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public List<AgentPlannedStep> RemainingSteps { get; init; } = new();
    public string? DeviceId { get; init; }
    public DateTimeOffset ExpiresAtUtc { get; init; }
    public bool Consumed { get; internal set; }
}

public sealed class AgentConversationTurn
{
    public DateTimeOffset TimestampUtc { get; init; } = DateTimeOffset.UtcNow;
    public string Role { get; init; } = "user"; // user | assistant
    public string Content { get; init; } = string.Empty;
    public string? ExecutedToolsSummary { get; init; }
}

public sealed class AgentRunRequest
{
    public string Instruction { get; init; } = string.Empty;
    public SecurityPrincipal Principal { get; init; } = SecurityPrincipal.Anonymous;
    public TenantContext? Tenant { get; init; }
    public string? ConversationId { get; init; }
    public string? ConfirmationToken { get; init; }
    public string? DeviceId { get; init; }
}

public sealed class AgentRunResult
{
    public string RunId { get; init; } = string.Empty;
    public string ConversationId { get; init; } = string.Empty;
    public AgentExecutionStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
    public string DetectedModule { get; init; } = "General";
    public string DetectedIntent { get; init; } = "Unknown";
    public bool UsedLlmPlanner { get; init; }
    public PendingAgentConfirmation? PendingConfirmation { get; init; }
    public List<AgentStepTrace> ExecutedSteps { get; init; } = new();
    public List<string> MissingInformation { get; init; } = new();
    public List<string> Warnings { get; init; } = new();
    public long? AuditId { get; init; }
}
