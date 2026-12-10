using System.Data;
using Microsoft.EntityFrameworkCore;
using Maximus.ConfigUI.Models;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Services;

public interface ITableSchemaService
{
    Task<IReadOnlyList<string>> GetWritableTablesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<TableColumnInfo>> GetTableColumnsAsync(string tableName, CancellationToken ct = default);
}

/// <summary>
/// Discovers database tables and columns dynamically at runtime from SQL Server / DBMS metadata.
/// Generic and schema-agnostic: supports any site, any machine, and any user-created archive table.
/// </summary>
public sealed class TableSchemaService : ITableSchemaService
{
    private readonly CcsDbContext _db;
    private readonly ILogger<TableSchemaService> _log;

    private static readonly HashSet<string> ExcludedTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "sysdiagrams",
        "__EFMigrationsHistory",
        "DeviceMaster",
        "TagMaster",
        "TagConfiguration",
        "DeviceConfiguration",
        "ServerConfiguration",
        "AlarmConfiguration",
        "TagWriteMapping",
        "LoggingConfiguration",
        "MappingPostAction",
        "WriteFailureAction",
        "ReportTemplate",
        "ReportTemplateSection",
        "ReportTemplateField",
        "ReportTemplateChart",
        "ReportTemplateChartSeries"
    };

    private static readonly HashSet<string> ExcludedColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "Id",
        "RowVersion",
        "CreatedAtUtc",
        "CreatedBy",
        "ModifiedAtUtc",
        "ModifiedBy"
    };

    public TableSchemaService(CcsDbContext db, ILogger<TableSchemaService> log)
    {
        _db = db;
        _log = log;
    }

    public async Task<IReadOnlyList<string>> GetWritableTablesAsync(CancellationToken ct = default)
    {
        var tables = new List<string>();

        try
        {
            var conn = _db.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                await conn.OpenAsync(ct);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT TABLE_NAME
                FROM INFORMATION_SCHEMA.TABLES
                WHERE TABLE_TYPE = 'BASE TABLE'
                ORDER BY TABLE_NAME";

            using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var name = reader.GetString(0);
                if (!ExcludedTables.Contains(name))
                    tables.Add(name);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Failed to query INFORMATION_SCHEMA.TABLES. Falling back to EF model.");
        }

        if (tables.Count == 0)
        {
            var modelTables = _db.Model.GetEntityTypes()
                .Select(e => e.GetTableName())
                .Where(n => !string.IsNullOrEmpty(n) && !ExcludedTables.Contains(n!))
                .Select(n => n!);

            var existingMapped = await _db.TagWriteMapping.AsNoTracking()
                .Select(x => x.TargetTable)
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct()
                .ToListAsync(ct);

            var baseline = new[]
            {
                "TagHistory", "DataLog", "DataLog_Blender", "Batch_Summary",
                "Blender_Stages", "EquipmentSettings", "AlarmHistory", "EventHistory"
            };

            tables = modelTables.Concat(existingMapped).Concat(baseline)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        var prioritized = new[]
        {
            "TagHistory",
            "DataLog_Blender",
            "Batch_Summary",
            "Blender_Stages",
            "DataLog",
            "Batch_Data_Prod",
            "Batch_Data_CIP",
            "Batch_Data_SIP",
            "Batch_Data_Drain",
            "BatchHistory",
            "AlarmHistory",
            "EventHistory",
            "EquipmentSettings"
        };

        return tables
            .OrderBy(t =>
            {
                var idx = Array.FindIndex(prioritized, p => p.Equals(t, StringComparison.OrdinalIgnoreCase));
                return idx >= 0 ? idx : 999;
            })
            .ThenBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<TableColumnInfo>> GetTableColumnsAsync(string tableName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(tableName))
            return Array.Empty<TableColumnInfo>();

        var columns = new List<TableColumnInfo>();

        try
        {
            var conn = _db.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                await conn.OpenAsync(ct);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE, CHARACTER_MAXIMUM_LENGTH
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_NAME = @tableName
                ORDER BY ORDINAL_POSITION";

            var param = cmd.CreateParameter();
            param.ParameterName = "@tableName";
            param.Value = tableName;
            cmd.Parameters.Add(param);

            using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var colName = reader.GetString(0);
                if (ExcludedColumns.Contains(colName))
                    continue;

                columns.Add(new TableColumnInfo
                {
                    ColumnName = colName,
                    DataType = reader.GetString(1),
                    IsNullable = string.Equals(reader.GetString(2), "YES", StringComparison.OrdinalIgnoreCase),
                    MaxLength = reader.IsDBNull(3) ? null : Convert.ToInt32(reader.GetValue(3))
                });
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Failed to query INFORMATION_SCHEMA.COLUMNS for table '{Table}'.", tableName);
        }

        if (columns.Count == 0)
        {
            var entityType = _db.Model.GetEntityTypes()
                .FirstOrDefault(e => string.Equals(e.GetTableName(), tableName, StringComparison.OrdinalIgnoreCase));

            if (entityType != null)
            {
                foreach (var prop in entityType.GetProperties())
                {
                    var colName = prop.GetColumnName();
                    if (!ExcludedColumns.Contains(colName))
                    {
                        columns.Add(new TableColumnInfo
                        {
                            ColumnName = colName,
                            DataType = prop.ClrType.Name,
                            IsNullable = prop.IsNullable,
                            MaxLength = prop.GetMaxLength()
                        });
                    }
                }
            }
        }

        return columns;
    }
}
