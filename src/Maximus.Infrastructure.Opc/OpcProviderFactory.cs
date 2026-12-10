using Microsoft.Extensions.Logging;
using Maximus.Core.Abstractions;
using Maximus.Core.Enums;
using Maximus.Core.Security;
using Maximus.Infrastructure.Opc.Bacnet;
using Maximus.Infrastructure.Opc.Da;
using Maximus.Infrastructure.Opc.EtherNetIp;
using Maximus.Infrastructure.Opc.Modbus;
using Maximus.Infrastructure.Opc.Mqtt;
using Maximus.Infrastructure.Opc.S7;
using Maximus.Infrastructure.Opc.Simulation;
using Maximus.Infrastructure.Opc.Ua;

namespace Maximus.Infrastructure.Opc;

/// <summary>
/// Factory pattern: constructs the correct IOpcProvider for a server's protocol.
/// A global simulation override (Service.SimulationMode) forces Simulation for every
/// server, which is how the service runs on a developer machine with no PLCs.
/// </summary>
public sealed class OpcProviderFactory : IOpcProviderFactory
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly bool _globalSimulation;
    private readonly Func<IOpcDaClient>? _daClientFactory;
    private readonly ICertificateValidationService? _certValidator;
    private readonly ICredentialProvider? _credentials;

    public OpcProviderFactory(ILoggerFactory loggerFactory, bool globalSimulation,
        Func<IOpcDaClient>? daClientFactory = null,
        ICertificateValidationService? certValidator = null,
        ICredentialProvider? credentials = null)
    {
        _loggerFactory = loggerFactory;
        _globalSimulation = globalSimulation;
        _daClientFactory = daClientFactory;
        _certValidator = certValidator;
        _credentials = credentials;
    }

    public IOpcProvider Create(OpcServerDescriptor d)
    {
        var protocol = _globalSimulation ? OpcProtocol.Simulation : d.Protocol;
        return protocol switch
        {
            OpcProtocol.Simulation => new SimulationOpcProvider(d.ServerId),
            OpcProtocol.Ua => new OpcUaProvider(d.ServerId, d.EndpointUrl
                    ?? throw new InvalidOperationException($"UA server {d.ServerId} needs EndpointUrl"),
                    d.UseSecurity,
                    _credentials?.ResolveSecret(d.Username) ?? d.Username,
                    _credentials?.ResolveSecret(d.Password) ?? d.Password,
                    _loggerFactory.CreateLogger<OpcUaProvider>(),
                    _certValidator),
            OpcProtocol.Da => new OpcDaProvider(d.ServerId, d.EndpointUrl
                    ?? throw new InvalidOperationException($"DA server {d.ServerId} needs a ProgID in EndpointUrl"),
                    (_daClientFactory ?? throw new InvalidOperationException("No IOpcDaClient registered"))(),
                    _loggerFactory.CreateLogger<OpcDaProvider>()),
            OpcProtocol.S7 => new S7Provider(d.ServerId, d.EndpointUrl
                    ?? throw new InvalidOperationException($"S7 server {d.ServerId} needs host/rack/slot in EndpointUrl, e.g. s7://192.168.0.1?rack=0&slot=1"),
                    _loggerFactory.CreateLogger<S7Provider>()),
            OpcProtocol.ModbusTcp or OpcProtocol.ModbusRtu => new ModbusProvider(d.ServerId, protocol, d.EndpointUrl
                    ?? throw new InvalidOperationException($"{protocol} server {d.ServerId} needs an EndpointUrl"),
                    _loggerFactory.CreateLogger<ModbusProvider>()),
            OpcProtocol.EtherNetIp => new EtherNetIpProvider(d.ServerId, d.EndpointUrl
                    ?? throw new InvalidOperationException($"EtherNet/IP server {d.ServerId} needs an EndpointUrl, e.g. eip://192.168.1.20?slot=0"),
                    _loggerFactory.CreateLogger<EtherNetIpProvider>()),
            OpcProtocol.Mqtt => new MqttProvider(d.ServerId, d.EndpointUrl
                    ?? throw new InvalidOperationException($"MQTT server {d.ServerId} needs a broker EndpointUrl, e.g. mqtt://192.168.1.50:1883"),
                    d.UseSecurity, d.Username, d.Password, _loggerFactory.CreateLogger<MqttProvider>(),
                    _certValidator, _credentials),
            OpcProtocol.Bacnet => new BacnetProvider(d.ServerId, d.EndpointUrl
                    ?? throw new InvalidOperationException($"BACnet server {d.ServerId} needs an EndpointUrl, e.g. bacnet://192.168.1.30:47808"),
                    _loggerFactory.CreateLogger<BacnetProvider>()),
            _ => throw new NotSupportedException($"Protocol {protocol} not supported")
        };
    }
}
