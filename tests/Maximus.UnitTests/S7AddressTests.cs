using FluentAssertions;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.S7;
using Xunit;

namespace Maximus.UnitTests;

public class S7AddressTests
{
    [Theory]
    [InlineData("DB100.DBD0", TagDataType.Float, S7Address.AreaDb, 100, 0, 0, 4)]
    [InlineData("DB100.DBW4", TagDataType.Int,   S7Address.AreaDb, 100, 4, 0, 2)]
    [InlineData("DB100.DBX8.3", TagDataType.Bool, S7Address.AreaDb, 100, 8, 3, 1)]
    [InlineData("DB5.DBD8",   TagDataType.Long,  S7Address.AreaDb, 5,   8, 0, 4)]
    [InlineData("MW10",       TagDataType.Int,   S7Address.AreaMk, 0,  10, 0, 2)]
    [InlineData("I0.0",       TagDataType.Bool,  S7Address.AreaPe, 0,   0, 0, 1)]
    [InlineData("Q0.1",       TagDataType.Bool,  S7Address.AreaPa, 0,   0, 1, 1)]
    public void Parses_addresses(string addr, TagDataType dt, int area, int db, int start, int bit, int bytes)
    {
        var a = S7Address.Parse(addr, dt);
        a.Area.Should().Be(area);
        a.DbNumber.Should().Be(db);
        a.StartByte.Should().Be(start);
        a.Bit.Should().Be(bit);
        a.ByteCount.Should().Be(bytes);
    }

    [Fact]
    public void Rejects_garbage() =>
        FluentActions.Invoking(() => S7Address.Parse("not-an-address", TagDataType.Int))
            .Should().Throw<System.FormatException>();

    [Theory]
    [InlineData("s7://192.168.0.10?rack=0&slot=1", "192.168.0.10", 0, 1)]
    [InlineData("s7://10.0.0.5?rack=0&slot=2", "10.0.0.5", 0, 2)]
    [InlineData("192.168.1.1", "192.168.1.1", 0, 1)]
    [InlineData("10.1.1.1:0:2", "10.1.1.1", 0, 2)]
    public void Parses_endpoint(string url, string host, int rack, int slot)
    {
        var (h, r, s) = S7Provider.ParseEndpoint(url);
        h.Should().Be(host); r.Should().Be(rack); s.Should().Be(slot);
    }

    [Fact]
    public void Parses_redundant_plc_endpoints_with_query_params()
    {
        var cfg = S7Provider.ParseDetailedEndpoint("s7://192.168.0.10?rack=0&slot=1&backupHost=192.168.0.20&backupRack=0&backupSlot=2");
        cfg.Host.Should().Be("192.168.0.10");
        cfg.Rack.Should().Be(0);
        cfg.Slot.Should().Be(1);
        cfg.BackupHost.Should().Be("192.168.0.20");
        cfg.BackupRack.Should().Be(0);
        cfg.BackupSlot.Should().Be(2);
    }

    [Fact]
    public void Parses_redundant_plc_endpoints_with_comma_syntax()
    {
        var cfg = S7Provider.ParseDetailedEndpoint("s7://192.168.1.50,192.168.1.51?rack=0&slot=2");
        cfg.Host.Should().Be("192.168.1.50");
        cfg.Rack.Should().Be(0);
        cfg.Slot.Should().Be(2);
        cfg.BackupHost.Should().Be("192.168.1.51");
        cfg.BackupRack.Should().Be(0);
        cfg.BackupSlot.Should().Be(2);
    }
}
