using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using Maximus.Core.Abstractions;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc;
using Maximus.Infrastructure.Opc.Simulation;
using Xunit;

namespace Maximus.UnitTests;

public class OpcProviderFactoryTests
{
    private static OpcServerDescriptor Desc(OpcProtocol p) =>
        new("S1", p, "opc.tcp://x:4840", null, null, false, 1000, 1000);

    [Fact]
    public void Global_simulation_override_forces_simulation()
    {
        var f = new OpcProviderFactory(NullLoggerFactory.Instance, globalSimulation: true);
        f.Create(Desc(OpcProtocol.Ua)).Should().BeOfType<SimulationOpcProvider>();
    }

    [Fact]
    public void Simulation_protocol_builds_simulation_provider()
    {
        var f = new OpcProviderFactory(NullLoggerFactory.Instance, globalSimulation: false);
        var p = f.Create(Desc(OpcProtocol.Simulation));
        p.Protocol.Should().Be(OpcProtocol.Simulation);
    }

    [Theory]
    [InlineData(OpcProtocol.ModbusTcp, "modbustcp://127.0.0.1:502?unitId=1")]
    [InlineData(OpcProtocol.ModbusRtu, "modbusrtu://tcp://127.0.0.1:4001?unitId=1")]
    [InlineData(OpcProtocol.EtherNetIp, "eip://127.0.0.1:44818?slot=0")]
    [InlineData(OpcProtocol.Mqtt, "mqtt://127.0.0.1:1883")]
    [InlineData(OpcProtocol.Bacnet, "bacnet://127.0.0.1:47808")]
    public void Industrial_protocols_build_matching_providers(OpcProtocol protocol, string endpoint)
    {
        var f = new OpcProviderFactory(NullLoggerFactory.Instance, globalSimulation: false);
        var p = f.Create(new OpcServerDescriptor("S1", protocol, endpoint, null, null, false, 1000, 1000));
        p.Protocol.Should().Be(protocol);
    }
}
