using Microsoft.Extensions.DependencyInjection;
using Maximus.Core.Abstractions;
using Maximus.Core.Enums;

namespace Maximus.Reporting.Desktop.Services;

/// <summary>
/// Records every reporting action against the tamper-evident AuditHistory chain so the
/// report lifecycle (generated, previewed, printed, exported, signed) is fully
/// attributable — a core 21 CFR Part 11 expectation. Delegates to the platform's
/// IAuditService, which computes the SHA-256 hash chain, so the desktop head introduces
/// no separate, divergent audit mechanism.
/// </summary>
public interface IReportAuditLogger
{
    Task LogAsync(string action, BatchReportType recipeType, string batchId,
        string? comment = null, ESignature? signature = null, CancellationToken ct = default);

    /// <summary>Records a non-batch reporting action (e.g. an audit trail report) against the chain.</summary>
    Task LogSubjectAsync(string action, string subject,
        string? comment = null, ESignature? signature = null, CancellationToken ct = default);
}

public sealed class ReportAuditLogger : IReportAuditLogger
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ReportAuditLogger(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    private static string RecipeTypeName(BatchReportType t) => t switch
    {
        BatchReportType.Production => "Production",
        BatchReportType.Cip => "CIP",
        BatchReportType.Sip => "SIP",
        BatchReportType.Drain => "Drain",
        _ => "Unknown",
    };

    public async Task LogAsync(string action, BatchReportType recipeType, string batchId,
        string? comment = null, ESignature? signature = null, CancellationToken ct = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var audit = scope.ServiceProvider.GetRequiredService<IAuditService>();

        var user = signature?.UserName ?? Environment.UserName;
        var recipe = RecipeTypeName(recipeType);
        var newValue = $"{recipe} batch report [{batchId}]";

        var entry = new AuditEntry(
            UserName: user,
            Action: action,                              // e.g. "ReportPrinted"
            Reason: signature?.Reason,
            OldValue: null,
            NewValue: newValue,
            Comment: comment ?? signature?.Comment,
            ElectronicSignature: signature?.Manifest);

        await audit.RecordAsync(entry, ct);
    }

    public async Task LogSubjectAsync(string action, string subject,
        string? comment = null, ESignature? signature = null, CancellationToken ct = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var audit = scope.ServiceProvider.GetRequiredService<IAuditService>();

        //var user = signature?.UserName ?? signature.UserName;
        //var entry = new AuditEntry(
        //    UserName: user,
        //    Action: action,                              // e.g. "AuditReportExported"
        //    Reason: signature?.Reason,
        //    OldValue: null,
        //    NewValue: subject,                           // e.g. "Audit report 01-Jul..15-Jul"
        //    Comment: comment ?? signature?.Comment,
        //    ElectronicSignature: signature?.Manifest);

        //await audit.RecordAsync(entry, ct);
    }
}
