using System;
using System.Collections.Generic;

namespace Maximus.AI;

public enum AiProviderKind
{
    LocalOffline,
    LocalOllama,
    OpenAICompatible,
    AzureOpenAI,
    Gemini
}

public sealed class AiProviderConfig
{
    public string ProviderKey { get; set; } = "LOCAL-OFFLINE";
    public AiProviderKind ProviderKind { get; set; } = AiProviderKind.LocalOffline;
    public string? EndpointUrl { get; set; }
    public string ModelName { get; set; } = "maximus-local-advisory";
    public string? ApiKey { get; set; }
    public bool RedactSensitiveData { get; set; } = true;
}

public sealed class AiUsageAuditEntry
{
    public long Id { get; set; }
    public string ProviderKey { get; set; } = string.Empty;
    public string FeatureName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string RedactedPrompt { get; set; } = string.Empty;
    public string ResponseSummary { get; set; } = string.Empty;
    public bool IsAdvisoryOnly { get; set; } = true;
    public bool RequiresHumanReview { get; set; } = true;
    public string? HumanReviewedBy { get; set; }
    public DateTimeOffset? HumanReviewedAtUtc { get; set; }
    public string? HumanDecision { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AiInsightResult
{
    public long AuditId { get; set; }
    public string FeatureName { get; set; } = string.Empty;
    public string SummaryText { get; set; } = string.Empty;
    public List<string> Highlights { get; set; } = new();
    public bool IsAdvisoryOnly { get; set; } = true;
    public bool RequiresHumanReview { get; set; } = true;
    public string Disclaimer { get; set; } = "Advisory AI output — verify against validated GMP records; AI cannot approve GMP batches or execute raw SQL.";
}

public sealed class NaturalLanguageSearchMatch
{
    public string ReportKey { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public double Score { get; set; }
    public string MatchedReason { get; set; } = string.Empty;
}
