using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Core.Security;

namespace Maximus.AI.Agent;

/// <summary>
/// Runtime Project-Aware Autonomous AI Agent orchestrating:
/// Instruction -> Prompt Safety -> Context Load -> Intent/Module Plan -> Tool Selection
/// -> Parameter Validation -> RBAC Permission Validation -> Human Confirmation Gate
/// -> Tool Execution (bounded retries + timeout + cancellation) -> Result Verification
/// -> Security Audit -> Grounded Response.
/// </summary>
public sealed class AutonomousAiAgentService
{
    private sealed class ActiveRunHandle
    {
        public string UserId { get; init; } = string.Empty;
        public CancellationTokenSource Cts { get; init; } = new();
    }

    private readonly AgentToolRegistry _registry;
    private readonly AgentPermissionEvaluator _permissions;
    private readonly PromptInjectionGuard _guard;
    private readonly AgentConversationStore _conversations;
    private readonly PendingConfirmationStore _confirmations;
    private readonly AgentPlanner _planner;
    private readonly AgentOptions _options;
    private readonly ISecurityAuditService? _audit;
    private readonly ConcurrentDictionary<string, ActiveRunHandle> _activeRuns = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<AiUsageAuditEntry> _usageAudit = new();
    private long _nextAuditId = 1;

    public AutonomousAiAgentService(
        AgentToolRegistry registry,
        AiProviderConfig? provider = null,
        IAiCompletionClient? completionClient = null,
        IAuthorizationService? authorizationService = null,
        ISecurityAuditService? securityAuditService = null,
        AgentOptions? options = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _options = options ?? new AgentOptions();
        _permissions = new AgentPermissionEvaluator(authorizationService);
        _guard = new PromptInjectionGuard();
        _conversations = new AgentConversationStore(_options.ConversationHistoryLimit);
        _confirmations = new PendingConfirmationStore(_options.ConfirmationExpiryMinutes);
        _planner = new AgentPlanner(
            provider ?? new AiProviderConfig(),
            completionClient ?? new HttpOpenAiCompatibleClient(),
            _options.MaxStepsPerRun);
        _audit = securityAuditService;
    }

    public IReadOnlyList<AgentConversationTurn> GetConversationHistory(string conversationId, SecurityPrincipal principal)
    {
        if (!principal.IsAuthenticated) return Array.Empty<AgentConversationTurn>();
        return _conversations.GetHistory(conversationId, GetPrincipalKey(principal));
    }

    public IReadOnlyList<AiUsageAuditEntry> GetUsageAuditLog() => _usageAudit.ToArray();

    public bool CancelRun(string runId, SecurityPrincipal principal)
    {
        if (!principal.IsAuthenticated || string.IsNullOrWhiteSpace(runId))
            return false;

        if (_activeRuns.TryGetValue(runId, out var handle) &&
            string.Equals(handle.UserId, GetPrincipalKey(principal), StringComparison.OrdinalIgnoreCase))
        {
            handle.Cts.Cancel();
            return true;
        }

        return false;
    }

    public Task<AgentRunResult> ConfirmAsync(
        string confirmationToken,
        SecurityPrincipal principal,
        CancellationToken ct = default) =>
        RunAsync(new AgentRunRequest
        {
            Instruction = "Confirm pending action",
            Principal = principal,
            ConfirmationToken = confirmationToken
        }, ct);

