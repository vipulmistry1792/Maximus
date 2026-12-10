using Maximus.Configuration;
using Maximus.Core.Domain.Entities;
using Xunit;

namespace Maximus.UnitTests;

public sealed class EnergyManagementTests
{
    [Fact]
    public void ServiceOptions_EnableEnergyManagement_DefaultsToFalse()
    {
        var opts = new CcsOptions();
        Assert.False(opts.Service.EnableEnergyManagement);
    }

    [Fact]
    public async Task DbContext_PersistsMeterMasterAndShiftMaster()
    {
        using var fx = new SqliteContextFixture();
        await using var ctx = fx.CreateContext();

        ctx.MeterMaster.Add(new MeterMaster
        {
            MeterCode = "Meter_001",
            ActualMeterName = "Main Incomer PCC-1",
            CapacityKw = 500m,
            CapacityKva = 625m,
            Department = "Utility",
            ConverterIp = "192.168.1.50",
            SlaveId = 1,
            TargetTable = "Meter_001",
            IsActive = true
        });
        ctx.ShiftMaster.Add(new ShiftMaster
        {
            ShiftCode = "C",
            ShiftName = "Night Shift",
            StartTime = new TimeSpan(23, 0, 0),
            EndTime = new TimeSpan(7, 0, 0),
            CrossesMidnight = true,
            IsActive = true
        });
        await ctx.SaveChangesAsync();

        var meter = Assert.Single(ctx.MeterMaster.ToList());
        Assert.Equal("Meter_001", meter.MeterCode);
        Assert.Equal("Main Incomer PCC-1", meter.ActualMeterName);

        var shift = Assert.Single(ctx.ShiftMaster.ToList());
        Assert.Equal("C", shift.ShiftCode);
        Assert.True(shift.CrossesMidnight);
    }
}
