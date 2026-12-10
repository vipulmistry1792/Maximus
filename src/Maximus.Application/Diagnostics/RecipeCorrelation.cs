using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
namespace Maximus.Application.Diagnostics
{
    /// <summary>
    /// Helper that pushes a <see cref="DiagnosticEvents.CorrelationIdProperty"/> property onto
    /// the current logger scope. Because Serilog is configured with
    /// <c>ReadFromConfiguration</c> + scope capture (via <c>Enrich.FromLogContext</c> and the
    /// default MEL adapter), a property added through <see cref="ILogger.BeginScope"/> here
    /// automatically appears on every log line inside the <c>using</c> block, in every sink
    /// (console, file, JSON, MSSqlServer), across all four log folders.
    ///
    /// This is intentionally NOT an ILogger extension: it must be disposed to close the scope,
    /// so the call site is always <c>using var _ = RecipeCorrelation.Begin(...)</c>.
    /// </summary>
    public static class RecipeCorrelation
    {
        /// <summary>Creates a new correlation id (short, human-readable).</summary>
        public static string NewId() =>
            Guid.NewGuid().ToString("N").Substring(0, 12);

        /// <summary>
        /// Pushes <paramref name="correlationId"/> onto the ambient scope for
        /// <paramref name="log"/>. Returns the scope; dispose it to pop the property.
        /// </summary>
        public static IDisposable Begin(ILogger log, string correlationId)
        {
            var scope = log.BeginScope(new Dictionary<string, object>
            {
                [DiagnosticEvents.CorrelationIdProperty] = correlationId
            });
            return scope ?? EmptyScope.Instance;
        }

        private sealed class EmptyScope : IDisposable
        {
            public static readonly EmptyScope Instance = new();
            public void Dispose() { }
        }
    }
}
