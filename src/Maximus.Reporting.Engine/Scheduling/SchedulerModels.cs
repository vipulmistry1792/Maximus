using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.Reporting.Engine.Scheduling
{
    public enum ScheduleKind
    {
        Daily,
        Weekly,
        Monthly,
        ShiftEnd,
        BatchCompletion,
        Cron
    }

    public sealed class ReportScheduleDefinition
    {
        public string ScheduleKey { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ReportKey { get; set; } = string.Empty;
        public string? TemplateKey { get; set; }
        public ScheduleKind ScheduleType { get; set; } = ScheduleKind.Daily;
        public string CronOrTimeExpr { get; set; } = "0 0 * * *";
        public string OutputFormatsCsv { get; set; } = "PDF";
        public string DeliveryMode { get; set; } = "Folder"; // Folder | Email | Both
        public string? DeliveryFolder { get; set; }
        public string? EmailRecipients { get; set; }
        public int MaxRetries { get; set; } = 3;
        public long? SiteConfigurationId { get; set; }
        public bool IsActive { get; set; } = true;
        public Dictionary<string, object?> Parameters { get; set; } =
            new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class ScheduleRunRecord
    {
        public string ScheduleKey { get; set; } = string.Empty;
        public string IdempotencyKey { get; set; } = string.Empty;
        public string WorkerNodeId { get; set; } = Environment.MachineName;
        public int AttemptNumber { get; set; }
        public string Status { get; set; } = "Succeeded"; // Succeeded | Failed | Skipped
        public List<string> OutputPaths { get; set; } = new();
        public string? Sha256Hex { get; set; }
        public string? ErrorMessage { get; set; }
        public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset CompletedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    }

    public sealed class ScheduledArtifact
    {
        public string FileName { get; set; } = string.Empty;
        public string Format { get; set; } = "pdf";
        public byte[] Bytes { get; set; } = Array.Empty<byte>();
        public string Sha256Hex { get; set; } = string.Empty;
    }

    public interface IScheduleIdempotencyStore
    {
        bool HasSucceeded(string idempotencyKey);
        void Record(ScheduleRunRecord run);
        IReadOnlyList<ScheduleRunRecord> GetHistory();
    }

    public interface IScheduleEmailSender
    {
        Task SendAsync(
            string recipients,
            string subject,
            string body,
            IReadOnlyList<ScheduledArtifact> attachments,
            CancellationToken ct = default);
    }
}
