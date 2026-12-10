using System.Text;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Security;

namespace Maximus.Infrastructure.Csv;

/// <summary>
/// Daily CSV logger. Writes one file per day named by the configured pattern
/// (default yyyyMMdd -> 20260708.csv) with the required fields:
///   Timestamp, Machine, TagName, Value, Quality, SourceTimestamp, Status
/// Implements ITagDataSink so it participates in the pipeline fan-out, and
/// ICsvTagLogger for direct use. Writes are serialized per file via a lock and
/// use invariant formatting; the header is written once when a new file is created.
/// This is NOT the durable system of record (name does not contain "Sql"), so a CSV
/// failure never triggers store-and-forward.
/// </summary>
public sealed class CsvTagLogger : ICsvTagLogger, ITagDataSink
{
    private readonly CsvOptions _opt;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _currentPath;
    public string Name => "CsvTagLogger";

    public CsvTagLogger(CsvOptions opt) => _opt = opt;

    public Task WriteBatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct) => WriteAsync(batch, ct);

    public async Task WriteAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
    {
        if (!_opt.Enabled || batch.Count == 0) return;
        Directory.CreateDirectory(_opt.Directory);
        var path = Path.Combine(_opt.Directory, DateTime.Now.ToString(_opt.FilePattern) + ".csv");

        var sb = new StringBuilder();
        await _gate.WaitAsync(ct);
        try
        {
            var newFile = !File.Exists(path);
            if (newFile && _opt.WriteHeader)
                sb.AppendLine("Timestamp,Machine,TagName,Value,Quality,SourceTimestamp,Status");

            foreach (var r in batch)
            {
                sb.Append(Now()).Append(',')
                  .Append(Esc(r.Machine)).Append(',')
                  .Append(Esc(r.TagName)).Append(',')
                  .Append(Esc(r.Value?.ToString())).Append(',')
                  .Append(r.Quality).Append(',')
                  .Append(r.SourceTimestamp.ToString("O")).Append(',')
                  .Append(Esc(r.Status))
                  .Append('\n');
            }
            await File.AppendAllTextAsync(path, sb.ToString(), Encoding.UTF8, ct);
            _currentPath = path;
        }
        finally { _gate.Release(); }
    }

    private static string Now() => DateTimeOffset.Now.ToString("O");

    public static string Esc(string? v)
    {
        if (string.IsNullOrEmpty(v)) return "";
        string safe = DomainValidation.SanitizeSpreadsheetCell(v);
        if (safe.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return safe;
        return "\"" + safe.Replace("\"", "\"\"") + "\"";
    }
}
