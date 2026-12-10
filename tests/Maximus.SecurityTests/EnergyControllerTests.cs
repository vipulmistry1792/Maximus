using Maximus.Configuration;
using Maximus.ConfigUI.Controllers;
using Maximus.ConfigUI.Services;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Maximus.SecurityTests;

public sealed class EnergyControllerTests
{
    private static CcsDbContext CreateSqliteDb(out SqliteConnection conn)
    {
        conn = new SqliteConnection("Filename=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<CcsDbContext>().UseSqlite(conn).Options;
        var ctx = new CcsDbContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    [Fact]
    public async Task EnergyController_ReturnsNotFound_WhenDisabled()
    {
        await using var ctx = CreateSqliteDb(out var conn);
        using var _ = conn;
        var opts = new CcsOptions { Service = new ServiceOptions { EnableEnergyManagement = false } };
        var ctrl = new EnergyController(ctx, opts);

        var res = await ctrl.Index(ct: CancellationToken.None);
        Assert.IsType<NotFoundObjectResult>(res);
    }

    [Fact]
    public async Task EnergyController_SavesMeterAndMidnightShift_WhenEnabled()
    {
        await using var ctx = CreateSqliteDb(out var conn);
        using var _ = conn;
        var opts = new CcsOptions { Service = new ServiceOptions { EnableEnergyManagement = true } };
        var ctrl = new EnergyController(ctx, opts)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), new StubTempDataProvider())
        };

        await ctrl.SaveMeter(0, "Meter_001", "Main Incomer PCC-1", 500m, 625m, "Utility", "LT Room", "192.168.1.50", 1, "800/5A", "Meter_001", null, 0.90m, 85.0m, true, CancellationToken.None);
        await ctrl.SaveShift(0, "C", "Night Shift", "23:00", "07:00", 8.5m, 0.82m, "₹", true, CancellationToken.None);

        var meter = Assert.Single(ctx.MeterMaster.ToList());
        Assert.Equal("Meter_001", meter.MeterCode);
        Assert.Equal("Main Incomer PCC-1", meter.ActualMeterName);

