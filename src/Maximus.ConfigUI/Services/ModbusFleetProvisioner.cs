using System.Text.Json;
using System.Text.RegularExpressions;
using Maximus.Configuration;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Infrastructure.Sql.Provisioning;
using Microsoft.EntityFrameworkCore;

namespace Maximus.ConfigUI.Services;

public sealed class ModbusRegisterSpec
{
    public string ParameterName { get; set; } = string.Empty;
    public string TargetColumn { get; set; } = string.Empty;
    public string RegisterAddress { get; set; } = string.Empty; // e.g. HR:3000 or IR:100
    public string DataType { get; set; } = "Float";
    public double Scale { get; set; } = 1.0;
    public bool IncludeInLog { get; set; } = true;
    /// <summary>None | First | Last | Avg | Min | Max | StartEnd (creates Start_ + End_ for cumulative kWh)</summary>
    public string DailyAggregate { get; set; } = "None";
    public bool Enabled { get; set; } = true;
}

public sealed class FleetProvisionRequest
{
    public string Protocol { get; set; } = "ModbusRtu"; // ModbusRtu | ModbusTcp | S7 | Ua | Da
    public int Port { get; set; } = 502;
    public string WordOrder { get; set; } = "cdab";
    public int PollIntervalMs { get; set; } = 5000;
    public int LogIntervalMs { get; set; } = 60000;
    public bool UsePerMeterTable { get; set; } = true;
    public string SharedLogTable { get; set; } = "Energy_Meter_Log";
    public bool CreateDailySummary { get; set; } = true;
    public bool ProvisionSqlTablesNow { get; set; } = true;
    public List<ModbusRegisterSpec> Registers { get; set; } = DefaultRegisters();