    public async Task<AgentRunResult> RunAsync(AgentRunRequest request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));

        var runId = Guid.NewGuid().ToString("N")[..12];
        var principal = request.Principal ?? SecurityPrincipal.Anonymous;

        if (!principal.IsAuthenticated || string.IsNullOrWhiteSpace(principal.UserName))
        {
            await RecordAuditAsync(principal, runId, "Agent.Denied", "Agent", "Denied", "Unauthenticated caller.", ct).ConfigureAwait(false);
            return new AgentRunResult
            {
                RunId = runId,
                Status = AgentExecutionStatus.Denied,
                Message = "Authentication is required to use the Maximus AI Agent."
            };
        }

        var userKey = GetPrincipalKey(principal);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var activeHandle = new ActiveRunHandle { UserId = userKey, Cts = linkedCts };
        _activeRuns[runId] = activeHandle;

        try
        {
            // Branch 1: Explicit user confirmation resumption
            if (!string.IsNullOrWhiteSpace(request.ConfirmationToken))
            {
                return await ExecuteConfirmedTokenAsync(request, principal, userKey, runId, linkedCts.Token).ConfigureAwait(false);
            }

            var convId = _conversations.EnsureConversation(request.ConversationId, userKey);

            // Step 1: Prompt Injection Guard
            var safety = _options.EnablePromptInjectionGuard
                ? _guard.Inspect(request.Instruction)
                : new PromptSafetyResult(true, null, SensitiveDataRedactor.Redact(request.Instruction));

            if (!safety.IsSafe)
            {
                var auditId = RecordLocalUsageAudit("Agent.PromptBlocked", principal.UserName, safety.RedactedInput, safety.ViolationReason ?? "Blocked");
                await RecordAuditAsync(principal, runId, "Agent.PromptBlocked", "PromptGuard", "Denied", safety.ViolationReason, ct).ConfigureAwait(false);

                return new AgentRunResult
                {
                    RunId = runId,
                    ConversationId = convId,
                    Status = AgentExecutionStatus.BlockedPromptInjection,
                    Message = safety.ViolationReason ?? "Instruction blocked by security guard.",
                    AuditId = auditId
                };
            }

            // Step 2: Load bounded conversation history + authorized tool catalog
            var history = _conversations.GetHistory(convId, userKey);
            var authorizedTools = _registry.GetAuthorizedDefinitions(principal, _permissions, request.DeviceId);

            // Step 3: Intent, Module Detection, and Task Planning
            var plan = await _planner.CreatePlanAsync(safety.RedactedInput, authorizedTools, history, linkedCts.Token).ConfigureAwait(false);
            _conversations.AppendTurn(convId, userKey, new AgentConversationTurn
            {
                Role = "user",
                Content = safety.RedactedInput
            });

            if (plan.MissingInformation.Count > 0 && plan.Steps.Count == 0)
            {
                var msg = "More information is required: " + string.Join("; ", plan.MissingInformation);
                _conversations.AppendTurn(convId, userKey, new AgentConversationTurn { Role = "assistant", Content = msg });
                return new AgentRunResult
                {
                    RunId = runId,
                    ConversationId = convId,
                    Status = AgentExecutionStatus.MissingInformation,
                    Message = msg,
                    DetectedModule = plan.DetectedModule,
                    DetectedIntent = plan.DetectedIntent,
                    UsedLlmPlanner = plan.UsedLlmPlanner,
                    MissingInformation = plan.MissingInformation
                };
            }

            if (plan.Steps.Count == 0)
            {
                var msg = authorizedTools.Count == 0
                    ? "Your current role does not have permission to execute any registered application actions."
                    : "No permitted application capability matched that instruction. Try specifying the target module (e.g., reports, OEE, digital twin, alarms, tags, or audit).";
                _conversations.AppendTurn(convId, userKey, new AgentConversationTurn { Role = "assistant", Content = msg });
                var status = authorizedTools.Count == 0 ? AgentExecutionStatus.Denied : AgentExecutionStatus.ValidationError;
                return new AgentRunResult
                {
                    RunId = runId,
                    ConversationId = convId,
                    Status = status,
                    Message = msg,
                    DetectedModule = plan.DetectedModule,
                    DetectedIntent = plan.DetectedIntent,
                    UsedLlmPlanner = plan.UsedLlmPlanner
                };
            }

            // Step 4: Execute plan steps with full permission, validation, and confirmation checks
            return await ExecuteStepsAsync(
                plan.Steps,
                confirmedFirstStep: false,
                request,
                principal,
                userKey,
                convId,
                runId,
                plan.DetectedModule,
                plan.DetectedIntent,
                plan.UsedLlmPlanner,
                safety.RedactedInput,
                linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await RecordAuditAsync(principal, runId, "Agent.Cancelled", "Agent", "Cancelled", "Execution cancelled.", CancellationToken.None).ConfigureAwait(false);
            return new AgentRunResult
            {
                RunId = runId,
                ConversationId = request.ConversationId ?? string.Empty,
                Status = AgentExecutionStatus.Cancelled,
                Message = "Agent execution was cancelled."
            };
        }
        finally
        {
            _activeRuns.TryRemove(runId, out _);
        }
    }

    private async Task<AgentRunResult> ExecuteConfirmedTokenAsync(
        AgentRunRequest request,
        SecurityPrincipal principal,
        string userKey,
        string runId,
        CancellationToken ct)
    {
        if (!_confirmations.TryConsume(request.ConfirmationToken!, userKey, out var pending, out var reason) || pending == null)
        {
            await RecordAuditAsync(principal, runId, "Agent.ConfirmRejected", "Confirmation", "Denied", reason, ct).ConfigureAwait(false);
            return new AgentRunResult
            {
                RunId = runId,
                ConversationId = request.ConversationId ?? string.Empty,
                Status = AgentExecutionStatus.Denied,
                Message = reason
            };
        }

        var steps = new List<AgentPlannedStep>
        {
            new() { ToolName = pending.ToolName, Arguments = pending.Arguments }
        };
        steps.AddRange(pending.RemainingSteps);

        var resumedRequest = new AgentRunRequest
        {
            Instruction = $"Confirmed: {pending.ToolName}",
            Principal = principal,
            Tenant = request.Tenant,
            ConversationId = pending.ConversationId,
            DeviceId = pending.DeviceId ?? request.DeviceId
        };

        return await ExecuteStepsAsync(
            steps,
            confirmedFirstStep: true,
            resumedRequest,
            principal,
            userKey,
            pending.ConversationId,
            runId,
            pending.Module,
            "ConfirmedExecution",
            usedLlmPlanner: false,
            redactedInstruction: $"Confirmed action {pending.ToolName}",
            ct).ConfigureAwait(false);
    }

    private async Task<AgentRunResult> ExecuteStepsAsync(
        IReadOnlyList<AgentPlannedStep> steps,
        bool confirmedFirstStep,
        AgentRunRequest request,
        SecurityPrincipal principal,
        string userKey,
        string convId,
        string runId,
        string detectedModule,
        string detectedIntent,
        bool usedLlmPlanner,
        string redactedInstruction,
        CancellationToken ct)
    {
        var executedTraces = new List<AgentStepTrace>();
        var warnings = new List<string>();
        int limit = Math.Min(_options.MaxStepsPerRun, steps.Count);

        if (steps.Count > _options.MaxStepsPerRun)
            warnings.Add($"Plan exceeded MaxStepsPerRun ({_options.MaxStepsPerRun}); extra steps were truncated.");

        for (int i = 0; i < limit; i++)
        {
            ct.ThrowIfCancellationRequested();

            var step = steps[i];
            if (!_registry.TryGetTool(step.ToolName, out var tool))
            {
                return await FinalizeFailureAsync(
                    convId, userKey, principal, runId, detectedModule, detectedIntent, usedLlmPlanner,
                    AgentExecutionStatus.ValidationError,
                    $"Planned tool '{step.ToolName}' is not registered.",
                    executedTraces, warnings, redactedInstruction, ct).ConfigureAwait(false);
            }

            // Permission validation (always enforced right before execution)
            var authzDecision = _permissions.AuthorizeTool(principal, tool.Definition, request.DeviceId);
            if (!authzDecision.Allowed)
            {
                executedTraces.Add(new AgentStepTrace
                {
                    StepNumber = i + 1,
                    ToolName = tool.Definition.Name,
                    Module = tool.Definition.Module,
                    Arguments = step.Arguments,
                    AuthorizationOutcome = $"Denied: {authzDecision.Reason}",
                    Succeeded = false,
                    Summary = authzDecision.Reason,
                    ErrorCode = "PERMISSION_DENIED"
                });

                return await FinalizeFailureAsync(
                    convId, userKey, principal, runId, tool.Definition.Module, detectedIntent, usedLlmPlanner,
                    AgentExecutionStatus.Denied,
                    authzDecision.Reason,
                    executedTraces, warnings, redactedInstruction, ct).ConfigureAwait(false);
            }

            // Prompt safety check on arguments
            if (_options.EnablePromptInjectionGuard)
            {
                var argSafety = _guard.InspectArguments(step.Arguments);
                if (!argSafety.IsSafe)
                {
                    return await FinalizeFailureAsync(
                        convId, userKey, principal, runId, tool.Definition.Module, detectedIntent, usedLlmPlanner,
                        AgentExecutionStatus.BlockedPromptInjection,
                        argSafety.ViolationReason ?? "Unsafe tool arguments.",
                        executedTraces, warnings, redactedInstruction, ct).ConfigureAwait(false);
                }
            }

            // Parameter schema validation & missing information detection
            var validation = _registry.ValidateArguments(tool.Definition, step.Arguments);
            if (!validation.IsValid)
            {
                var status = validation.MissingRequiredParameters.Count > 0
                    ? AgentExecutionStatus.MissingInformation
                    : AgentExecutionStatus.ValidationError;
                var msg = string.Join(" ", validation.Errors);

                _conversations.AppendTurn(convId, userKey, new AgentConversationTurn { Role = "assistant", Content = msg });
                return new AgentRunResult
                {
                    RunId = runId,
                    ConversationId = convId,
                    Status = status,
                    Message = msg,
                    DetectedModule = tool.Definition.Module,
                    DetectedIntent = detectedIntent,
                    UsedLlmPlanner = usedLlmPlanner,
                    ExecutedSteps = executedTraces,
                    MissingInformation = validation.MissingRequiredParameters.ToList(),
                    Warnings = warnings
                };
            }

            // Confirmation gate for mutating/destructive/high-risk tools
            bool isConfirmedForThisStep = confirmedFirstStep && i == 0;
            bool needsConfirmation = (tool.Definition.RequiresConfirmation ||
                                      tool.Definition.RiskTier is AgentRiskTier.Mutating or AgentRiskTier.HighRisk)
                                     && !isConfirmedForThisStep;

            if (needsConfirmation)
            {
                var remaining = steps.Skip(i + 1).Take(Math.Max(0, limit - i - 1)).ToList();
                var pending = _confirmations.Issue(convId, userKey, tool.Definition, validation.NormalizedArguments, remaining, request.DeviceId);
                var promptMsg = pending.HumanSummary + " Submit confirmation token to proceed.";

                _conversations.AppendTurn(convId, userKey, new AgentConversationTurn { Role = "assistant", Content = promptMsg });
                var auditId = RecordLocalUsageAudit("Agent.AwaitConfirm", principal.UserName, redactedInstruction, pending.HumanSummary);
                await RecordAuditAsync(principal, runId, $"Agent.AwaitConfirm:{tool.Definition.Name}", tool.Definition.Module, "Pending", pending.HumanSummary, ct).ConfigureAwait(false);

                return new AgentRunResult
                {
                    RunId = runId,
                    ConversationId = convId,
                    Status = AgentExecutionStatus.AwaitingConfirmation,
                    Message = promptMsg,
                    DetectedModule = tool.Definition.Module,
                    DetectedIntent = detectedIntent,
                    UsedLlmPlanner = usedLlmPlanner,
                    PendingConfirmation = pending,
                    ExecutedSteps = executedTraces,
                    Warnings = warnings,
                    AuditId = auditId
                };
            }

            // Tool Execution with timeout & bounded retry ONLY for idempotent reads
            var execContext = new AgentExecutionContext
            {
                Principal = principal,
                Tenant = request.Tenant,
                ConversationId = convId,
                RunId = runId,
                IsConfirmedAction = isConfirmedForThisStep,
                DeviceId = request.DeviceId,
                CancellationToken = ct
            };

            var (toolResult, attempts) = await ExecuteWithPolicyAsync(tool, validation.NormalizedArguments, execContext).ConfigureAwait(false);

            executedTraces.Add(new AgentStepTrace
            {
                StepNumber = i + 1,
                ToolName = tool.Definition.Name,
                Module = tool.Definition.Module,
                Arguments = validation.NormalizedArguments,
                AuthorizationOutcome = "Allowed",
                Succeeded = toolResult.Success,
                Attempts = attempts,
                Summary = toolResult.Summary,
                Data = toolResult.Data,
                ErrorCode = toolResult.ErrorCode,
                Duration = toolResult.Duration
            });

            // Result verification: never report success if tool failed!
            if (!toolResult.Success)
            {
                return await FinalizeFailureAsync(
                    convId, userKey, principal, runId, tool.Definition.Module, detectedIntent, usedLlmPlanner,
                    AgentExecutionStatus.Failed,
                    $"Step {i + 1} ('{tool.Definition.Name}') failed: {toolResult.ErrorMessage ?? toolResult.Summary}",
                    executedTraces, warnings, redactedInstruction, ct).ConfigureAwait(false);
            }
        }

        // All executed steps verified succeeded
        var responseBuilder = new StringBuilder();
        foreach (var trace in executedTraces)
            responseBuilder.AppendLine($"[{trace.Module} / {trace.ToolName}] {trace.Summary}");

        var finalMessage = responseBuilder.ToString().Trim();
        var toolsSummary = string.Join(", ", executedTraces.Select(t => $"{t.ToolName}:{t.Summary}"));

        _conversations.AppendTurn(convId, userKey, new AgentConversationTurn
        {
            Role = "assistant",
            Content = finalMessage,
            ExecutedToolsSummary = toolsSummary
        });

        var successAuditId = RecordLocalUsageAudit("Agent.Execute", principal.UserName, redactedInstruction, finalMessage);
        await RecordAuditAsync(principal, runId, "Agent.Execute", detectedModule, "Success", toolsSummary, ct).ConfigureAwait(false);

        return new AgentRunResult
        {
            RunId = runId,
            ConversationId = convId,
            Status = AgentExecutionStatus.Completed,
            Message = finalMessage,
            DetectedModule = detectedModule,
            DetectedIntent = detectedIntent,
            UsedLlmPlanner = usedLlmPlanner,
            ExecutedSteps = executedTraces,
            Warnings = warnings,
            AuditId = successAuditId
        };
    }

    private async Task<(AgentToolResult Result, int Attempts)> ExecuteWithPolicyAsync(
        IAgentTool tool,
        IReadOnlyDictionary<string, object?> args,
        AgentExecutionContext context)
    {
        int maxAttempts = tool.Definition.IsIdempotentRead ? 1 + Math.Max(0, _options.MaxRetriesForReadTools) : 1;
        int attempts = 0;
        var sw = Stopwatch.StartNew();

        while (true)
        {
            attempts++;
            context.CancellationToken.ThrowIfCancellationRequested();

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.ToolTimeoutSeconds)));

            var stepContext = new AgentExecutionContext
            {
                Principal = context.Principal,
                Tenant = context.Tenant,
                ConversationId = context.ConversationId,
                RunId = context.RunId,
                IsConfirmedAction = context.IsConfirmedAction,
                DeviceId = context.DeviceId,
                CancellationToken = timeoutCts.Token
            };

            AgentToolResult res;
            try
            {
                res = await tool.ExecuteAsync(args, stepContext).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                res = AgentToolResult.Fail("TIMEOUT", $"Tool '{tool.Definition.Name}' timed out after {_options.ToolTimeoutSeconds}s.", isTransient: true);
            }
            catch (Exception ex)
            {
                res = AgentToolResult.Fail("EXECUTION_ERROR", ex.Message, isTransient: false);
            }

            if (res.Success || !tool.Definition.IsIdempotentRead || !res.IsTransientFailure || attempts >= maxAttempts)
            {
                sw.Stop();
                return (new AgentToolResult
                {
                    Success = res.Success,
                    Summary = res.Summary,
                    Data = res.Data,
                    ErrorCode = res.ErrorCode,
                    ErrorMessage = res.ErrorMessage,
                    IsTransientFailure = res.IsTransientFailure,
                    Duration = sw.Elapsed
                }, attempts);
            }

            await Task.Delay(50 * attempts, context.CancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<AgentRunResult> FinalizeFailureAsync(
        string convId,
        string userKey,
        SecurityPrincipal principal,
        string runId,
        string module,
        string intent,
        bool usedLlmPlanner,
        AgentExecutionStatus status,
        string message,
        List<AgentStepTrace> executedTraces,
        List<string> warnings,
        string redactedInstruction,
        CancellationToken ct)
    {
        _conversations.AppendTurn(convId, userKey, new AgentConversationTurn
        {
            Role = "assistant",
            Content = message
        });

        var auditId = RecordLocalUsageAudit($"Agent.{status}", principal.UserName, redactedInstruction, message);
        await RecordAuditAsync(principal, runId, $"Agent.{status}", module, status.ToString(), message, ct).ConfigureAwait(false);

        return new AgentRunResult
        {
            RunId = runId,
            ConversationId = convId,
            Status = status,
            Message = message,
            DetectedModule = module,
            DetectedIntent = intent,
            UsedLlmPlanner = usedLlmPlanner,
            ExecutedSteps = executedTraces,
            Warnings = warnings,
            AuditId = auditId
        };
    }

    private long RecordLocalUsageAudit(string feature, string userName, string redactedPrompt, string summary)
    {
        var id = Interlocked.Increment(ref _nextAuditId);
        _usageAudit.Enqueue(new AiUsageAuditEntry
        {
            Id = id,
            ProviderKey = "AGENT",
            FeatureName = feature,
            UserName = userName,
            RedactedPrompt = SensitiveDataRedactor.Redact(redactedPrompt),
            ResponseSummary = SensitiveDataRedactor.Redact(summary),
            IsAdvisoryOnly = true,
            RequiresHumanReview = false
        });
        while (_usageAudit.Count > 500 && _usageAudit.TryDequeue(out _)) { }
        return id;
    }

    private Task RecordAuditAsync(
        SecurityPrincipal principal,
        string runId,
        string action,
        string resource,
        string outcome,
        string? details,
        CancellationToken ct)
    {
        if (_audit == null) return Task.CompletedTask;
        return _audit.RecordAsync(new SecurityAuditEvent(
            DateTimeOffset.UtcNow,
            principal.UserName,
            action,
            resource,
            outcome,
            runId,
            SensitiveDataRedactor.Redact(details),
            principal.SourceIp), ct);
    }

    private static string GetPrincipalKey(SecurityPrincipal principal) =>
        string.IsNullOrWhiteSpace(principal.UserId) ? principal.UserName : principal.UserId;
}