        var shift = Assert.Single(ctx.ShiftMaster.ToList());
        Assert.Equal("C", shift.ShiftCode);
        Assert.True(shift.CrossesMidnight);
    }

    [Fact]
    public async Task ModbusFleetProvisioner_GeneratesServersTagsAndMappings_Idempotently()
    {
        await using var ctx = CreateSqliteDb(out var conn);
        using var _ = conn;

        ctx.MeterMaster.AddRange(
            new MeterMaster { MeterCode = "Meter_001", ActualMeterName = "PCC-1", ConverterIp = "192.168.1.50", SlaveId = 1, TargetTable = "Meter_001", IsActive = true },
            new MeterMaster { MeterCode = "Meter_002", ActualMeterName = "PCC-2", ConverterIp = "192.168.1.50", SlaveId = 2, TargetTable = "Meter_002", IsActive = true });
        await ctx.SaveChangesAsync();

        var prov = new ModbusFleetProvisioner(ctx);
        var res1 = await prov.ProvisionAsync(new FleetProvisionRequest(), "tester");
        Assert.Equal(1, res1.ServersCreated);
        Assert.Equal(2, res1.DevicesCreated);
        Assert.Equal(20, res1.TagsCreated); // 2 meters x 10 default registers
        Assert.True(res1.MappingsCreated > 20);

        // Second run is idempotent
        var res2 = await prov.ProvisionAsync(new FleetProvisionRequest(), "tester");
        Assert.Equal(0, res2.ServersCreated);
        Assert.Equal(0, res2.TagsCreated);
        Assert.Equal(0, res2.MappingsCreated);
    }

    [Fact]
    public async Task EnergyAnalyticsService_ComputesShiftConsumptionCostAndPf()
    {
        await using var ctx = CreateSqliteDb(out var conn);
        using var _ = conn;

        ctx.MeterMaster.Add(new MeterMaster
        {
            MeterCode = "Meter_001",
            ActualMeterName = "Main Incomer",
            CapacityKw = 100m,
            Department = "Utility",
            TargetTable = "Meter_001",
            IsActive = true
        });
        ctx.ShiftMaster.Add(new ShiftMaster
        {
            ShiftCode = "A",
            ShiftName = "Morning",
            StartTime = new TimeSpan(7, 0, 0),
            EndTime = new TimeSpan(15, 0, 0),
            CrossesMidnight = false,
            RatePerKwh = 10.0m,
            Co2KgPerKwh = 0.80m,
            CurrencySymbol = "₹",
            IsActive = true
        });
        await ctx.SaveChangesAsync();

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"
                CREATE TABLE Meter_001 (MeterCode TEXT, LoggedAt TEXT, Total_kWh REAL, PowerFactor REAL, ActivePower_kW REAL);
                INSERT INTO Meter_001 VALUES ('Meter_001', '2026-12-09T08:00:00', 1000.0, 0.92, 40.0);
                INSERT INTO Meter_001 VALUES ('Meter_001', '2026-12-09T14:00:00', 1150.0, 0.96, 60.0);";
            cmd.ExecuteNonQuery();
        }

        var svc = new EnergyAnalyticsService(ctx);
        var rows = await svc.QueryShiftAnalyticsAsync(new DateTime(2026, 12, 9), new DateTime(2026, 12, 9));
        var r = Assert.Single(rows);
        Assert.Equal(150.0, r.ConsumptionKwh);
        Assert.Equal(0.94, r.AvgPf);
        Assert.Equal(50.0, r.AvgKw);
        Assert.Equal(60.0, r.PeakKw);
        Assert.Equal(50.0, r.LoadPercent);
        Assert.Equal(1500.0m, r.EnergyCost);
        Assert.Equal(120.0, r.Co2Kg);
    }

    [Fact]
    public async Task SnapshotController_ExportsPortableJson()
    {
        await using var ctx = CreateSqliteDb(out var conn);
        using var _ = conn;
        var opts = new CcsOptions { Service = new ServiceOptions { EnableEnergyManagement = true } };
        var ctrl = new SnapshotController(ctx, opts);

        var file = await ctrl.Export(CancellationToken.None) as FileContentResult;
        Assert.NotNull(file);
        Assert.Equal("application/json", file!.ContentType);
        Assert.True(file.FileContents.Length > 10);
    }

    [Fact]
    public async Task SaveParameterProfile_And_CustomFleetProvision_Work()
    {
        await using var ctx = CreateSqliteDb(out var conn);
        using var _ = conn;
        var opts = new CcsOptions { Service = new ServiceOptions { EnableEnergyManagement = true } };
        var ctrl = new EnergyController(ctx, opts)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), new StubTempDataProvider())
        };

        var minimalJson = System.Text.Json.JsonSerializer.Serialize(FleetProvisionRequest.MinimalBillingRegisters());
        await ctrl.SaveParameterProfile("Minimal_Billing", "ModbusRtu", "cdab", 502, minimalJson, CancellationToken.None);

        var prof = Assert.Single(ctx.MeterParameterProfile.ToList());
        Assert.Equal("Minimal_Billing", prof.ProfileName);

        ctx.MeterMaster.Add(new MeterMaster
        {
            MeterCode = "Meter_101",
            ActualMeterName = "Line 1",
            ConverterIp = "192.168.1.60",
            SlaveId = 1,
            TargetTable = "Meter_101",
            ProfileName = "Minimal_Billing",
            IsActive = true
        });
        await ctx.SaveChangesAsync();

        var prov = new ModbusFleetProvisioner(ctx);
        var res = await prov.ProvisionAsync(new FleetProvisionRequest { ProvisionSqlTablesNow = false }, "tester");
        Assert.Equal(4, res.TagsCreated); // 4 tags from Minimal_Billing profile
    }

    private sealed class StubTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