    public static List<ModbusRegisterSpec> DefaultRegisters() => new()
    {
        new() { ParameterName = "V_LL_Avg", TargetColumn = "V_LL_Avg", RegisterAddress = "HR:3000", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "Avg" },
        new() { ParameterName = "V_LN_Avg", TargetColumn = "V_LN_Avg", RegisterAddress = "HR:3002", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
        new() { ParameterName = "I_Avg", TargetColumn = "I_Avg", RegisterAddress = "HR:3004", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "Avg" },
        new() { ParameterName = "Frequency", TargetColumn = "Frequency", RegisterAddress = "HR:3006", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
        new() { ParameterName = "ActivePower_kW", TargetColumn = "ActivePower_kW", RegisterAddress = "HR:3008", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "Avg" },
        new() { ParameterName = "ApparentPower_kVA", TargetColumn = "ApparentPower_kVA", RegisterAddress = "HR:3010", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
        new() { ParameterName = "ReactivePower_kVAR", TargetColumn = "ReactivePower_kVAR", RegisterAddress = "HR:3012", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
        new() { ParameterName = "PowerFactor", TargetColumn = "PowerFactor", RegisterAddress = "HR:3014", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "Avg" },
        new() { ParameterName = "PhaseSequence", TargetColumn = "PhaseSequence", RegisterAddress = "HR:3016", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
        new() { ParameterName = "Total_kWh", TargetColumn = "Total_kWh", RegisterAddress = "HR:3018", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "StartEnd" }
    };

    public static List<ModbusRegisterSpec> MinimalBillingRegisters() => new()
    {
        new() { ParameterName = "I_Avg", TargetColumn = "I_Avg", RegisterAddress = "HR:3004", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "Avg" },
        new() { ParameterName = "ActivePower_kW", TargetColumn = "ActivePower_kW", RegisterAddress = "HR:3008", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "Avg" },
        new() { ParameterName = "PowerFactor", TargetColumn = "PowerFactor", RegisterAddress = "HR:3014", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "Avg" },
        new() { ParameterName = "Total_kWh", TargetColumn = "Total_kWh", RegisterAddress = "HR:3018", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "StartEnd" }
    };

    public static List<ModbusRegisterSpec> AdvancedPerPhaseRegisters()
    {
        var list = DefaultRegisters();
        list.AddRange(new[]
        {
            new ModbusRegisterSpec { ParameterName = "V_R", TargetColumn = "V_R", RegisterAddress = "HR:3020", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
            new ModbusRegisterSpec { ParameterName = "V_Y", TargetColumn = "V_Y", RegisterAddress = "HR:3022", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
            new ModbusRegisterSpec { ParameterName = "V_B", TargetColumn = "V_B", RegisterAddress = "HR:3024", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
            new ModbusRegisterSpec { ParameterName = "I_R", TargetColumn = "I_R", RegisterAddress = "HR:3026", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
            new ModbusRegisterSpec { ParameterName = "I_Y", TargetColumn = "I_Y", RegisterAddress = "HR:3028", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
            new ModbusRegisterSpec { ParameterName = "I_B", TargetColumn = "I_B", RegisterAddress = "HR:3030", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "None" },
            new ModbusRegisterSpec { ParameterName = "THD_V", TargetColumn = "THD_V", RegisterAddress = "HR:3032", DataType = "Float", Scale = 1.0, IncludeInLog = true, DailyAggregate = "Max" }
        });
        return list;
    }
}

public sealed record FleetProvisionResult(int ServersCreated, int DevicesCreated, int TagsCreated, int MappingsCreated);

/// <summary>
/// Auto-provisions Modbus servers, devices, tags, and interval/daily mappings for up to 1,000+
/// energy meters from MeterMaster without manual programming or repetitive UI clicks.
/// </summary>
public sealed class ModbusFleetProvisioner
{
    private static readonly Regex SafeIdent = new(@"^[A-Za-z_][A-Za-z0-9_]{0,127}$", RegexOptions.Compiled);
    private readonly CcsDbContext _db;
    private readonly TargetTableProvisioner? _tableProvisioner;

    public ModbusFleetProvisioner(CcsDbContext db, TargetTableProvisioner? tableProvisioner = null)
    {
        _db = db;
        _tableProvisioner = tableProvisioner;
    }

    public async Task<FleetProvisionResult> ProvisionAsync(FleetProvisionRequest req, string user, CancellationToken ct = default)
    {
        var meters = await _db.MeterMaster
            .Where(m => m.IsActive && !string.IsNullOrEmpty(m.ConverterIp))
            .OrderBy(m => m.MeterCode)
            .ToListAsync(ct);

        if (meters.Count == 0)
            return new FleetProvisionResult(0, 0, 0, 0);

        var profiles = (await _db.MeterParameterProfile.AsNoTracking().Where(p => p.IsActive).ToListAsync(ct))
            .ToDictionary(p => p.ProfileName, p =>
            {
                try { return JsonSerializer.Deserialize<List<ModbusRegisterSpec>>(p.ParametersJson) ?? new(); }
                catch { return new List<ModbusRegisterSpec>(); }
            }, StringComparer.OrdinalIgnoreCase);

        var activeRegs = (req.Registers ?? FleetProvisionRequest.DefaultRegisters())
            .Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.ParameterName) && !string.IsNullOrWhiteSpace(r.RegisterAddress))
            .ToList();

        var proto = Enum.TryParse<OpcProtocol>(req.Protocol, true, out var parsedProto)
            ? parsedProto
            : OpcProtocol.ModbusRtu;

        int defaultPort = proto switch
        {
            OpcProtocol.S7 => 102,
            OpcProtocol.Ua => 4840,
            _ => 502
        };
        int port = Math.Clamp(req.Port > 0 ? req.Port : defaultPort, 1, 65535);
        var wordOrder = string.IsNullOrWhiteSpace(req.WordOrder) ? "cdab" : req.WordOrder.Trim().ToLowerInvariant();
        int pollMs = Math.Clamp(req.PollIntervalMs, 500, 300_000);
        int logMs = Math.Clamp(req.LogIntervalMs, 1000, 86_400_000);
        var now = DateTimeOffset.UtcNow;

        string BuildEndpoint(string hostOrEndpoint)
        {
            if (hostOrEndpoint.Contains("://", StringComparison.Ordinal))
                return hostOrEndpoint;
            return proto switch
            {
                OpcProtocol.ModbusTcp => $"modbustcp://{hostOrEndpoint}:{port}?wordOrder={wordOrder}",
                OpcProtocol.ModbusRtu => $"rtutcp://{hostOrEndpoint}:{port}?wordOrder={wordOrder}",
                OpcProtocol.S7 => $"s7://{hostOrEndpoint}?rack=0&slot=2",
                OpcProtocol.Ua => $"opc.tcp://{hostOrEndpoint}:{port}",
                OpcProtocol.Da => hostOrEndpoint, // ProgID for OPC DA
                _ => $"{proto.ToString().ToLowerInvariant()}://{hostOrEndpoint}:{port}"
            };
        }

        string BuildNodeId(MeterMaster meter, ModbusRegisterSpec reg)
        {
            var addr = reg.RegisterAddress.Trim();
            return proto switch
            {
                OpcProtocol.ModbusTcp or OpcProtocol.ModbusRtu =>
                    $"{meter.SlaveId ?? 1}@{addr}",
                OpcProtocol.S7 => addr.StartsWith("DB", StringComparison.OrdinalIgnoreCase)
                    ? addr
                    : $"DB{meter.SlaveId ?? 100}.{addr}",
                OpcProtocol.Ua => addr.Contains("ns=", StringComparison.OrdinalIgnoreCase)
                    ? addr
                    : $"ns=2;s={meter.MeterCode.Trim()}.{reg.ParameterName.Trim()}",
                OpcProtocol.Da => addr.Contains('.')
                    ? addr
                    : $"{meter.MeterCode.Trim()}_{reg.ParameterName.Trim()}",
                _ => addr
            };
        }

        var existingServers = (await _db.ServerConfiguration.Select(s => s.ServerId).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingDevices = (await _db.DeviceMaster.Select(d => d.DeviceKey).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingDevCfgs = (await _db.DeviceConfiguration.Select(d => d.DeviceKey).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingTags = (await _db.TagMaster.Select(t => t.TagKey).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingTagCfgs = (await _db.TagConfiguration.Select(t => t.TagKey).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingMaps = (await _db.TagWriteMapping
                .Select(m => new { m.TagKey, m.TargetTable, m.TargetColumn })
                .ToListAsync(ct))
            .Select(m => $"{m.TagKey ?? ""}|{m.TargetTable}|{m.TargetColumn}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int serversAdded = 0, devicesAdded = 0, tagsAdded = 0, mappingsAdded = 0;

        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            using var tx = await _db.Database.BeginTransactionAsync(ct);

            foreach (var ipGroup in meters.GroupBy(m => m.ConverterIp!.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var safeIp = ipGroup.Key.Replace('.', '_').Replace(':', '_').Replace('/', '_');
                var serverId = $"EMS_{proto}_{safeIp}_{port}";
                var endpointUrl = BuildEndpoint(ipGroup.Key);
                if (!existingServers.Contains(serverId))
                {
                    _db.ServerConfiguration.Add(new ServerConfiguration
                    {
                        ServerId = serverId,
                        Name = $"EMS {proto} {ipGroup.Key}",
                        Protocol = proto.ToString(),
                        EndpointUrl = endpointUrl,
                        PollIntervalMs = pollMs,
                        ReconnectDelayMs = 5000,
                        Enabled = true,
                        CreatedAtUtc = now,
                        CreatedBy = user
                    });
                    existingServers.Add(serverId);
                    serversAdded++;
                }

                foreach (var meter in ipGroup)
                {
                    var devKey = meter.MeterCode.Trim();
                    if (!existingDevices.Contains(devKey))
                    {
                        _db.DeviceMaster.Add(new DeviceMaster
                        {
                            DeviceKey = devKey,
                            Name = meter.ActualMeterName,
                            ServerId = serverId,
                            Description = $"{meter.Department} {meter.PanelLocation}".Trim(),
                            Enabled = true,
                            CreatedAtUtc = now,
                            CreatedBy = user
                        });
                        existingDevices.Add(devKey);
                        devicesAdded++;
                    }
                    if (!existingDevCfgs.Contains(devKey))
                    {
                        _db.DeviceConfiguration.Add(new DeviceConfiguration
                        {
                            DeviceKey = devKey,
                            Protocol = proto,
                            EndpointUrl = endpointUrl,
                            PollIntervalMs = pollMs,
                            ReconnectDelayMs = 5000,
                            Enabled = true,
                            CreatedAtUtc = now,
                            CreatedBy = user
                        });
                        existingDevCfgs.Add(devKey);
                    }

                    var targetTable = req.UsePerMeterTable
                        ? (string.IsNullOrWhiteSpace(meter.TargetTable) ? devKey : meter.TargetTable.Trim())
                        : (string.IsNullOrWhiteSpace(req.SharedLogTable) ? "Energy_Meter_Log" : req.SharedLogTable.Trim());

                    if (!SafeIdent.IsMatch(targetTable))
                        targetTable = "Energy_Meter_Log";

                    var rowGroup = $"EMS_{devKey}";

                    void AddMapIfMissing(TagWriteMapping map)
                    {
                        var key = $"{map.TagKey ?? ""}|{map.TargetTable}|{map.TargetColumn}";
                        if (existingMaps.Contains(key)) return;
                        _db.TagWriteMapping.Add(map);
                        existingMaps.Add(key);
                        mappingsAdded++;
                    }

                    AddMapIfMissing(new TagWriteMapping
                    {
                        Name = $"[Const: {devKey}] -> {targetTable}.MeterCode",
                        SourceType = "Constant",
                        ConstantValue = devKey,
                        TargetTable = targetTable,
                        TargetColumn = "MeterCode",
                        Operation = "Insert",
                        RowGroup = rowGroup,
                        Trigger = "OnInterval",
                        IntervalMs = logMs,
                        GoodQualityOnly = true,
                        Enabled = true,
                        CreatedAtUtc = now,
                        CreatedBy = user
                    });

                    AddMapIfMissing(new TagWriteMapping
                    {
                        Name = $"[Now] -> {targetTable}.LoggedAt",
                        SourceType = "Now",
                        TargetTable = targetTable,
                        TargetColumn = "LoggedAt",
                        Operation = "Insert",
                        RowGroup = rowGroup,
                        Trigger = "OnInterval",
                        IntervalMs = logMs,
                        GoodQualityOnly = true,
                        Enabled = true,
                        CreatedAtUtc = now,
                        CreatedBy = user
                    });

                    var meterRegs = (!string.IsNullOrWhiteSpace(meter.ProfileName) && profiles.TryGetValue(meter.ProfileName.Trim(), out var profRegs) && profRegs.Count > 0)
                        ? profRegs.Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.ParameterName) && !string.IsNullOrWhiteSpace(r.RegisterAddress)).ToList()
                        : activeRegs;

                    var dailyDynamicCols = new List<(string TagKey, string Col, string Agg)>();

                    foreach (var reg in meterRegs)
                    {
                        var tagKey = $"{devKey}.{reg.ParameterName.Trim()}";
                        var dt = Enum.TryParse<TagDataType>(reg.DataType, true, out var parsedDt) ? parsedDt : TagDataType.Float;
                        var nodeId = BuildNodeId(meter, reg);

                        if (!existingTags.Contains(tagKey))
                        {
                            _db.TagMaster.Add(new TagMaster
                            {
                                TagKey = tagKey,
                                DeviceKey = devKey,
                                Name = reg.ParameterName.Trim(),
                                NodeId = nodeId,
                                DataType = dt,
                                Enabled = true,
                                CreatedAtUtc = now,
                                CreatedBy = user
                            });
                            existingTags.Add(tagKey);
                            tagsAdded++;
                        }
                        if (!existingTagCfgs.Contains(tagKey))
                        {
                            _db.TagConfiguration.Add(new TagConfiguration
                            {
                                TagKey = tagKey,
                                Mode = AcquisitionMode.Polling,
                                SamplingIntervalMs = pollMs,
                                PublishingIntervalMs = pollMs,
                                Enabled = true,
                                CreatedAtUtc = now,
                                CreatedBy = user
                            });
                            existingTagCfgs.Add(tagKey);
                        }

                        var col = string.IsNullOrWhiteSpace(reg.TargetColumn) ? reg.ParameterName.Trim() : reg.TargetColumn.Trim();
                        if (!SafeIdent.IsMatch(col)) continue;

                        if (reg.IncludeInLog)
                        {
                            AddMapIfMissing(new TagWriteMapping
                            {
                                Name = $"{tagKey} -> {targetTable}.{col}",
                                SourceType = "Tag",
                                TagKey = tagKey,
                                TargetTable = targetTable,
                                TargetColumn = col,
                                Operation = "Insert",
                                RowGroup = rowGroup,
                                Trigger = "OnInterval",
                                IntervalMs = logMs,
                                Aggregate = "Last",
                                Scale = reg.Scale == 0 ? 1.0 : reg.Scale,
                                GoodQualityOnly = true,
                                Enabled = true,
                                CreatedAtUtc = now,
                                CreatedBy = user
                            });
                        }

                        var agg = (reg.DailyAggregate ?? "None").Trim();
                        if (!agg.Equals("None", StringComparison.OrdinalIgnoreCase))
                        {
                            dailyDynamicCols.Add((tagKey, col, agg));
                        }
                    }

                    if (req.CreateDailySummary && dailyDynamicCols.Count > 0)
                    {
                        var dailyGroup = $"Daily_{devKey}";
                        const int dayMs = 86_400_000;
                        AddMapIfMissing(new TagWriteMapping
                        {
                            Name = $"[Const: {devKey}] -> Daily_Meter_Summary.MeterCode",
                            SourceType = "Constant",
                            ConstantValue = devKey,
                            TargetTable = "Daily_Meter_Summary",
                            TargetColumn = "MeterCode",
                            Operation = "Insert",
                            RowGroup = dailyGroup,
                            Trigger = "OnInterval",
                            IntervalMs = dayMs,
                            Enabled = true,
                            CreatedAtUtc = now,
                            CreatedBy = user
                        });
                        AddMapIfMissing(new TagWriteMapping
                        {
                            Name = $"[Now] -> Daily_Meter_Summary.LogDate",
                            SourceType = "Now",
                            TargetTable = "Daily_Meter_Summary",
                            TargetColumn = "LogDate",
                            Operation = "Insert",
                            RowGroup = dailyGroup,
                            Trigger = "OnInterval",
                            IntervalMs = dayMs,
                            Enabled = true,
                            CreatedAtUtc = now,
                            CreatedBy = user
                        });

                        foreach (var (dTag, dCol, dAgg) in dailyDynamicCols)
                        {
                            if (dAgg.Equals("StartEnd", StringComparison.OrdinalIgnoreCase))
                            {
                                AddMapIfMissing(new TagWriteMapping
                                {
                                    Name = $"{dTag} (First) -> Daily_Meter_Summary.Start_{dCol}",
                                    SourceType = "Tag",
                                    TagKey = dTag,
                                    TargetTable = "Daily_Meter_Summary",
                                    TargetColumn = $"Start_{dCol}",
                                    Operation = "Insert",
                                    RowGroup = dailyGroup,
                                    Trigger = "OnInterval",
                                    IntervalMs = dayMs,
                                    Aggregate = "First",
                                    Enabled = true,
                                    CreatedAtUtc = now,
                                    CreatedBy = user
                                });
                                AddMapIfMissing(new TagWriteMapping
                                {
                                    Name = $"{dTag} (Last) -> Daily_Meter_Summary.End_{dCol}",
                                    SourceType = "Tag",
                                    TagKey = dTag,
                                    TargetTable = "Daily_Meter_Summary",
                                    TargetColumn = $"End_{dCol}",
                                    Operation = "Insert",
                                    RowGroup = dailyGroup,
                                    Trigger = "OnInterval",
                                    IntervalMs = dayMs,
                                    Aggregate = "Last",
                                    Enabled = true,
                                    CreatedAtUtc = now,
                                    CreatedBy = user
                                });
                            }
                            else
                            {
                                var sumCol = $"{dAgg}_{dCol}";
                                AddMapIfMissing(new TagWriteMapping
                                {
                                    Name = $"{dTag} ({dAgg}) -> Daily_Meter_Summary.{sumCol}",
                                    SourceType = "Tag",
                                    TagKey = dTag,
                                    TargetTable = "Daily_Meter_Summary",
                                    TargetColumn = sumCol,
                                    Operation = "Insert",
                                    RowGroup = dailyGroup,
                                    Trigger = "OnInterval",
                                    IntervalMs = dayMs,
                                    Aggregate = dAgg,
                                    Enabled = true,
                                    CreatedAtUtc = now,
                                    CreatedBy = user
                                });
                            }
                        }
                    }
                }
            }

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });

        if (req.ProvisionSqlTablesNow && _tableProvisioner != null)
        {
            await _tableProvisioner.ProvisionAsync(ct);
        }

        return new FleetProvisionResult(serversAdded, devicesAdded, tagsAdded, mappingsAdded);
    }
}
