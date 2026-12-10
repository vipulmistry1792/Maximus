using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Maximus.Core.Security;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.Bacnet;
using Maximus.Infrastructure.Opc.Da;
using Maximus.Infrastructure.Opc.EtherNetIp;
using Maximus.Infrastructure.Opc.Modbus;
using Maximus.Infrastructure.Opc.Mqtt;
using Maximus.Infrastructure.Opc.S7;
using Maximus.Infrastructure.Security;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Maximus.SecurityTests;

public class ProtocolAndDriverSecurityTests
{
    private static X509Certificate2 CreateEphemeralCert(string subjectDns, DateTimeOffset notBefore, DateTimeOffset notAfter)
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var req = new CertificateRequest($"CN={subjectDns}", ecdsa, HashAlgorithmName.SHA256);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName(subjectDns);
        req.CertificateExtensions.Add(san.Build());
        return req.CreateSelfSigned(notBefore, notAfter);
    }

    [Fact]
    public void CertificateValidation_RejectsExpiredUntrustedAndHostMismatchedCerts()
    {
        var svc = new CertificateValidationService();
        var now = DateTimeOffset.UtcNow;

        using var expired = CreateEphemeralCert("plc-gw.plant.local", now.AddDays(-60), now.AddDays(-1));
        svc.Validate(new CertificateCheckRequest(expired, null, SslPolicyErrors.None, "plc-gw.plant.local", RequireChainValidation: false))
            .IsValid.Should().BeFalse();

        using var valid = CreateEphemeralCert("plc-gw.plant.local", now.AddDays(-1), now.AddDays(90));
        svc.Validate(new CertificateCheckRequest(valid, null, SslPolicyErrors.RemoteCertificateChainErrors, "plc-gw.plant.local", RequireChainValidation: true))
            .IsValid.Should().BeFalse();

        svc.Validate(new CertificateCheckRequest(valid, null, SslPolicyErrors.None, "wrong-host.plant.local", RequireChainValidation: true))
            .IsValid.Should().BeFalse();

        using var expiringSoon = CreateEphemeralCert("plc-gw.plant.local", now.AddDays(-1), now.AddDays(10));
        var res = svc.Validate(new CertificateCheckRequest(expiringSoon, null, SslPolicyErrors.None, "plc-gw.plant.local", RequireChainValidation: true, ExpiryWarningDays: 30));
        res.IsValid.Should().BeTrue();
        res.IsExpiringSoon.Should().BeTrue();
    }

    [Theory]
    [InlineData("Matrikon.OPC.Simulation;cmd")]
    [InlineData("..\\..\\evil.ProgID")]
    [InlineData("Opc Server With Spaces")]
    public void OpcDa_RejectsUnsafeProgIds(string unsafeProgId)
    {
        var client = new Mock<IOpcDaClient>();
        Action act = () => _ = new OpcDaProvider("DA1", unsafeProgId, client.Object, NullLogger.Instance);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("s7://192.168.1.10?rack=-1&slot=1")]
    [InlineData("s7://192.168.1.10?rack=8&slot=1")]
    [InlineData("s7://192.168.1.10?rack=0&slot=32")]
    public void SiemensS7_RejectsOutOfRangeRackOrSlot(string endpoint)
    {
        Action act = () => S7Provider.ParseDetailedEndpoint(endpoint);
        act.Should().Throw<Exception>();
    }

    [Fact]
    public async Task Modbus_ReadOnlyEndpoint_BlocksWrites()
    {
        var provider = new ModbusProvider("MOD1", OpcProtocol.ModbusTcp, "modbustcp://127.0.0.1:502?readOnly=true", NullLogger.Instance);
        Func<Task> act = () => provider.WriteAsync("40001", 42, CancellationToken.None);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Theory]
    [InlineData("Tag;DROP TABLE Tags")]
    [InlineData("Bad Tag With Spaces")]
    public void EtherNetIp_CipCodec_RejectsUnsafeSymbolicTags(string badSymbol)
    {
        Action act = () => CipCodec.EncodeSymbolicPath(badSymbol);
        act.Should().Throw<FormatException>();
    }

    [Fact]
    public async Task EtherNetIp_ReadOnlyEndpoint_BlocksWrites()
    {
        var provider = new EtherNetIpProvider("EIP1", "eip://127.0.0.1:44818?readOnly=true", NullLogger.Instance);
        Func<Task> act = () => provider.WriteAsync("BlenderSpeed", 10, CancellationToken.None);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Mqtt_RejectsOversizedPacket_AndEnforcesReadOnlyAndTopicAcls()
    {
        // Packet claiming RemainingLength > maxPacketBytes must be rejected before allocation DoS
        byte[] maliciousFrame = { (byte)(MqttPacketCodec.TypePublish << 4), 0x80, 0x80, 0x04 }; // 65536+ bytes claimed
        using var ms = new MemoryStream(maliciousFrame);
        Func<Task> packetAct = () => MqttPacketCodec.ReadPacketAsync(ms, CancellationToken.None, maxPacketBytes: 1024);
        await packetAct.Should().ThrowAsync<IOException>();

        // Read-only MQTT server blocks publishing
        await using var roMqtt = new MqttProvider("MQ1", "mqtt://127.0.0.1:1883?readOnly=true", false, null, null, NullLogger.Instance);
        Func<Task> roWrite = () => roMqtt.WriteAsync("plant/cmd/start", "1", CancellationToken.None);
        await roWrite.Should().ThrowAsync<UnauthorizedAccessException>();

        // Write topic ACL blocks publishing to unauthorized topics
        await using var aclMqtt = new MqttProvider("MQ2", "mqtt://127.0.0.1:1883?writeTopics=plant/safe/+", false, null, null, NullLogger.Instance);
        Func<Task> aclWrite = () => aclMqtt.WriteAsync("plant/safety/trip", "1", CancellationToken.None);
        await aclWrite.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Bacnet_ReadOnlyEndpoint_BlocksWriteProperty()
    {
        await using var bacnet = new BacnetProvider("BAC1", "bacnet://127.0.0.1:47808?readOnly=true", NullLogger.Instance);
        Func<Task> act = () => bacnet.WriteAsync("AI:1", 22.5, CancellationToken.None);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }
}
