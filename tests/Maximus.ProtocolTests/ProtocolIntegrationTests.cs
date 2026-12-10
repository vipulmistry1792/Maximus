using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc;
using Maximus.Infrastructure.Opc.Bacnet;
using Maximus.Infrastructure.Opc.Da;
using Maximus.Infrastructure.Opc.EtherNetIp;
using Maximus.Infrastructure.Opc.Modbus;
using Maximus.Infrastructure.Opc.Mqtt;
using Maximus.Infrastructure.Opc.Simulation;
using Maximus.Infrastructure.Opc.Ua;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Maximus.ProtocolTests;

public class ProtocolIntegrationTests
{
    [Theory]
    [InlineData(OpcProtocol.Simulation, "")]
    [InlineData(OpcProtocol.S7, "s7://127.0.0.1?rack=0&slot=1")]
    [InlineData(OpcProtocol.ModbusTcp, "modbustcp://127.0.0.1:502?unitId=1")]
    [InlineData(OpcProtocol.ModbusRtu, "modbusrtu://tcp://127.0.0.1:4001?unitId=1")]
    [InlineData(OpcProtocol.EtherNetIp, "eip://127.0.0.1:44818?slot=0")]
    [InlineData(OpcProtocol.Mqtt, "mqtt://127.0.0.1:1883")]
    [InlineData(OpcProtocol.Bacnet, "bacnet://127.0.0.1:47808")]
    public void Factory_Constructs_All_Protocols_And_SimulationOverride(OpcProtocol proto, string ep)
    {
        var realFactory = new OpcProviderFactory(NullLoggerFactory.Instance, globalSimulation: false);
        var provider = realFactory.Create(new OpcServerDescriptor("DEV1", proto, ep, null, null, false, 1000, 1000));
        provider.Protocol.Should().Be(proto);

        var simFactory = new OpcProviderFactory(NullLoggerFactory.Instance, globalSimulation: true);
        simFactory.Create(new OpcServerDescriptor("DEV1", proto, ep, null, null, false, 1000, 1000))
            .Should().BeOfType<SimulationOpcProvider>();
    }

    [Fact]
    public void MachineRecipe_Canonicalize_Strips_New_Protocol_Suffixes()
    {
        var opts = new MultiMachineRecipeOptions();
        opts.Canonicalize("BLENDER_MODBUSTCP").Should().Be("BLENDER");
        opts.Canonicalize("MIXER_MODBUSRTU").Should().Be("MIXER");
        opts.Canonicalize("LINE1_ETHERNETIP").Should().Be("LINE1");
        opts.Canonicalize("LINE2_EIP").Should().Be("LINE2");
        opts.Canonicalize("SENSOR_MQTT").Should().Be("SENSOR");
        opts.Canonicalize("AHU1_BACNET").Should().Be("AHU1");
    }

    [Fact]
    public void ModbusAddress_And_Codec_Parse_Scale_And_Convert_Types()
    {
        var a1 = ModbusAddress.Parse("40001", TagDataType.Int);
        a1.Area.Should().Be(ModbusArea.HoldingRegister);
        a1.Address.Should().Be(0);

        var a2 = ModbusAddress.Parse("2@HR:100?swap=cdab&unsigned=true&scale=0.1&offset=5", TagDataType.Float);
        a2.UnitIdOverride.Should().Be(2);
        a2.Address.Should().Be(100);
        a2.Unsigned.Should().BeTrue();
        a2.Scale.Should().BeApproximately(0.1, 1e-6);
        a2.Offset.Should().BeApproximately(5.0, 1e-6);

        var regs = ModbusCodec.EncodeRegisters(42.5f, TagDataType.Float, 2, ModbusWordOrder.CdAb);
        var decoded = (float)ModbusCodec.DecodeRegisters(regs, TagDataType.Float, ModbusWordOrder.CdAb)!;
        decoded.Should().BeApproximately(42.5f, 0.001f);

        var scaledRaw = new byte[] { 0x03, 0xE8 }; // 1000 -> *0.1 + 5 = 105
        var scaledAddr = ModbusAddress.Parse("HR:0?scale=0.1&offset=5", TagDataType.Float);
        var scaledInt = ModbusAddress.Parse("HR:0?len=1&scale=0.1&offset=5", TagDataType.Float);
        ((float)ModbusCodec.DecodeFromBlockPayload(scaledInt, 0, scaledRaw)!).Should().BeApproximately(105f, 0.01f);
        scaledAddr.Scale.Should().BeApproximately(0.1, 1e-6);
    }

