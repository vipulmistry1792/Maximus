using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Reports;

namespace Maximus.Reporting.Engine.Scheduling
{
    public sealed class InMemoryScheduleIdempotencyStore : IScheduleIdempotencyStore
    {
        private readonly ConcurrentDictionary<string, ScheduleRunRecord> _succeeded =
            new ConcurrentDictionary<string, ScheduleRunRecord>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentQueue<ScheduleRunRecord> _history = new();

        public bool HasSucceeded(string idempotencyKey) =>
            _succeeded.ContainsKey(idempotencyKey);

        public void Record(ScheduleRunRecord run)
        {
            _history.Enqueue(run);
            if (run.Status.Equals("Succeeded", StringComparison.OrdinalIgnoreCase))
                _succeeded[run.IdempotencyKey] = run;
        }

        public IReadOnlyList<ScheduleRunRecord> GetHistory() => _history.ToList();
    }

    /// <summary>
    /// Executes scheduled reports with idempotency keys, bounded retries, SHA-256 integrity,
    /// folder drop, optional email delivery, and full execution audit logging.
    /// </summary>
    public sealed class ReportSchedulerEngine
    {
        private readonly UniversalReportExecutor _executor;
        private readonly UniversalReportFactory _factory;
        private readonly IScheduleIdempotencyStore _store;
        private readonly IScheduleEmailSender? _emailSender;

        public ReportSchedulerEngine(
            UniversalReportExecutor executor,
            UniversalReportFactory factory,
            IScheduleIdempotencyStore? store = null,
            IScheduleEmailSender? emailSender = null)
        {
            _executor = executor ?? throw new ArgumentNullException(nameof(executor));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _store = store ?? new InMemoryScheduleIdempotencyStore();
            _emailSender = emailSender;
        }

        public static string ComputeIdempotencyKey(ReportScheduleDefinition schedule, string windowKey) =>
            $"{schedule.ScheduleKey.Trim()}::{windowKey.Trim()}";

        public IReadOnlyList<ScheduleRunRecord> GetAuditHistory() => _store.GetHistory();

        public async Task<ScheduleRunRecord> ExecuteScheduleAsync(
            ReportScheduleDefinition schedule,
            string windowKey,
            string? workerNodeId = null,
            Func<int, Task>? transientFaultInjector = null,
            CancellationToken ct = default)
        {
            if (schedule == null) throw new ArgumentNullException(nameof(schedule));
            var node = string.IsNullOrWhiteSpace(workerNodeId) ? Environment.MachineName : workerNodeId!;
            var idempKey = ComputeIdempotencyKey(schedule, windowKey);
            var started = DateTimeOffset.UtcNow;

            if (_store.HasSucceeded(idempKey))
            {
                var skipped = new ScheduleRunRecord
                {
                    ScheduleKey = schedule.ScheduleKey,
                    IdempotencyKey = idempKey,
                    WorkerNodeId = node,
                    AttemptNumber = 0,
                    Status = "Skipped",
                    StartedAtUtc = started,
                    CompletedAtUtc = DateTimeOffset.UtcNow
                };
                _store.Record(skipped);
                return skipped;
            }

            int maxAttempts = Math.Max(1, schedule.MaxRetries);
            Exception? lastError = null;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    if (transientFaultInjector != null)
                        await transientFaultInjector(attempt).ConfigureAwait(false);

                    var payload = await _executor.LoadPayloadAsync(
                        schedule.ReportKey,
                        schedule.Parameters,
                        schedule.TemplateKey,
                        $"Scheduler:{node}",
                        ct).ConfigureAwait(false);

                    var doc = _factory.CreateReport(payload);
                    var formats = (schedule.OutputFormatsCsv ?? "PDF")
                        .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(f => f.Trim())
                        .ToList();
                    if (formats.Count == 0) formats.Add("PDF");

                    var artifacts = new List<ScheduledArtifact>(formats.Count);
                    var paths = new List<string>();
                    string? primarySha = null;

                    foreach (var fmt in formats)
                    {
                        var exported = UniversalReportFactory.Export(doc, fmt);
                        primarySha ??= exported.Sha256Hex;
                        var safeWindow = windowKey.Replace(":", "-").Replace("/", "-").Replace("\\", "-");
                        var fileName = $"{schedule.ScheduleKey}_{safeWindow}{exported.FileExtension}";
                        artifacts.Add(new ScheduledArtifact
                        {
                            FileName = fileName,
                            Format = fmt,
                            Bytes = exported.Bytes,
                            Sha256Hex = exported.Sha256Hex
                        });

                        if ((schedule.DeliveryMode.Equals("Folder", StringComparison.OrdinalIgnoreCase) ||
                             schedule.DeliveryMode.Equals("Both", StringComparison.OrdinalIgnoreCase)) &&
                            !string.IsNullOrWhiteSpace(schedule.DeliveryFolder))
                        {
                            if (!Directory.Exists(schedule.DeliveryFolder!))
                                Directory.CreateDirectory(schedule.DeliveryFolder!);
                            var full = Path.Combine(schedule.DeliveryFolder!, fileName);
                            File.WriteAllBytes(full, exported.Bytes);
                            paths.Add(full);
                        }
                    }

                    if ((schedule.DeliveryMode.Equals("Email", StringComparison.OrdinalIgnoreCase) ||
                         schedule.DeliveryMode.Equals("Both", StringComparison.OrdinalIgnoreCase)) &&
                        !string.IsNullOrWhiteSpace(schedule.EmailRecipients) &&
                        _emailSender != null)
                    {
                        await _emailSender.SendAsync(
                            schedule.EmailRecipients!,
                            $"[Maximus Report] {schedule.Name} ({windowKey})",
                            $"Automated report '{schedule.ReportKey}' for window '{windowKey}'.",
                            artifacts,
                            ct).ConfigureAwait(false);
                    }

                    var ok = new ScheduleRunRecord
                    {
                        ScheduleKey = schedule.ScheduleKey,
                        IdempotencyKey = idempKey,
                        WorkerNodeId = node,
                        AttemptNumber = attempt,
                        Status = "Succeeded",
                        OutputPaths = paths,
                        Sha256Hex = primarySha,
                        StartedAtUtc = started,
                        CompletedAtUtc = DateTimeOffset.UtcNow
                    };
                    _store.Record(ok);
                    return ok;
                }
                catch (Exception ex) when (attempt < maxAttempts && !ct.IsCancellationRequested)
                {
                    lastError = ex;
                    await Task.Delay(50 * attempt, ct).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    break;
                }
            }

            var failed = new ScheduleRunRecord
            {
                ScheduleKey = schedule.ScheduleKey,
                IdempotencyKey = idempKey,
                WorkerNodeId = node,
                AttemptNumber = maxAttempts,
                Status = "Failed",
                ErrorMessage = lastError?.Message,
                StartedAtUtc = started,
                CompletedAtUtc = DateTimeOffset.UtcNow
            };
            _store.Record(failed);
            return failed;
        }
    }
}
