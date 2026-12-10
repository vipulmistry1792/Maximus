using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
namespace Maximus.Application.Diagnostics
{
    /// <summary>
    /// Dedicated logger for SQL operations. Everything written through this class carries the
    /// <see cref="DiagnosticEvents.SqlCategory"/> category ("Maximus.SQL"), so the SerilogConfigurator
    /// can route those and only those events to the SQL log folder.
    ///
    /// The class is a THIN wrapper. It does not open connections, does not execute anything, and
    /// does not add per-statement overhead when SQL diagnostics are not enabled — only the
    /// timing (<see cref="Stopwatch.GetTimestamp"/>) is cheap. It never logs connection strings,
    /// passwords, or bound parameter values that could contain secrets.
    ///
    /// Registered as a singleton in <c>DependencyInjection.AddCcs</c>. Inject where needed.
    /// </summary>
    public sealed class SqlLogger
    {
        private readonly ILogger _log;
        private readonly int _slowThresholdMs;

        public SqlLogger(ILoggerFactory loggerFactory, int slowThresholdMs = 250)
        {
            _log = loggerFactory.CreateLogger(DiagnosticEvents.SqlCategory);
            _slowThresholdMs = slowThresholdMs;
        }

        /// <summary>Starts a timed SQL scope. Dispose the return value to log the operation.</summary>
        public Timed Begin(string operation, string table, string opType,
            string? sqlStatement = null, IReadOnlyDictionary<string, object?>? parameters = null,
            string? correlationId = null)
            => new(this, operation, table, opType, sqlStatement, parameters, correlationId);

        /// <summary>Logs a single operation. Prefer <see cref="Begin"/> for timed ones.</summary>
        public void LogSuccess(string operation, string table, string opType,
            long elapsedMs, IReadOnlyDictionary<string, object?>? parameters = null,
            string? correlationId = null)
        {
            var scope = correlationId is null
                ? null
                : _log.BeginScope(new Dictionary<string, object>
                { [DiagnosticEvents.CorrelationIdProperty] = correlationId });
            try
            {
                _log.LogInformation(
                    "{Event} Operation={Operation} Table={Table} OpType={OpType} " +
                    "ElapsedMs={ElapsedMs} Result=Success Params={Params}",
                    DiagnosticEvents.SqlOperation, operation, table, opType,
                    elapsedMs, Format(parameters));

                if (elapsedMs > _slowThresholdMs)
                    _log.LogWarning(
                        "{Event} Operation={Operation} Table={Table} ElapsedMs={ElapsedMs} " +
                        "ThresholdMs={ThresholdMs}",
                        DiagnosticEvents.SqlSlowQuery, operation, table, elapsedMs, _slowThresholdMs);
            }
            finally { scope?.Dispose(); }
        }

        /// <summary>Logs a failed operation with the full exception.</summary>
        public void LogFailure(string operation, string table, string opType,
            long elapsedMs, Exception ex,
            IReadOnlyDictionary<string, object?>? parameters = null,
            string? correlationId = null)
        {
            var scope = correlationId is null
                ? null
                : _log.BeginScope(new Dictionary<string, object>
                { [DiagnosticEvents.CorrelationIdProperty] = correlationId });
            try
            {
                _log.LogError(ex,
                    "{Event} Operation={Operation} Table={Table} OpType={OpType} " +
                    "ElapsedMs={ElapsedMs} Result=Failure Params={Params}",
                    DiagnosticEvents.SqlOperation, operation, table, opType,
                    elapsedMs, Format(parameters));
            }
            finally { scope?.Dispose(); }
        }

        /// <summary>Human-safe rendering — no exception details, no raw connection info.</summary>
        private static string Format(IReadOnlyDictionary<string, object?>? p)
        {
            if (p is null || p.Count == 0) return "-";
            // Guard: never log values that LOOK like a connection string / password.
            var parts = new List<string>(p.Count);
            foreach (var kv in p)
            {
                var name = kv.Key;
                if (LooksSensitive(name))
                    parts.Add($"{name}=***");
                else
                    parts.Add($"{name}={kv.Value ?? "NULL"}");
            }
            return string.Join(",", parts);
        }

        private static bool LooksSensitive(string name)
        {
            var n = name.AsSpan().TrimStart('@');
            return n.Contains("password", StringComparison.OrdinalIgnoreCase)
                || n.Contains("secret", StringComparison.OrdinalIgnoreCase)
                || n.Contains("token", StringComparison.OrdinalIgnoreCase)
                || n.Contains("conn", StringComparison.OrdinalIgnoreCase)
                || n.Contains("apikey", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Timed scope: on <see cref="Dispose"/> either <see cref="Complete"/> or <see cref="Fail"/>.</summary>
        public readonly struct Timed : IDisposable
        {
            private readonly SqlLogger _parent;
            private readonly string _operation;
            private readonly string _table;
            private readonly string _opType;
            private readonly IReadOnlyDictionary<string, object?>? _parameters;
            private readonly string? _correlationId;
            private readonly long _startTicks;
            private readonly TimedState _state;

            internal Timed(SqlLogger parent, string operation, string table, string opType,
                string? sqlStatement, IReadOnlyDictionary<string, object?>? parameters, string? correlationId)
            {
                _parent = parent;
                _operation = operation;
                _table = table;
                _opType = opType;
                _parameters = parameters;
                _correlationId = correlationId;
                _startTicks = Stopwatch.GetTimestamp();
                _state = new TimedState();

                // Emit the SQL statement itself only once, up-front, at Debug level. Some sinks (JSON)
                // will capture it; the text file will not by default. This keeps the operational log
                // clean but preserves the SQL for deep debugging.
                if (!string.IsNullOrWhiteSpace(sqlStatement))
                {
                    parent._log.LogDebug("{Event} Operation={Operation} Table={Table} Sql={Sql}",
                        DiagnosticEvents.SqlOperation, operation, table,
                        Condense(sqlStatement));
                }
            }

            /// <summary>Mark this scope as successful.</summary>
            public void Complete() => _state.Success = true;

            /// <summary>Mark this scope as failed (records the exception).</summary>
            public void Fail(Exception ex) { _state.Success = false; _state.Exception = ex; }

            public void Dispose()
            {
                var elapsedMs = (long)((Stopwatch.GetTimestamp() - _startTicks) * 1000.0
                                       / Stopwatch.Frequency);
                if (_state.Success)
                    _parent.LogSuccess(_operation, _table, _opType, elapsedMs, _parameters, _correlationId);
                else if (_state.Exception is not null)
                    _parent.LogFailure(_operation, _table, _opType, elapsedMs, _state.Exception,
                        _parameters, _correlationId);
                else
                    _parent.LogFailure(_operation, _table, _opType, elapsedMs,
                        new InvalidOperationException("SQL scope disposed without Complete() or Fail()."),
                        _parameters, _correlationId);
            }

            private static string Condense(string sql)
            {
                var s = sql.Replace('\r', ' ').Replace('\n', ' ');
                while (s.Contains("  ")) s = s.Replace("  ", " ");
                return s.Trim();
            }

            // Boxed state — Timed itself is a readonly struct, but we need to mutate on Complete/Fail.
            private sealed class TimedState { public bool Success; public Exception? Exception; }
        }
    }
}