    [Fact]
    public async Task ModbusTcp_Coalesces_Blocks_And_FallsBack_On_SparseHole_And_FailsOver()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        // Primary listener (serves registers 0..5, but throws 0x02 on register 10)
        var primary = new TcpListener(IPAddress.Loopback, 0);
        primary.Start();
        int pPort = ((IPEndPoint)primary.LocalEndpoint).Port;

        // Backup listener (used when primary shuts down)
        var backup = new TcpListener(IPAddress.Loopback, 0);
        backup.Start();
        int bPort = ((IPEndPoint)backup.LocalEndpoint).Port;

        int primaryRequestCount = 0;
        ushort[] regs = { 100, 0b0000_1000, 200, 0, 0, 0 };
        var fRegs = ModbusCodec.EncodeRegisters(123.75f, TagDataType.Float, 2, ModbusWordOrder.CdAb);
        regs[4] = fRegs[0];
        regs[5] = fRegs[1];

        async Task ServeModbusAsync(TcpListener listener, Action onReq, bool acceptHoleFail)
        {
            while (!cts.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(cts.Token); } catch { break; }
                _ = Task.Run(async () =>
                {
                    using (client)
                    using (var s = client.GetStream())
                    {
                        while (!cts.IsCancellationRequested)
                        {
                            var mbap = new byte[7];
                            try { await s.ReadExactlyAsync(mbap, cts.Token); } catch { break; }
                            ushort tx = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(0, 2));
                            ushort len = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(4, 2));
                            byte unit = mbap[6];
                            var pdu = new byte[len - 1];
                            await s.ReadExactlyAsync(pdu, cts.Token);
                            onReq();

                            byte fc = pdu[0];
                            byte[] respPdu;
                            if (fc == ModbusCodec.FcReadHoldingRegisters)
                            {
                                ushort start = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(1, 2));
                                ushort cnt = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(3, 2));
                                if (acceptHoleFail && start + cnt > regs.Length)
                                {
                                    respPdu = new byte[] { (byte)(fc | 0x80), 0x02 }; // Illegal Data Address
                                }
                                else
                                {
                                    respPdu = new byte[2 + cnt * 2];
                                    respPdu[0] = fc;
                                    respPdu[1] = (byte)(cnt * 2);
                                    for (int i = 0; i < cnt; i++)
                                        BinaryPrimitives.WriteUInt16BigEndian(respPdu.AsSpan(2 + i * 2, 2), regs[start + i]);
                                }
                            }
                            else if (fc == ModbusCodec.FcWriteSingleRegister)
                            {
                                ushort addr = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(1, 2));
                                regs[addr] = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(3, 2));
                                respPdu = pdu;
                            }
                            else
                            {
                                respPdu = new byte[] { (byte)(fc | 0x80), 0x01 };
                            }

                            var outBuf = new byte[7 + respPdu.Length];
                            BinaryPrimitives.WriteUInt16BigEndian(outBuf.AsSpan(0, 2), tx);
                            BinaryPrimitives.WriteUInt16BigEndian(outBuf.AsSpan(4, 2), (ushort)(1 + respPdu.Length));
                            outBuf[6] = unit;
                            respPdu.CopyTo(outBuf, 7);
                            await s.WriteAsync(outBuf, cts.Token);
                        }
                    }
                });
            }
        }

        _ = ServeModbusAsync(primary, () => Interlocked.Increment(ref primaryRequestCount), acceptHoleFail: true);
        _ = ServeModbusAsync(backup, () => { }, acceptHoleFail: true);

        await using var provider = new ModbusProvider("MODBUS1", OpcProtocol.ModbusTcp,
            $"modbustcp://127.0.0.1:{pPort},127.0.0.1:{bPort}?unitId=1&wordOrder=CDAB&maxGap=4", NullLogger.Instance);
        await provider.ConnectAsync(cts.Token);

        // 1) Coalesced read: HR:0, HR:1.3, HR:2, HR:4 (Float) must execute in ONE single FC03 frame!
        var tags = new[]
        {
            new MonitoredTag("DEV1", "R0", "HR:0", AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Int),
            new MonitoredTag("DEV1", "Bit3", "HR:1.3", AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Bool),
            new MonitoredTag("DEV1", "R2", "HR:2", AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Int),
            new MonitoredTag("DEV1", "F4", "HR:4", AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Float)
        };
        var readings = await provider.ReadAsync(tags, cts.Token);
        primaryRequestCount.Should().Be(1);
        readings.Should().OnlyContain(r => r.Quality == Quality.Good);
        readings.Single(r => r.TagName == "R0").Value.Should().Be(100);
        readings.Single(r => r.TagName == "Bit3").Value.Should().Be(true);
        readings.Single(r => r.TagName == "R2").Value.Should().Be(200);
        ((float)readings.Single(r => r.TagName == "F4").Value!).Should().BeApproximately(123.75f, 0.001f);

        // 2) Sparse hole fallback: HR:2 + HR:10 (unmapped hole) -> HR:2 Good, HR:10 Bad
        var sparseReadings = await provider.ReadAsync(new[]
        {
            new MonitoredTag("DEV1", "R2", "HR:2", AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Int),
            new MonitoredTag("DEV1", "BadHole", "HR:10", AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Int)
        }, cts.Token);
        sparseReadings.Single(r => r.TagName == "R2").Quality.Should().Be(Quality.Good);
        sparseReadings.Single(r => r.TagName == "BadHole").Quality.Should().Be(Quality.Bad);

        // 3) Read-modify-write register bit + Failover when primary drops
        await provider.WriteAsync("HR:1.0", true, cts.Token);
        (regs[1] & 1).Should().Be(1);

        primary.Stop();
        // Force disconnect + reconnect -> fails over to backup seamlessly
        await provider.DisconnectAsync(cts.Token);
        await provider.ConnectAsync(cts.Token);
        var backupRead = await provider.ReadAsync(new[] { tags[0] }, cts.Token);
        backupRead[0].Quality.Should().Be(Quality.Good);

        backup.Stop();
    }

    [Fact]
    public async Task ModbusRtu_OverTcp_Retries_Corrupt_Crc_And_Succeeds()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        int attempt = 0;
        _ = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync(cts.Token);
            using var s = client.GetStream();
            while (!cts.IsCancellationRequested)
            {
                var req = new byte[8];
                try { await s.ReadExactlyAsync(req, cts.Token); } catch { break; }
                attempt++;

                var resp = new byte[7];
                resp[0] = req[0];
                resp[1] = ModbusCodec.FcReadHoldingRegisters;
                resp[2] = 2;
                BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(3, 2), 512);
                ushort rCrc = ModbusCodec.ComputeCrc16(resp.AsSpan(0, 5));
                // Corrupt CRC on 1st attempt to verify automatic RTU retry!
                if (attempt == 1) rCrc ^= 0xFFFF;
                BinaryPrimitives.WriteUInt16LittleEndian(resp.AsSpan(5, 2), rCrc);
                await s.WriteAsync(resp, cts.Token);
            }
        }, cts.Token);

        await using var provider = new ModbusProvider("RTU1", OpcProtocol.ModbusRtu,
            $"modbusrtu://tcp://127.0.0.1:{port}?unitId=3&retries=2", NullLogger.Instance);
        await provider.ConnectAsync(cts.Token);

        var r = await provider.ReadAsync(new[]
        {
            new MonitoredTag("DEV1", "Speed", "HR:10", AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Int)
        }, cts.Token);
        r[0].Quality.Should().Be(Quality.Good);
        r[0].Value.Should().Be(512);
        attempt.Should().Be(2);
        listener.Stop();
    }

    [Fact]
    public async Task EtherNetIp_Batch_MultipleServicePacket_And_BitWrite_And_Fallback_Work()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        int dintStatusWord = 0b0101;
        bool rejectMultiService = false;
        int sendRrCount = 0;

        _ = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync(cts.Token);
            using var s = client.GetStream();
            while (!cts.IsCancellationRequested)
            {
                var hdr = new byte[24];
                try { await s.ReadExactlyAsync(hdr, cts.Token); } catch { break; }
                ushort cmd = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(0, 2));
                ushort len = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(2, 2));
                var data = len > 0 ? new byte[len] : Array.Empty<byte>();
                if (len > 0) await s.ReadExactlyAsync(data, cts.Token);

                if (cmd == CipCodec.CmdRegisterSession)
                {
                    await s.WriteAsync(CipCodec.BuildEncapPacket(CipCodec.CmdRegisterSession, 0x11223344, data), cts.Token);
                }
                else if (cmd == CipCodec.CmdSendRrData)
                {
                    Interlocked.Increment(ref sendRrCount);
                    var cip = CipCodec.ExtractSendRrDataCipPayload(data);
                    byte svc = cip[0];
                    byte[] cipResp;

                    if (svc == CipCodec.SvcMultipleServicePacket)
                    {
                        if (rejectMultiService)
                        {
                            cipResp = new byte[] { CipCodec.SvcMultipleServicePacket | 0x80, 0x00, 0x08, 0x00 };
                        }
                        else
                        {
                            // Return 2 replies: REAL 98.6 and DINT dintStatusWord
                            var r1 = new byte[10];
                            r1[0] = CipCodec.SvcReadTag | 0x80;
                            BinaryPrimitives.WriteUInt16LittleEndian(r1.AsSpan(4, 2), CipCodec.TypeReal);
                            BinaryPrimitives.WriteSingleLittleEndian(r1.AsSpan(6, 4), 98.6f);

                            var r2 = new byte[10];
                            r2[0] = CipCodec.SvcReadTag | 0x80;
                            BinaryPrimitives.WriteUInt16LittleEndian(r2.AsSpan(4, 2), CipCodec.TypeDint);
                            BinaryPrimitives.WriteInt32LittleEndian(r2.AsSpan(6, 4), dintStatusWord);

                            // Offset table (count=2, off0=6, off1=16) + r1 + r2
                            var ms = new MemoryStream();
                            ms.Write(new byte[] { CipCodec.SvcMultipleServicePacket | 0x80, 0x00, 0x00, 0x00 });
                            var meta = new byte[6];
                            BinaryPrimitives.WriteUInt16LittleEndian(meta.AsSpan(0, 2), 2);
                            BinaryPrimitives.WriteUInt16LittleEndian(meta.AsSpan(2, 2), 6);
                            BinaryPrimitives.WriteUInt16LittleEndian(meta.AsSpan(4, 2), 16);
                            ms.Write(meta);
                            ms.Write(r1);
                            ms.Write(r2);
                            cipResp = ms.ToArray();
                        }
                    }
                    else if (svc == CipCodec.SvcReadTag)
                    {
                        var r = new byte[10];
                        r[0] = CipCodec.SvcReadTag | 0x80;
                        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(4, 2), CipCodec.TypeDint);
                        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(6, 4), dintStatusWord);
                        cipResp = r;
                    }
                    else if (svc == CipCodec.SvcReadModifyWriteTag)
                    {
                        byte pathBytes = (byte)(cip[1] * 2);
                        int off = 2 + pathBytes;
                        uint orMask = BinaryPrimitives.ReadUInt32LittleEndian(cip.AsSpan(off + 2, 4));
                        uint andMask = BinaryPrimitives.ReadUInt32LittleEndian(cip.AsSpan(off + 6, 4));
                        dintStatusWord = (int)(((uint)dintStatusWord & andMask) | orMask);
                        cipResp = new byte[] { CipCodec.SvcReadModifyWriteTag | 0x80, 0x00, 0x00, 0x00 };
                    }
                    else
                    {
                        cipResp = new byte[] { (byte)(svc | 0x80), 0x00, 0x08, 0x00 };
                    }

                    await s.WriteAsync(CipCodec.BuildSendRrDataPacket(0x11223344, cipResp, null), cts.Token);
                }
            }
        }, cts.Token);

        await using var provider = new EtherNetIpProvider("EIP1", $"eip://127.0.0.1:{port}?direct=true", NullLogger.Instance);
        await provider.ConnectAsync(cts.Token);

        var tags = new[]
        {
            new MonitoredTag("PLC1", "BoilerTemp", "Program:Main.BoilerTemp", AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Float),
            new MonitoredTag("PLC1", "Bit2",       "StatusWord.2",           AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Bool)
        };
        var readings = await provider.ReadAsync(tags, cts.Token);
        sendRrCount.Should().Be(1); // Batched in ONE MultipleServicePacket!
        ((float)readings[0].Value!).Should().BeApproximately(98.6f, 0.01f);
        readings[1].Value.Should().Be(true); // bit 2 of 0b0101 is 1

        // Bit write via CIP Read-Modify-Write 0x4E sets bit 1 without clearing bit 0 or 2
        await provider.WriteAsync("StatusWord.1", true, cts.Token);
        dintStatusWord.Should().Be(0b0111);

        // Verify downgrade to single reads when MultipleServicePacket returns 0x08
        rejectMultiService = true;
        var downgraded = await provider.ReadAsync(tags, cts.Token);
        downgraded.Should().HaveCount(2);
        downgraded.Should().OnlyContain(r => r.Quality == Quality.Good);

        listener.Stop();
    }

    [Fact]
    public async Task Mqtt_Lwt_Qos1PubAck_JsonWrite_And_AutoReconnect_Work()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        bool seenLwtFlag = false;
        int connections = 0;
        string? jsonPublished = null;
        var gotResubscribeTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        _ = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(cts.Token); } catch { break; }
                int connNum = Interlocked.Increment(ref connections);
                _ = Task.Run(async () =>
                {
                    using (client)
                    using (var s = client.GetStream())
                    {
                        while (!cts.IsCancellationRequested)
                        {
                            byte pktType, flags;
                            byte[] body;
                            try { (pktType, flags, body) = await MqttPacketCodec.ReadPacketAsync(s, cts.Token); } catch { break; }

                            if (pktType == MqttPacketCodec.TypeConnect)
                            {
                                // CONNECT flags are right after protocol name (2+4) + level (1) = index 7
                                if ((body[7] & 0x04) != 0) seenLwtFlag = true;
                                await s.WriteAsync(new byte[] { 0x20, 0x02, 0x00, 0x00 }, cts.Token);
                            }
                            else if (pktType == MqttPacketCodec.TypeSubscribe)
                            {
                                ushort pid = BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(0, 2));
                                await s.WriteAsync(new byte[] { 0x90, 0x03, (byte)(pid >> 8), (byte)pid, 0x00 }, cts.Token);
                                var payload = Encoding.UTF8.GetBytes("{\"metrics\":{\"temp\":" + (connNum == 1 ? "51.0" : "62.0") + "}}");
                                await s.WriteAsync(MqttPacketCodec.BuildPublish("plant/b1/tel", payload), cts.Token);

                                if (connNum == 2)
                                {
                                    gotResubscribeTcs.TrySetResult(true);
                                }
                            }
                            else if (pktType == MqttPacketCodec.TypePublish)
                            {
                                var (_, pid, payload) = MqttPacketCodec.ParsePublishBody(body, flags);
                                jsonPublished = Encoding.UTF8.GetString(payload);
                                if (((flags >> 1) & 0x03) == 1)
                                    await s.WriteAsync(MqttPacketCodec.BuildPubAck(pid), cts.Token);

                                // Drop first broker connection after first QoS1 write to trigger auto-reconnect!
                                if (connNum == 1)
                                    break;
                            }
                        }
                    }
                });
            }
        }, cts.Token);

        await using var provider = new MqttProvider("MQTT1",
            $"mqtt://127.0.0.1:{port}?lwtTopic=ccs/status&lwtPayload=offline&lwtQos=1&lwtRetain=true",
            false, null, null, NullLogger.Instance);

        var readings = new List<TagReading>();
        var firstMsg = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.ValueChanged += (_, r) =>
        {
            lock (readings) readings.Add(r);
            firstMsg.TrySetResult(true);
        };

        await provider.ConnectAsync(cts.Token);
        seenLwtFlag.Should().BeTrue();

        await provider.SubscribeAsync(new[]
        {
            new MonitoredTag("B1", "Temp", "plant/b1/tel#$.metrics.temp", AcquisitionMode.Subscription, 1000, 1000, 0, 10, TagDataType.Double)
        }, cts.Token);
        await firstMsg.Task.WaitAsync(cts.Token);

        // Write QoS=1 structured JSON -> awaits PUBACK cleanly -> triggers simulated broker drop
        await provider.WriteAsync("plant/b1/set#$.rpm?qos=1&jsonWrite=true", 320, cts.Token);
        jsonPublished.Should().Be("{\"rpm\":320}");

        // Wait for automatic reconnect + automatic topic resubscribe on connection #2
        await gotResubscribeTcs.Task.WaitAsync(cts.Token);
        await Task.Delay(150, cts.Token);
        lock (readings) readings.Select(r => (double)r.Value!).Should().Contain(62.0);

        listener.Stop();
    }

    [Fact]
    public async Task Bacnet_ReadPropertyMultiple_ArrayIndex_Dnet_And_Fallback_Work()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var deviceUdp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)deviceUdp.Client.LocalEndPoint!).Port;

        bool sawBbmdRegister = false;
        bool rejectRpm = false;
        bool sawDnetHeader = false;
        int udpRpmCalls = 0;

        _ = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                UdpReceiveResult req;
                try { req = await deviceUdp.ReceiveAsync(cts.Token); } catch { break; }

                // Check BVLC Register-Foreign-Device (0x05)
                if (req.Buffer.Length >= 6 && req.Buffer[1] == BacnetCodec.BvlcRegisterForeignDevice)
                {
                    sawBbmdRegister = true;
                    await deviceUdp.SendAsync(new byte[] { BacnetCodec.BvlcType, BacnetCodec.BvlcResult, 0x00, 0x06, 0x00, 0x00 }, req.RemoteEndPoint, cts.Token);
                    continue;
                }

                // Locate APDU past BVLC (4) + variable NPDU
                byte npduCtrl = req.Buffer[5];
                int apduOff = 6;
                if ((npduCtrl & 0x20) != 0)
                {
                    sawDnetHeader = true;
                    byte dlen = req.Buffer[apduOff + 2];
                    apduOff += 3 + dlen + 1;
                }

                byte pduType = (byte)(req.Buffer[apduOff] & 0xF0);
                if (pduType != BacnetCodec.PduConfirmedRequest) continue;
                byte invokeId = req.Buffer[apduOff + 2];
                byte svc = req.Buffer[apduOff + 3];

                if (svc == BacnetCodec.SvcReadPropertyMultiple)
                {
                    Interlocked.Increment(ref udpRpmCalls);
                    if (rejectRpm)
                    {
                        var rej = new byte[] { BacnetCodec.BvlcType, BacnetCodec.BvlcOriginalUnicast, 0x00, 0x09, 0x01, 0x00, BacnetCodec.PduReject, invokeId, 0x09 };
                        await deviceUdp.SendAsync(rej, req.RemoteEndPoint, cts.Token);
                        continue;
                    }

                    // Inject stray broadcast IAm frame BEFORE real reply to verify strict InvokeId correlation!
                    var stray = new byte[] { BacnetCodec.BvlcType, BacnetCodec.BvlcOriginalBroadcast, 0x00, 0x08, 0x01, 0x00, BacnetCodec.PduUnconfirmedRequest, 0x00 };
                    await deviceUdp.SendAsync(stray, req.RemoteEndPoint, cts.Token);

                    // Build RPM Complex-ACK returning AI:1=74.25 (Good) and AV:2=88.5 (Good)
                    using var ms = new MemoryStream();
                    ms.Write(new byte[] { BacnetCodec.BvlcType, BacnetCodec.BvlcOriginalUnicast, 0, 0, 0x01, 0x00 });
                    ms.Write(new byte[] { BacnetCodec.PduComplexAck, invokeId, svc });

                    void WriteAccessResult(ushort objType, uint inst, float val)
                    {
                        ms.WriteByte(0x0C);
                        var oid = new byte[4];
                        BinaryPrimitives.WriteUInt32BigEndian(oid, ((uint)objType << 22) | inst);
                        ms.Write(oid);
                        ms.WriteByte(0x1E);
                        ms.Write(new byte[] { 0x29, 85 }); // propId 85
                        ms.WriteByte(0x4E);
                        ms.WriteByte(0x44);
                        var fb = new byte[4];
                        BinaryPrimitives.WriteSingleBigEndian(fb, val);
                        ms.Write(fb);
                        ms.WriteByte(0x4F);
                        ms.WriteByte(0x1F);
                    }

                    WriteAccessResult(0, 1, 74.25f); // AI:1
                    WriteAccessResult(2, 2, 88.50f); // AV:2

                    var resp = ms.ToArray();
                    BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(2, 2), (ushort)resp.Length);
                    await deviceUdp.SendAsync(resp, req.RemoteEndPoint, cts.Token);
                }
                else if (svc == BacnetCodec.SvcReadProperty)
                {
                    using var ms = new MemoryStream();
                    ms.Write(new byte[] { BacnetCodec.BvlcType, BacnetCodec.BvlcOriginalUnicast, 0, 0, 0x01, 0x00 });
                    ms.Write(new byte[] { BacnetCodec.PduComplexAck, invokeId, svc });
                    ms.WriteByte(0x3E);
                    ms.WriteByte(0x44);
                    var f = new byte[4];
                    BinaryPrimitives.WriteSingleBigEndian(f, 55.0f);
                    ms.Write(f);
                    ms.WriteByte(0x3F);
                    var resp = ms.ToArray();
                    BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(2, 2), (ushort)resp.Length);
                    await deviceUdp.SendAsync(resp, req.RemoteEndPoint, cts.Token);
                }
            }
        }, cts.Token);

        await using var provider = new BacnetProvider("BAC1",
            $"bacnet://127.0.0.1:{port}?bbmd=true&ttl=120&dnet=10&dadr=5", NullLogger.Instance);
        await provider.ConnectAsync(cts.Token);
        sawBbmdRegister.Should().BeTrue();

        var tags = new[]
        {
            new MonitoredTag("AHU1", "T1", "AI:1", AcquisitionMode.Polling, 1000, 1000, 0, 10, TagDataType.Float),
            new MonitoredTag("AHU1", "T2", "AV:2:PresentValue[8]", AcquisitionMode.Polling, 1000, 1000, 0, 10, TagDataType.Float)
        };
        var readings = await provider.ReadAsync(tags, cts.Token);
        sawDnetHeader.Should().BeTrue();
        udpRpmCalls.Should().Be(1); // Batched in ONE RPM packet!
        ((float)readings[0].Value!).Should().BeApproximately(74.25f, 0.001f);
        ((float)readings[1].Value!).Should().BeApproximately(88.50f, 0.001f);

        // Verify graceful fallback to ReadProperty when RPM returns Reject
        rejectRpm = true;
        var fbReadings = await provider.ReadAsync(tags, cts.Token);
        fbReadings.Should().OnlyContain(r => r.Quality == Quality.Good && Math.Abs((float)r.Value! - 55.0f) < 0.01f);
    }

    [Fact]
    public void OpcUa_Parses_Primary_And_Backup_Failover_Endpoints()
    {
        var list1 = OpcUaProvider.ParseEndpoints("opc.tcp://10.0.0.1:4840,opc.tcp://10.0.0.2:4840");
        list1.Should().Equal("opc.tcp://10.0.0.1:4840", "opc.tcp://10.0.0.2:4840");

        var list2 = OpcUaProvider.ParseEndpoints("opc.tcp://10.0.0.1:4840?backupHost=10.0.0.2");
        list2.Should().Equal("opc.tcp://10.0.0.1:4840", "opc.tcp://10.0.0.2:4840");
    }

    [Fact]
    public async Task OpcDa_FailsOver_ProgIds_And_Maps_Uncertain_Quality_And_DataType()
    {
        var mock = new StubDaClient();
        await using var da = new OpcDaProvider("DA1", "Bad.ProgId.1,Good.ProgId.2", mock, NullLogger.Instance);
        await da.ConnectAsync(CancellationToken.None);
        da.Status.Should().Be(DeviceStatus.Online);
        mock.ConnectedProgId.Should().Be("Good.ProgId.2");

        await da.SubscribeAsync(new[]
        {
            new MonitoredTag("B1", "TempTag", "Item.Temp", AcquisitionMode.Subscription, 500, 500, 0, 10, TagDataType.Double)
        }, CancellationToken.None);

        TagReading? emitted = null;
        da.ValueChanged += (_, r) => emitted = r;
        mock.RaiseChange("Item.Temp", 44.5, 0x40); // 0x40 = Uncertain
        emitted.Should().NotBeNull();
        emitted!.TagName.Should().Be("TempTag");
        emitted.DeviceId.Should().Be("B1");
        emitted.Quality.Should().Be(Quality.Uncertain);
        emitted.DataType.Should().Be(TagDataType.Double);

        var polled = await da.ReadAsync(new[]
        {
            new MonitoredTag("B1", "TempTag", "Item.Temp", AcquisitionMode.Polling, 500, 500, 0, 10, TagDataType.Double)
        }, CancellationToken.None);
        polled[0].Quality.Should().Be(Quality.Uncertain);
        polled[0].TagName.Should().Be("TempTag");
        polled[0].DataType.Should().Be(TagDataType.Double);
    }

    [Fact]
    public void Bacnet_Rpm_Decoder_Distinguishes_Multiple_ArrayIndexes()
    {
        // Complex-ACK with AV:1 Prop 87 ArrayIdx 1 = 10.0 and ArrayIdx 2 = 20.0
        using var ms = new MemoryStream();
        ms.Write(new byte[] { BacnetCodec.BvlcType, BacnetCodec.BvlcOriginalUnicast, 0, 0, 0x01, 0x00 });
        ms.Write(new byte[] { BacnetCodec.PduComplexAck, 7, BacnetCodec.SvcReadPropertyMultiple });
        ms.WriteByte(0x0C);
        var oid = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(oid, (2u << 22) | 1u); // AV:1
        ms.Write(oid);
        ms.WriteByte(0x1E);

        void WriteArrProp(byte arrIdx, float val)
        {
            ms.Write(new byte[] { 0x29, 87 });  // Context Tag 2 Prop 87
            ms.Write(new byte[] { 0x39, arrIdx }); // Context Tag 3 ArrayIndex
            ms.WriteByte(0x4E);
            ms.WriteByte(0x44);
            var fb = new byte[4];
            BinaryPrimitives.WriteSingleBigEndian(fb, val);
            ms.Write(fb);
            ms.WriteByte(0x4F);
        }

        WriteArrProp(1, 10.0f);
        WriteArrProp(2, 20.0f);
        ms.WriteByte(0x1F);

        var pkt = ms.ToArray();
        BinaryPrimitives.WriteUInt16BigEndian(pkt.AsSpan(2, 2), (ushort)pkt.Length);

        var types = new Dictionary<(ushort, uint, uint, uint?), TagDataType>
        {
            [(2, 1, 87, 1u)] = TagDataType.Float,
            [(2, 1, 87, 2u)] = TagDataType.Float
        };
        var items = BacnetCodec.DecodeReadPropertyMultipleResponse(pkt, 7, types);
        items.Should().HaveCount(2);
        items[0].ArrayIndex.Should().Be(1u);
        ((float)items[0].Value!).Should().BeApproximately(10.0f, 0.01f);
        items[1].ArrayIndex.Should().Be(2u);
        ((float)items[1].Value!).Should().BeApproximately(20.0f, 0.01f);
    }

    [Fact]
    public async Task Mqtt_Isolates_Identical_TagNames_Across_Different_Devices()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        _ = Task.Run(async () =>
        {
            using var c = await listener.AcceptTcpClientAsync(cts.Token);
            using var s = c.GetStream();
            while (!cts.IsCancellationRequested)
            {
                byte t, f; byte[] b;
                try { (t, f, b) = await MqttPacketCodec.ReadPacketAsync(s, cts.Token); } catch { break; }
                if (t == MqttPacketCodec.TypeConnect)
                    await s.WriteAsync(new byte[] { 0x20, 0x02, 0x00, 0x00 }, cts.Token);
                else if (t == MqttPacketCodec.TypeSubscribe)
                {
                    ushort pid = BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(0, 2));
                    await s.WriteAsync(new byte[] { 0x90, 0x03, (byte)(pid >> 8), (byte)pid, 0x00 }, cts.Token);
                    await s.WriteAsync(MqttPacketCodec.BuildPublish("m1/temp", Encoding.UTF8.GetBytes("25.5")), cts.Token);
                    await s.WriteAsync(MqttPacketCodec.BuildPublish("m2/temp", Encoding.UTF8.GetBytes("78.5")), cts.Token);
                }
            }
        }, cts.Token);

        await using var mqtt = new MqttProvider("MQTT_MULTI", $"mqtt://127.0.0.1:{port}", false, null, null, NullLogger.Instance);
        int seen = 0;
        var bothDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        mqtt.ValueChanged += (_, _) => { if (Interlocked.Increment(ref seen) == 2) bothDone.TrySetResult(true); };

        await mqtt.ConnectAsync(cts.Token);
        var m1Tag = new MonitoredTag("Mixer1", "Temp", "m1/temp", AcquisitionMode.Subscription, 1000, 1000, 0, 10, TagDataType.Double);
        var m2Tag = new MonitoredTag("Mixer2", "Temp", "m2/temp", AcquisitionMode.Subscription, 1000, 1000, 0, 10, TagDataType.Double);
        await mqtt.SubscribeAsync(new[] { m1Tag, m2Tag }, cts.Token);

        await bothDone.Task.WaitAsync(cts.Token);
        var polled = await mqtt.ReadAsync(new[] { m1Tag, m2Tag }, cts.Token);
        polled.Single(r => r.DeviceId == "Mixer1").Value.Should().Be(25.5);
        polled.Single(r => r.DeviceId == "Mixer2").Value.Should().Be(78.5);
        listener.Stop();
    }

    private sealed class StubDaClient : IOpcDaClient
    {
        public string? ConnectedProgId { get; private set; }
        public event EventHandler<OpcDaItemUpdate>? DataChanged;
        public event EventHandler<bool>? ConnectionStateChanged;

        public Task ConnectAsync(string progId, CancellationToken ct)
        {
            if (progId.StartsWith("Bad", StringComparison.Ordinal))
                throw new InvalidOperationException("Simulated ProgID failure");
            ConnectedProgId = progId;
            ConnectionStateChanged?.Invoke(this, true);
            return Task.CompletedTask;
        }
        public Task AddGroupAsync(string groupName, int updateRateMs, float deadband, string[] itemIds, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<OpcDaItemUpdate>> ReadAsync(string[] itemIds, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<OpcDaItemUpdate>>(itemIds.Select(id => new OpcDaItemUpdate(id, 44.5, 0x40, DateTimeOffset.UtcNow)).ToList());
        public Task WriteAsync(string itemId, object? value, CancellationToken ct) => Task.CompletedTask;
        public Task<bool> IsConnectedAsync(CancellationToken ct) => Task.FromResult(ConnectedProgId != null);
        public Task DisconnectAsync(CancellationToken ct) { ConnectedProgId = null; return Task.CompletedTask; }
        public void RaiseChange(string id, object? val, short q) => DataChanged?.Invoke(this, new OpcDaItemUpdate(id, val, q, DateTimeOffset.UtcNow));
    }
}
