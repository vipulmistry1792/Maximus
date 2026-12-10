
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.Reporting.BlenderWinCC.Data
{
    /// <summary>
    /// Zero-dependency Dapper replacement.
    ///
    /// <para>WinCC hosts .NET assemblies in-process without applying the DLL's
    /// <c>app.config</c> binding redirects. Anything that chains through
    /// <c>Microsoft.Data.SqlClient</c> pulls in the whole "NuGet universe"
    /// (<c>System.Runtime.CompilerServices.Unsafe</c>, <c>System.Buffers</c>,
    /// <c>System.Memory</c>, <c>System.Text.Encoding.CodePages</c>, per-version
    /// SNI natives …) and hits <c>FileLoadException</c> the first time WinCC
    /// touches the control. Using <c>System.Data.SqlClient</c> (the classic
    /// provider that ships in <c>System.Data.dll</c>) sidesteps every one of
    /// those, at the cost of no OS-level Kerberos delegation / SQL 2022 TDS 8.
    /// Fine for a plant-floor DB on the same LAN.</para>
    ///
    /// <para>Dapper 2.x also pulls <c>System.Buffers</c>. So this helper does
    /// the tiny amount of Dapper we actually use — parameter binding, "row as
    /// dictionary", and <c>QueryFirst</c> / <c>Execute</c> — by hand.</para>
    /// </summary>
    internal static class SqlHelper
    {
        // -------------------------------------------------------------- parameters

        /// <summary>
        /// Adds parameters from an anonymous object (matches Dapper's usage).
        /// Null values are sent as <see cref="DBNull.Value"/>.
        /// </summary>
        public static void AddParameters(SqlCommand cmd, object? args)
        {
            if (args == null) return;
            if (args is IDictionary<string, object?> map)
            {
                foreach (var kv in map)
                    cmd.Parameters.AddWithValue("@" + kv.Key.TrimStart('@'), kv.Value ?? DBNull.Value);
                return;
            }
            foreach (var p in args.GetType().GetProperties())
            {
                var val = p.GetValue(args);
                cmd.Parameters.AddWithValue("@" + p.Name, val ?? DBNull.Value);
            }
        }

        // -------------------------------------------------------------- readers

        /// <summary>
        /// Reads every row as a case-insensitive <c>Dictionary&lt;string,object?&gt;</c>
        /// so the rest of the code can treat rows the way it treated Dapper's
        /// <c>dynamic</c>/<c>IDictionary</c> rows.
        /// </summary>
        public static async Task<IReadOnlyList<IDictionary<string, object?>>> QueryAsync(
            SqlConnection conn, string sql, object? args, int timeoutSec, CancellationToken ct)
        {
            using (var cmd = new SqlCommand(sql, conn) { CommandTimeout = timeoutSec })
            {
                AddParameters(cmd, args);
                using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    var list = new List<IDictionary<string, object?>>();
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                        list.Add(RowToDictionary(reader));
                    return list;
                }
            }
        }

        /// <summary>Maps rows into strongly-typed objects by public property name.</summary>
        public static async Task<IReadOnlyList<T>> QueryAsync<T>(
            SqlConnection conn, string sql, object? args, int timeoutSec, CancellationToken ct)
            where T : new()
        {
            var props = typeof(T).GetProperties();
            var propByName = new Dictionary<string, System.Reflection.PropertyInfo>(
                StringComparer.OrdinalIgnoreCase);
            foreach (var p in props) if (p.CanWrite) propByName[p.Name] = p;

            using (var cmd = new SqlCommand(sql, conn) { CommandTimeout = timeoutSec })
            {
                AddParameters(cmd, args);
                using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    var results = new List<T>();
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        var item = new T();
                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            var name = reader.GetName(i);
                            if (!propByName.TryGetValue(name, out var prop)) continue;
                            var val = reader.GetValue(i);
                            if (val == null || val is DBNull) continue;
                            try { prop.SetValue(item, Coerce(val, prop.PropertyType)); }
                            catch { /* silently skip type mismatches — Dapper is similarly forgiving */ }
                        }
                        results.Add(item);
                    }
                    return results;
                }
            }
        }

        public static async Task<IDictionary<string, object?>?> QueryFirstOrDefaultAsync(
            SqlConnection conn, string sql, object? args, int timeoutSec, CancellationToken ct)
        {
            using (var cmd = new SqlCommand(sql, conn) { CommandTimeout = timeoutSec })
            {
                AddParameters(cmd, args);
                using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    if (!await reader.ReadAsync(ct).ConfigureAwait(false)) return null;
                    return RowToDictionary(reader);
                }
            }
        }

        public static async Task<int> ExecuteAsync(
            SqlConnection conn, string sql, object? args, int timeoutSec, CancellationToken ct)
        {
            using (var cmd = new SqlCommand(sql, conn) { CommandTimeout = timeoutSec })
            {
                AddParameters(cmd, args);
                return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
        }

        public static async Task<T?> ExecuteScalarAsync<T>(
            SqlConnection conn, string sql, object? args, int timeoutSec, CancellationToken ct)
            where T : class
        {
            using (var cmd = new SqlCommand(sql, conn) { CommandTimeout = timeoutSec })
            {
                AddParameters(cmd, args);
                var result = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                if (result == null || result is DBNull) return null;
                return (T)Convert.ChangeType(result, typeof(T));
            }
        }

        // -------------------------------------------------------------- helpers

        private static IDictionary<string, object?> RowToDictionary(SqlDataReader reader)
        {
            var d = new Dictionary<string, object?>(reader.FieldCount, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < reader.FieldCount; i++)
            {
                var val = reader.GetValue(i);
                d[reader.GetName(i)] = (val is DBNull) ? null : val;
            }
            return d;
        }

        private static object? Coerce(object value, Type target)
        {
            if (target.IsAssignableFrom(value.GetType())) return value;
            var underlying = Nullable.GetUnderlyingType(target) ?? target;
            if (underlying.IsEnum) return Enum.Parse(underlying, value.ToString() ?? "", ignoreCase: true);
            return Convert.ChangeType(value, underlying);
        }
    }
}
