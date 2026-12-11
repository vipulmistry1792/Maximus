using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.AI.Agent;

/// <summary>
/// Plans single-step or multi-step tool execution plans from natural language.
/// Uses the configured external/local LLM when available and strictly falls back to a
/// deterministic offline keyword + parameter extractor whenever offline or unreachable.
/// </summary>
public sealed class AgentPlanner
{
    private static readonly Regex BatchIdRegex = new(@"\b(BATCH[-_A-Z0-9]+|[A-Z]{2,5}[-_]\d{2,6})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex QuotedValueRegex = new(@"['""]([^'""]{2,120})['""]", RegexOptions.Compiled);
    private static readonly Regex ReportKeyRegex = new(@"\breport[_\s-]*key\s*[:=]\s*([A-Za-z0-9_.\-]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly AiProviderConfig _provider;
    private readonly IAiCompletionClient _client;
    private readonly int _maxSteps;

    public AgentPlanner(AiProviderConfig provider, IAiCompletionClient client, int maxSteps = 6)
    {
        _provider = provider;
        _client = client;
        _maxSteps = Math.Max(1, maxSteps);
    }

    public async Task<AgentPlan> CreatePlanAsync(
        string redactedInstruction,
        IReadOnlyList<AgentToolDefinition> authorizedTools,
        IReadOnlyList<AgentConversationTurn> history,
        CancellationToken ct)
    {
        if (authorizedTools.Count == 0)
        {
            return new AgentPlan
            {
                DetectedModule = "Security",
                DetectedIntent = "NoAuthorizedTools",
                Reasoning = "No tools are authorized for the current principal."
            };
        }

        if (_provider.ProviderKind != AiProviderKind.LocalOffline &&
            !string.IsNullOrWhiteSpace(_provider.EndpointUrl))
        {
            try
            {
                var llmPlan = await TryPlanWithLlmAsync(redactedInstruction, authorizedTools, history, ct).ConfigureAwait(false);
                if (llmPlan != null && (llmPlan.Steps.Count > 0 || llmPlan.MissingInformation.Count > 0))
                    return llmPlan;
            }
            catch
            {
                // Graceful production fallback: offline/deterministic planner continues working when AI provider is down
            }
        }

        return BuildDeterministicPlan(redactedInstruction, authorizedTools, history);
    }

    private async Task<AgentPlan?> TryPlanWithLlmAsync(
        string redactedInstruction,
        IReadOnlyList<AgentToolDefinition> authorizedTools,
        IReadOnlyList<AgentConversationTurn> history,
        CancellationToken ct)
    {
        var toolCatalogJson = JsonSerializer.Serialize(authorizedTools.Select(t => new
        {
            t.Name,
            t.Module,
            t.Category,
            t.Description,
            t.RequiresConfirmation,
            Parameters = t.Parameters.Select(p => new { p.Name, p.Type, p.Required, p.Description, p.AllowedValues })
        }));

        var recentHistory = string.Join("\n", history.TakeLast(4).Select(h => $"{h.Role}: {h.Content}"));
        var systemPrompt =
            "You are the Maximus Autonomous Application Agent Planner. " +
            "Return ONLY valid JSON with fields: {\"detectedModule\":string,\"detectedIntent\":string,\"reasoning\":string," +
            "\"missingInformation\":[string],\"steps\":[{\"toolName\":string,\"arguments\":{}}]}. " +
            $"Never invent tool names outside the provided catalog. Max {_maxSteps} steps. " +
            "Catalog: " + toolCatalogJson;

        var userPrompt = string.IsNullOrWhiteSpace(recentHistory)
            ? redactedInstruction
            : $"Conversation context:\n{recentHistory}\n\nCurrent instruction: {redactedInstruction}";

        var raw = await _client.CompleteAsync(_provider, systemPrompt, userPrompt, ct).ConfigureAwait(false);
        var extractedJson = ExtractJsonObject(raw);
        if (string.IsNullOrWhiteSpace(extractedJson)) return null;

        using var doc = JsonDocument.Parse(extractedJson);
        var root = doc.RootElement;
        var module = root.TryGetProperty("detectedModule", out var m) ? m.GetString() ?? "General" : "General";
        var intent = root.TryGetProperty("detectedIntent", out var it) ? it.GetString() ?? "Execute" : "Execute";
        var reasoning = root.TryGetProperty("reasoning", out var r) ? r.GetString() ?? string.Empty : string.Empty;

        var missing = new List<string>();
        if (root.TryGetProperty("missingInformation", out var mi) && mi.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in mi.EnumerateArray())
            {
                var s = item.GetString();
                if (!string.IsNullOrWhiteSpace(s)) missing.Add(s);
            }
        }

        var steps = new List<AgentPlannedStep>();
        if (root.TryGetProperty("steps", out var st) && st.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in st.EnumerateArray())
            {
                if (steps.Count >= _maxSteps) break;
                var toolName = item.TryGetProperty("toolName", out var tn) ? tn.GetString() : null;
                if (string.IsNullOrWhiteSpace(toolName)) continue;

                var args = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                if (item.TryGetProperty("arguments", out var argObj) && argObj.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in argObj.EnumerateObject())
                        args[prop.Name] = prop.Value.Clone();
                }

                steps.Add(new AgentPlannedStep { ToolName = toolName, Arguments = args });
            }
        }

