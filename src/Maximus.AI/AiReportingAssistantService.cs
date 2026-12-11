using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Models;
using Maximus.Reporting.Engine.Reports;

namespace Maximus.AI;

/// <summary>
/// Advisory AI Reporting Assistant.
/// Performs natural-language search over the configured <see cref="ReportCatalogEntry"/> catalog,
/// redacted report summarization, and anomaly explanation. Never executes unrestricted SQL and
/// never auto-approves GMP records.
/// </summary>
public sealed class AiReportingAssistantService
{
    private readonly AiProviderConfig _provider;
    private readonly IAiCompletionClient _client;
    private readonly ConcurrentQueue<AiUsageAuditEntry> _auditLog = new();
    private long _nextAuditId = 1;

    public AiReportingAssistantService(
        AiProviderConfig? provider = null,
        IAiCompletionClient? client = null)
    {
        _provider = provider ?? new AiProviderConfig();
        _client = client ?? new HttpOpenAiCompatibleClient();
    }

    public IReadOnlyList<NaturalLanguageSearchMatch> SearchReportsByNaturalLanguage(
        string query,
        IEnumerable<ReportCatalogEntry> catalog,
        string userName = "user")
    {
        if (string.IsNullOrWhiteSpace(query) || catalog == null)
            return Array.Empty<NaturalLanguageSearchMatch>();

        var redacted = _provider.RedactSensitiveData ? SensitiveDataRedactor.Redact(query) : query;
        var tokens = redacted.ToLowerInvariant()
            .Split(new[] { ' ', ',', '.', '?', '!' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= 2)
            .Distinct()
            .ToArray();

        var matches = new List<NaturalLanguageSearchMatch>();
        foreach (var r in catalog)
        {
            var haystack = $"{r.ReportKey} {r.DisplayName} {r.Category} {r.Description} {r.ScopeMode}".ToLowerInvariant();
            int hits = tokens.Count(t => haystack.Contains(t));
            if (hits == 0) continue;

            matches.Add(new NaturalLanguageSearchMatch
            {
                ReportKey = r.ReportKey,
                DisplayName = r.DisplayName,
                Category = r.Category,
                Score = Math.Round((double)hits / Math.Max(1, tokens.Length), 3),
                MatchedReason = $"Matched {hits}/{tokens.Length} keyword(s)"
            });
        }

        var ordered = matches.OrderByDescending(m => m.Score).ThenBy(m => m.DisplayName).ToList();
        RecordAudit("NLSearch", userName, redacted, $"Matched {ordered.Count} catalog report(s).");
        return ordered;
    }

    public async Task<AiInsightResult> SummarizePayloadAsync(
        UniversalReportPayload payload,
        string userName,
        CancellationToken ct = default)
    {
        if (payload == null) throw new ArgumentNullException(nameof(payload));

        var highlights = new List<string>();
        var sb = new StringBuilder();
        sb.AppendLine($"Report={payload.ReportKey}, Title={payload.DisplayTitle}, Batch={payload.BatchId}, Machine={payload.Machine}, Approved={payload.IsApproved}");

        int totalRows = 0;
        foreach (var kv in payload.DynamicTables)
        {
            int rows = kv.Value.Rows.Count;
            totalRows += rows;
            sb.AppendLine($"Table '{kv.Key}': {rows} row(s).");
            highlights.Add($"{kv.Key}: {rows} row(s)");
        }

        // Scan configured OutOfSpecRules deterministically
        int oosCount = 0;
        if (payload.Template != null)
        {
            foreach (var sec in payload.Template.Sections)
            {
                var key = string.IsNullOrWhiteSpace(sec.TableSource) ? sec.SectionKey : sec.TableSource;
                if (!payload.DynamicTables.TryGetValue(key, out var dt)) continue;

                foreach (var f in sec.Fields.Where(x => !string.IsNullOrWhiteSpace(x.OutOfSpecRule)))
                {
                    if (!dt.Columns.Contains(f.SourceField)) continue;
                    foreach (DataRow dr in dt.Rows)
                    {
                        if (FormulaAndRuleEvaluator.IsOutOfSpec(dr[f.SourceField], f.OutOfSpecRule))
                            oosCount++;
                    }
                }
            }
        }

        if (oosCount > 0)
            highlights.Add($"Detected {oosCount} out-of-spec value(s) requiring human review.");

        var rawPrompt = $"Summarize report telemetry ({totalRows} total rows, {oosCount} out-of-spec): {sb}";
        var prompt = _provider.RedactSensitiveData ? SensitiveDataRedactor.Redact(rawPrompt) : rawPrompt;

        var completion = await _client.CompleteAsync(
            _provider,
            "You are an advisory pharma/industrial reporting assistant. Never invent data or recommend bypassing GMP review.",
            prompt,
            ct).ConfigureAwait(false);

        var audit = RecordAudit("Summary", userName, prompt, completion);
        return new AiInsightResult
        {
            AuditId = audit.Id,
            FeatureName = "Summary",
            SummaryText = $"{completion} (Rows: {totalRows}, Out-of-spec: {oosCount})",
            Highlights = highlights,
            IsAdvisoryOnly = true,
            RequiresHumanReview = true
        };
    }

    public void MarkHumanReviewed(long auditId, string reviewerUserName, string decision)
    {
        if (string.IsNullOrWhiteSpace(reviewerUserName))
            throw new ArgumentException("Reviewer identity required.", nameof(reviewerUserName));

        var entry = _auditLog.FirstOrDefault(a => a.Id == auditId)
                    ?? throw new KeyNotFoundException($"AI audit record {auditId} not found.");
        entry.HumanReviewedBy = reviewerUserName.Trim();
        entry.HumanReviewedAtUtc = DateTimeOffset.UtcNow;
        entry.HumanDecision = decision;
    }

    public IReadOnlyList<AiUsageAuditEntry> GetAuditLog() => _auditLog.ToList();

    private AiUsageAuditEntry RecordAudit(string feature, string userName, string redactedPrompt, string responseSummary)
    {
        var entry = new AiUsageAuditEntry
        {
            Id = Interlocked.Increment(ref _nextAuditId) - 1,
            ProviderKey = _provider.ProviderKey,
            FeatureName = feature,
            UserName = string.IsNullOrWhiteSpace(userName) ? "anonymous" : userName.Trim(),
            RedactedPrompt = redactedPrompt,
            ResponseSummary = responseSummary,
            IsAdvisoryOnly = true,
            RequiresHumanReview = true,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        _auditLog.Enqueue(entry);
        return entry;
    }
}