        return new AgentPlan
        {
            DetectedModule = module,
            DetectedIntent = intent,
            Reasoning = reasoning,
            Steps = steps,
            MissingInformation = missing,
            UsedLlmPlanner = true
        };
    }

    public AgentPlan BuildDeterministicPlan(
        string instruction,
        IReadOnlyList<AgentToolDefinition> authorizedTools,
        IReadOnlyList<AgentConversationTurn> history)
    {
        var clauses = instruction
            .Split(new[] { " and then ", " then ", " and ", ";", "\n" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(c => c.Length >= 3)
            .ToArray();
        if (clauses.Length == 0) clauses = new[] { instruction };

        var steps = new List<AgentPlannedStep>();
        var selectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var clause in clauses)
        {
            if (steps.Count >= _maxSteps) break;
            var best = ScoreBestTool(clause, authorizedTools, selectedNames);
            if (best != null)
            {
                selectedNames.Add(best.Name);
                var args = ExtractArgumentsForTool(instruction, clause, best, history);
                steps.Add(new AgentPlannedStep { ToolName = best.Name, Arguments = args });
            }
        }

        // If clause splitting missed multi-clause phrasing, fallback to scoring whole instruction
        if (steps.Count == 0)
        {
            var bestWhole = ScoreBestTool(instruction, authorizedTools, selectedNames);
            if (bestWhole != null)
            {
                steps.Add(new AgentPlannedStep
                {
                    ToolName = bestWhole.Name,
                    Arguments = ExtractArgumentsForTool(instruction, instruction, bestWhole, history)
                });
            }
        }

        var primaryTool = steps.Count > 0
            ? authorizedTools.FirstOrDefault(t => t.Name.Equals(steps[0].ToolName, StringComparison.OrdinalIgnoreCase))
            : null;

        return new AgentPlan
        {
            DetectedModule = primaryTool?.Module ?? "General",
            DetectedIntent = primaryTool?.Category ?? (steps.Count > 0 ? "MultiStep" : "Unmatched"),
            Reasoning = steps.Count > 0
                ? $"Deterministic planner matched {steps.Count} step(s)."
                : "No authorized tool matched the request.",
            Steps = steps,
            UsedLlmPlanner = false
        };
    }

    private static AgentToolDefinition? ScoreBestTool(
        string clause,
        IReadOnlyList<AgentToolDefinition> tools,
        HashSet<string> alreadyChosen)
    {
        var lower = clause.ToLowerInvariant();
        var tokens = lower
            .Split(new[] { ' ', ',', '.', ':', '?', '!', '(', ')', '/' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= 2)
            .Distinct()
            .ToArray();

        AgentToolDefinition? best = null;
        double bestScore = 0;

        foreach (var tool in tools)
        {
            if (alreadyChosen.Contains(tool.Name)) continue;

            double score = 0;
            if (lower.Contains(tool.Name.ToLowerInvariant())) score += 8;

            var haystack = $"{tool.Name} {tool.Module} {tool.Category} {tool.Description} {string.Join(' ', tool.Keywords)}".ToLowerInvariant();
            foreach (var kw in tool.Keywords)
            {
                if (!string.IsNullOrWhiteSpace(kw) && lower.Contains(kw.ToLowerInvariant()))
                    score += 3.0;
            }

            foreach (var tok in tokens)
            {
                if (haystack.Contains(tok))
                    score += 1.0;
            }

            if (score > bestScore && score >= 2.0)
            {
                bestScore = score;
                best = tool;
            }
        }

        return best;
    }

    private static Dictionary<string, object?> ExtractArgumentsForTool(
        string fullInstruction,
        string clause,
        AgentToolDefinition tool,
        IReadOnlyList<AgentConversationTurn> history)
    {
        var args = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        foreach (var param in tool.Parameters)
        {
            // Explicit key=value or key: value syntax
            var explicitMatch = Regex.Match(fullInstruction, $@"\b{Regex.Escape(param.Name)}\s*[:=]\s*([^\s,;]+)", RegexOptions.IgnoreCase);
            if (explicitMatch.Success)
            {
                args[param.Name] = explicitMatch.Groups[1].Value;
                continue;
            }

            var pLower = param.Name.ToLowerInvariant();
            if (pLower.Contains("query") || pLower == "q" || pLower.Contains("search") || pLower.Contains("filter"))
            {
                var qMatch = QuotedValueRegex.Match(clause);
                args[param.Name] = qMatch.Success ? qMatch.Groups[1].Value : clause.Trim();
            }
            else if (pLower.Contains("batch"))
            {
                var bMatch = BatchIdRegex.Match(fullInstruction);
                if (!bMatch.Success && history.Count > 0)
                {
                    foreach (var turn in history.Reverse())
                    {
                        bMatch = BatchIdRegex.Match(turn.Content);
                        if (bMatch.Success) break;
                    }
                }
                if (bMatch.Success) args[param.Name] = bMatch.Groups[1].Value;
            }
            else if (pLower.Contains("reportkey") || pLower == "key")
            {
                var rMatch = ReportKeyRegex.Match(fullInstruction);
                if (!rMatch.Success && history.Count > 0)
                {
                    foreach (var turn in history.Reverse())
                    {
                        rMatch = ReportKeyRegex.Match(turn.Content);
                        if (rMatch.Success) break;
                    }
                }
                if (rMatch.Success) args[param.Name] = rMatch.Groups[1].Value;
            }
            else if (param.DefaultValue != null)
            {
                args[param.Name] = param.DefaultValue;
            }
        }

        return args;
    }

    private static string? ExtractJsonObject(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        int start = raw.IndexOf('{');
        int end = raw.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        return raw.Substring(start, end - start + 1);
    }
}
