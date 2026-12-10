using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Maximus.Application.Pipeline;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Metrics;
using Maximus.Infrastructure.Opc;
using Maximus.Infrastructure.Opc.Bacnet;
using Maximus.Infrastructure.Opc.EtherNetIp;
using Maximus.Infrastructure.Opc.Modbus;
using Maximus.Infrastructure.Opc.Mqtt;
using Maximus.Infrastructure.Resilience;
using Maximus.Infrastructure.Queue;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using Xunit.Abstractions;

namespace Maximus.ProtocolTests;

public sealed class DeviceCommunicationBenchmarkTests
{
    private readonly ITestOutputHelper _out;

    public DeviceCommunicationBenchmarkTests(ITestOutputHelper output) => _out = output;

    private sealed class BenchmarkMetrics : IMetrics
    {
        public long TotalReadings;
        public long TotalPersisted;
        public int PeakQueueDepth;
        public void IncReadings(long n) => Interlocked.Add(ref TotalReadings, n);
        public void IncPersisted(long n) => Interlocked.Add(ref TotalPersisted, n);
        public void IncStoreForward(long n) { }
        public void IncDeadLetter(long n) { }
        public void RecordQueueDepth(int depth)
        {
            int cur;
            do
            {
                cur = PeakQueueDepth;
                if (depth <= cur) break;
            } while (Interlocked.CompareExchange(ref PeakQueueDepth, depth, cur) != cur);
        }
        public void RecordBatchLatency(double ms) { }
        public void SetDeviceStatus(string deviceId, DeviceStatus status) { }
    }

    private sealed class CountingSink : ITagDataSink
    {
        public string Name => "BenchmarkCountingSink";
        public long RowsWritten;
        public long BatchCount;
        public Task WriteBatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
        {
            Interlocked.Add(ref RowsWritten, batch.Count);
            Interlocked.Increment(ref BatchCount);
            return Task.CompletedTask;
        }
    }

    private static TcpListener StartModbusTcpSimServer(ushort[] regs, CancellationToken ct)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start(64);
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(ct); } catch { break; }
                _ = Task.Run(async () =>
                {
                    using (client)
                    using (var s = client.GetStream())
                    {
                        while (!ct.IsCancellationRequested)
                        {
                            var mbap = new byte[7];
                            try { await s.ReadExactlyAsync(mbap, ct); } catch { break; }
                            ushort tx = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(0, 2));
                            ushort len = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(4, 2));
                            byte unit = mbap[6];
                            var pdu = new byte[len - 1];
                            try { await s.ReadExactlyAsync(pdu, ct); } catch { break; }

                            byte fc = pdu[0];
                            byte[] respPdu;
                            if (fc == ModbusCodec.FcReadHoldingRegisters && pdu.Length >= 5)
                            {
                                ushort start = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(1, 2));
                                ushort cnt = BinaryPrimitives.ReadUInt16BigEndian(pdu.AsSpan(3, 2));
                                respPdu = new byte[2 + cnt * 2];
                                respPdu[0] = fc;
                                respPdu[1] = (byte)(cnt * 2);
                                for (int i = 0; i < cnt; i++)
                                {
                                    ushort v = (start + i) < regs.Length ? regs[start + i] : (ushort)i;
                                    BinaryPrimitives.WriteUInt16BigEndian(respPdu.AsSpan(2 + i * 2, 2), v);
                                }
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
                            try { await s.WriteAsync(outBuf, ct); } catch { break; }
                        }
                    }
                }, ct);
            }
        }, ct);
        return listener;
    }

    private static TcpListener StartModbusRtuOverTcpSimServer(ushort val, CancellationToken ct)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(ct); } catch { break; }
                _ = Task.Run(async () =>
                {
                    using (client)
                    using (var s = client.GetStream())
                    {
                        while (!ct.IsCancellationRequested)
                        {
                            var req = new byte[8];
                            try { await s.ReadExactlyAsync(req, ct); } catch { break; }
                            ushort cnt = BinaryPrimitives.ReadUInt16BigEndian(req.AsSpan(4, 2));
                            var resp = new byte[5 + cnt * 2];
                            resp[0] = req[0];
                            resp[1] = ModbusCodec.FcReadHoldingRegisters;
                            resp[2] = (byte)(cnt * 2);
                            for (int i = 0; i < cnt; i++)
                                BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(3 + i * 2, 2), (ushort)(val + i));
                            ushort crc = ModbusCodec.ComputeCrc16(resp.AsSpan(0, resp.Length - 2));
                            BinaryPrimitives.WriteUInt16LittleEndian(resp.AsSpan(resp.Length - 2, 2), crc);
                            try { await s.WriteAsync(resp, ct); } catch { break; }
                        }
                    }
                }, ct);
            }
        }, ct);
        return listener;
    }

    private static TcpListener StartEtherNetIpSimServer(CancellationToken ct)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(ct); } catch { break; }
                _ = Task.Run(async () =>
                {
                    using (client)
                    using (var s = client.GetStream())
                    {
                        while (!ct.IsCancellationRequested)
                        {
                            var hdr = new byte[24];
                            try { await s.ReadExactlyAsync(hdr, ct); } catch { break; }
                            ushort cmd = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(0, 2));
                            ushort len = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(2, 2));
                            var data = len > 0 ? new byte[len] : Array.Empty<byte>();
                            if (len > 0) await s.ReadExactlyAsync(data, ct);

                            if (cmd == CipCodec.CmdRegisterSession)
                            {
                                await s.WriteAsync(CipCodec.BuildEncapPacket(CipCodec.CmdRegisterSession, 0x22334455, data), ct);
                            }
                            else if (cmd == CipCodec.CmdSendRrData)
                            {
                                var r = new byte[10];
                                r[0] = CipCodec.SvcReadTag | 0x80;
                                BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(4, 2), CipCodec.TypeReal);
                                BinaryPrimitives.WriteSingleLittleEndian(r.AsSpan(6, 4), 77.5f);
                                await s.WriteAsync(CipCodec.BuildSendRrDataPacket(0x22334455, r, null), ct);
                            }
                        }
                    }
                }, ct);
            }
        }, ct);
        return listener;
    }

    private static TcpListener StartMqttSimBroker(string topic, CancellationToken ct)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(ct); } catch { break; }
                _ = Task.Run(async () =>
                {
                    using (client)
                    using (var s = client.GetStream())
                    {
                        while (!ct.IsCancellationRequested)
                        {
                            byte pktType, flags;
                            byte[] body;
                            try { (pktType, flags, body) = await MqttPacketCodec.ReadPacketAsync(s, ct); } catch { break; }
                            if (pktType == MqttPacketCodec.TypeConnect)
                            {
                                await s.WriteAsync(new byte[] { 0x20, 0x02, 0x00, 0x00 }, ct);
                            }
                            else if (pktType == MqttPacketCodec.TypeSubscribe)
                            {
                                ushort pid = BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(0, 2));
                                await s.WriteAsync(new byte[] { 0x90, 0x03, (byte)(pid >> 8), (byte)pid, 0x00 }, ct);
                                for (int i = 0; i < 10; i++)
                                {
                                    var payload = Encoding.UTF8.GetBytes((20.0 + i * 0.5).ToString("F1"));
                                    await s.WriteAsync(MqttPacketCodec.BuildPublish(topic, payload), ct);
                                }
                            }
                            else if (pktType == MqttPacketCodec.TypePingReq)
                            {
                                await s.WriteAsync(new byte[] { 0xD0, 0x00 }, ct);
                            }
                        }
                    }
                }, ct);
            }
        }, ct);
        return listener;
    }

    private static UdpClient StartBacnetSimServer(CancellationToken ct)
    {
        var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                UdpReceiveResult req;
                try { req = await udp.ReceiveAsync(ct); } catch { break; }
                if (req.Buffer.Length < 10) continue;
                byte invokeId = req.Buffer[8];
                byte svc = req.Buffer[9];

                using var ms = new MemoryStream();
                ms.Write(new byte[] { BacnetCodec.BvlcType, BacnetCodec.BvlcOriginalUnicast, 0, 0, 0x01, 0x00 });
                ms.Write(new byte[] { BacnetCodec.PduComplexAck, invokeId, svc });
                ms.WriteByte(0x3E);
                ms.WriteByte(0x44);
                var f = new byte[4];
                BinaryPrimitives.WriteSingleBigEndian(f, 24.5f);
                ms.Write(f);
                ms.WriteByte(0x3F);
                var resp = ms.ToArray();
                BinaryPrimitives.WriteUInt16BigEndian(resp.AsSpan(2, 2), (ushort)resp.Length);
                try { await udp.SendAsync(resp, req.RemoteEndPoint, ct); } catch { break; }
            }
        }, ct);
        return udp;
    }

    private static async Task DrainQueueLoop(IBackgroundTaskQueue queue, CountingSink sink, CancellationToken ct)
    {
        var batch = new List<TagReading>(500);
        try
        {
            await foreach (var r in queue.DequeueAllAsync(ct))
            {
                batch.Add(r);
                if (batch.Count >= 500)
                {
                    await sink.WriteBatchAsync(batch.ToArray(), ct);
                    batch.Clear();
                }
            }
        }
        catch (OperationCanceledException) { }
        if (batch.Count > 0)
            await sink.WriteBatchAsync(batch.ToArray(), CancellationToken.None);
    }

    [Fact]
    public async Task Benchmark_01_Simultaneous_6_Protocols_RealTransports()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var metrics = new BenchmarkMetrics();
        var queue = new BackgroundTaskQueue(100_000);
        var sink = new CountingSink();
        var deadband = new DeadbandFilter();
        var factory = new OpcProviderFactory(NullLoggerFactory.Instance, globalSimulation: false);
        await using var mgr = new OpcConnectionManager(factory, queue, metrics, deadband, NullLogger<OpcConnectionManager>.Instance);

        var listeners = new List<TcpListener>();
        var udps = new List<UdpClient>();
        var opts = new CcsOptions { Pipeline = new PipelineOptions { QueueCapacity = 100_000, BatchSize = 500 } };

        try
        {
            // 2 devices x 6 protocols = 12 simultaneous multi-protocol endpoints
            ushort[] regs = Enumerable.Range(100, 30).Select(x => (ushort)x).ToArray();
            for (int d = 1; d <= 2; d++)
            {
                // 1. Simulation (20 tags)
                opts.OpcServers.Add(new OpcServerOptions
                {
                    ServerId = $"SIM_{d}", Protocol = OpcProtocol.Simulation, PollIntervalMs = 200,
                    Devices = { new DeviceOptions
                    {
                        DeviceId = $"SIM_DEV_{d}", Machine = $"M_SIM_{d}",
                        Tags = Enumerable.Range(1, 20).Select(i => new TagOptions
                        {
                            TagName = $"SimTag_{i}", NodeId = $"Ramp:min=0,max=1000,step=1",
                            Mode = AcquisitionMode.Polling, DataType = TagDataType.Double, SamplingIntervalMs = 200
                        }).ToList()
                    }}
                });

                // 2. Modbus TCP (20 contiguous tags -> 1 TCP frame/poll)
                var mtcp = StartModbusTcpSimServer(regs, cts.Token);
                listeners.Add(mtcp);
                int mtcpPort = ((IPEndPoint)mtcp.LocalEndpoint).Port;
                opts.OpcServers.Add(new OpcServerOptions
                {
                    ServerId = $"MTCP_{d}", Protocol = OpcProtocol.ModbusTcp,
                    EndpointUrl = $"modbustcp://127.0.0.1:{mtcpPort}?unitId=1", PollIntervalMs = 200,
                    Devices = { new DeviceOptions
                    {
                        DeviceId = $"MTCP_DEV_{d}", Machine = $"M_MTCP_{d}",
                        Tags = Enumerable.Range(0, 20).Select(i => new TagOptions
                        {
                            TagName = $"HrTag_{i}", NodeId = $"HR:{i}",
                            Mode = AcquisitionMode.Polling, DataType = TagDataType.Int, SamplingIntervalMs = 200
                        }).ToList()
                    }}
                });

                // 3. Modbus RTU over TCP (10 tags)
                var mrtu = StartModbusRtuOverTcpSimServer(500, cts.Token);
                listeners.Add(mrtu);
                int mrtuPort = ((IPEndPoint)mrtu.LocalEndpoint).Port;
                opts.OpcServers.Add(new OpcServerOptions
                {
                    ServerId = $"MRTU_{d}", Protocol = OpcProtocol.ModbusRtu,
                    EndpointUrl = $"modbusrtu://tcp://127.0.0.1:{mrtuPort}?unitId=1", PollIntervalMs = 200,
                    Devices = { new DeviceOptions
                    {
                        DeviceId = $"MRTU_DEV_{d}", Machine = $"M_MRTU_{d}",
                        Tags = Enumerable.Range(0, 10).Select(i => new TagOptions
                        {
                            TagName = $"RtuTag_{i}", NodeId = $"HR:{i}",
                            Mode = AcquisitionMode.Polling, DataType = TagDataType.Int, SamplingIntervalMs = 200
                        }).ToList()
                    }}
                });

                // 4. EtherNet/IP (1 tag/cycle with noBatch for simple single response)
                var eip = StartEtherNetIpSimServer(cts.Token);
                listeners.Add(eip);
                int eipPort = ((IPEndPoint)eip.LocalEndpoint).Port;
                opts.OpcServers.Add(new OpcServerOptions
                {
                    ServerId = $"EIP_{d}", Protocol = OpcProtocol.EtherNetIp,
                    EndpointUrl = $"eip://127.0.0.1:{eipPort}?direct=true&noBatch=true", PollIntervalMs = 200,
                    Devices = { new DeviceOptions
                    {
                        DeviceId = $"EIP_DEV_{d}", Machine = $"M_EIP_{d}",
                        Tags = { new TagOptions
                        {
                            TagName = "BoilerTemp", NodeId = "Program:Main.BoilerTemp",
                            Mode = AcquisitionMode.Polling, DataType = TagDataType.Float, SamplingIntervalMs = 200
                        }}
                    }}
                });

                // 5. MQTT v3.1.1 (Subscription push)
                string mqTopic = $"plant/bench/d{d}";
                var mq = StartMqttSimBroker(mqTopic, cts.Token);
                listeners.Add(mq);
                int mqPort = ((IPEndPoint)mq.LocalEndpoint).Port;
                opts.OpcServers.Add(new OpcServerOptions
                {
                    ServerId = $"MQTT_{d}", Protocol = OpcProtocol.Mqtt,
                    EndpointUrl = $"mqtt://127.0.0.1:{mqPort}",
                    Devices = { new DeviceOptions
                    {
                        DeviceId = $"MQTT_DEV_{d}", Machine = $"M_MQ_{d}",
                        Tags = { new TagOptions
                        {
                            TagName = "Telemetry", NodeId = mqTopic,
                            Mode = AcquisitionMode.Subscription, DataType = TagDataType.Double
                        }}
                    }}
                });

                // 6. BACnet/IP UDP (1 tag with noRpm)
                var bac = StartBacnetSimServer(cts.Token);
                udps.Add(bac);
                int bacPort = ((IPEndPoint)bac.Client.LocalEndPoint!).Port;
                opts.OpcServers.Add(new OpcServerOptions
                {
                    ServerId = $"BAC_{d}", Protocol = OpcProtocol.Bacnet,
                    EndpointUrl = $"bacnet://127.0.0.1:{bacPort}?noRpm=true", PollIntervalMs = 200,
                    Devices = { new DeviceOptions
                    {
                        DeviceId = $"BAC_DEV_{d}", Machine = $"M_BAC_{d}",
                        Tags = { new TagOptions
                        {
                            TagName = "ZoneTemp", NodeId = "AI:1",
                            Mode = AcquisitionMode.Polling, DataType = TagDataType.Float, SamplingIntervalMs = 200
                        }}
                    }}
                });
            }

            var swConnect = Stopwatch.StartNew();
            await mgr.StartAsync(opts, cts.Token);
            swConnect.Stop();

            var drainCts = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
            var drainTask = DrainQueueLoop(queue, sink, drainCts.Token);

            var swRun = Stopwatch.StartNew();
            await Task.Delay(1500, cts.Token);
            swRun.Stop();

            mgr.DeviceStatuses.Count.Should().Be(12);
            mgr.DeviceStatuses.Values.Should().OnlyContain(s => s == DeviceStatus.Online);
            mgr.DroppedReadings.Should().Be(0);

            await mgr.DisposeAsync();
            for (int w = 0; w < 200 && queue.Count > 0; w++) await Task.Delay(10, cts.Token);
            drainCts.Cancel();
            await drainTask;

            double throughput = metrics.TotalReadings / swRun.Elapsed.TotalSeconds;
            _out.WriteLine($"[BENCHMARK 01 - 6 SIMULTANEOUS PROTOCOLS]");
            _out.WriteLine($"  Protocols Active Simultaneously : 6 (Simulation, ModbusTcp, ModbusRtu, EtherNetIp, Mqtt, Bacnet)");
            _out.WriteLine($"  Simultaneous Devices Connected  : {mgr.DeviceStatuses.Count} / 12 Online");
            _out.WriteLine($"  Configured Tags                 : {opts.OpcServers.Sum(s => s.Devices.Sum(d => d.Tags.Count))}");
            _out.WriteLine($"  Connect + StartAll Time         : {swConnect.ElapsedMilliseconds} ms");
            _out.WriteLine($"  Ingested Readings (1.5s window) : {metrics.TotalReadings:N0} ({throughput:N0} readings/sec)");
            _out.WriteLine($"  Sink Rows Flushed               : {sink.RowsWritten:N0} (Drops: {mgr.DroppedReadings})");

            metrics.TotalReadings.Should().BeGreaterThan(200);
        }
        finally
        {
            cts.Cancel();
            foreach (var l in listeners) try { l.Stop(); } catch { }
            foreach (var u in udps) try { u.Dispose(); } catch { }
        }
    }

    [Fact]
    public async Task Benchmark_02_Device_Scaling_150_Concurrent_Devices()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var metrics = new BenchmarkMetrics();
        var queue = new BackgroundTaskQueue(100_000);
        var sink = new CountingSink();
        var deadband = new DeadbandFilter();
        var factory = new OpcProviderFactory(NullLoggerFactory.Instance, globalSimulation: false);
        await using var mgr = new OpcConnectionManager(factory, queue, metrics, deadband, NullLogger<OpcConnectionManager>.Instance);

        var listeners = new List<TcpListener>();
        var opts = new CcsOptions { Pipeline = new PipelineOptions { QueueCapacity = 100_000, BatchSize = 500 } };
        ushort[] regs = Enumerable.Range(1, 20).Select(i => (ushort)i).ToArray();

        try
        {
            // 50 real TCP ModbusTcp devices + 100 Simulation devices = 150 concurrent connected devices (3,000 tags)
            for (int i = 1; i <= 50; i++)
            {
                var l = StartModbusTcpSimServer(regs, cts.Token);
                listeners.Add(l);
                int port = ((IPEndPoint)l.LocalEndpoint).Port;
                opts.OpcServers.Add(new OpcServerOptions
                {
                    ServerId = $"MOD_SCALE_{i:D3}",
                    Protocol = OpcProtocol.ModbusTcp,
                    EndpointUrl = $"modbustcp://127.0.0.1:{port}?unitId=1",
                    PollIntervalMs = 250,
                    Devices = { new DeviceOptions
                    {
                        DeviceId = $"PLC_MOD_{i:D3}", Machine = $"M_MOD_{i:D3}",
                        Tags = Enumerable.Range(0, 20).Select(t => new TagOptions
                        {
                            TagName = $"Tag_{t}", NodeId = $"HR:{t}",
                            Mode = AcquisitionMode.Polling, DataType = TagDataType.Int, SamplingIntervalMs = 250
                        }).ToList()
                    }}
                });
            }

            for (int i = 1; i <= 100; i++)
            {
                opts.OpcServers.Add(new OpcServerOptions
                {
                    ServerId = $"SIM_SCALE_{i:D3}",
                    Protocol = OpcProtocol.Simulation,
                    PollIntervalMs = 250,
                    Devices = { new DeviceOptions
                    {
                        DeviceId = $"PLC_SIM_{i:D3}", Machine = $"M_SIM_{i:D3}",
                        Tags = Enumerable.Range(0, 20).Select(t => new TagOptions
                        {
                            TagName = $"Sim_{t}", NodeId = "Ramp:min=0,max=500,step=1",
                            Mode = AcquisitionMode.Polling, DataType = TagDataType.Double, SamplingIntervalMs = 250
                        }).ToList()
                    }}
                });
            }

            long memBefore = GC.GetTotalMemory(true);
            var swConnect = Stopwatch.StartNew();
            await mgr.StartAsync(opts, cts.Token);
            swConnect.Stop();

            var drainCts = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
            var drainTask = DrainQueueLoop(queue, sink, drainCts.Token);

            var swRun = Stopwatch.StartNew();
            await Task.Delay(2000, cts.Token);
            swRun.Stop();
            long memAfter = GC.GetTotalMemory(false);

            mgr.DeviceStatuses.Count.Should().Be(150);
            mgr.DeviceStatuses.Values.Should().OnlyContain(s => s == DeviceStatus.Online);
            mgr.DroppedReadings.Should().Be(0);

            await mgr.DisposeAsync();
            for (int w = 0; w < 200 && queue.Count > 0; w++) await Task.Delay(10, cts.Token);
            drainCts.Cancel();
            await drainTask;

            double throughput = metrics.TotalReadings / swRun.Elapsed.TotalSeconds;
            double memDeltaMb = (memAfter - memBefore) / (1024.0 * 1024.0);
            _out.WriteLine($"[BENCHMARK 02 - 150 CONCURRENT CONNECTED DEVICES]");
            _out.WriteLine($"  Total Connected Devices : {mgr.DeviceStatuses.Count} (50 real TCP Modbus + 100 Simulation)");
            _out.WriteLine($"  Total Active Tags       : {opts.OpcServers.Sum(s => s.Devices.Sum(d => d.Tags.Count)):N0}");
            _out.WriteLine($"  Sequential Connect Time : {swConnect.ElapsedMilliseconds} ms ({swConnect.ElapsedMilliseconds / 150.0:F2} ms/device)");
            _out.WriteLine($"  Sustained Throughput    : {metrics.TotalReadings:N0} readings / {swRun.Elapsed.TotalSeconds:F2}s = {throughput:N0} readings/sec");
            _out.WriteLine($"  Peak Queue Depth        : {metrics.PeakQueueDepth} / 100,000");
            _out.WriteLine($"  Managed Heap Delta      : {memDeltaMb:F2} MB");
            _out.WriteLine($"  Dropped Readings        : {mgr.DroppedReadings}");

            metrics.TotalReadings.Should().BeGreaterThan(5000);
        }
        finally
        {
            cts.Cancel();
            foreach (var l in listeners) try { l.Stop(); } catch { }
        }
    }

    [Fact]
    public async Task Benchmark_03_Tag_Scaling_25000_Tags_And_BatchDispatcher()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var metrics = new BenchmarkMetrics();
        var pipeOpts = new PipelineOptions { QueueCapacity = 100_000, BatchSize = 500, BatchFlushIntervalMs = 500, WriterParallelism = 2 };
        var queue = new BackgroundTaskQueue(pipeOpts.QueueCapacity);
        var sink = new CountingSink();
        var resFactory = new ResiliencePolicyFactory(pipeOpts, NullLogger<ResiliencePolicyFactory>.Instance);
        var dispatcher = new BatchDispatcher(new[] { sink }, metrics, resFactory.Executor, NullLogger<BatchDispatcher>.Instance, pipeOpts, storeForward: null);

        var deadband = new DeadbandFilter();
        var factory = new OpcProviderFactory(NullLoggerFactory.Instance, globalSimulation: false);
        await using var mgr = new OpcConnectionManager(factory, queue, metrics, deadband, NullLogger<OpcConnectionManager>.Instance);

        // 50 concurrent devices x 500 tags/device = 25,000 configured tags!
        const int DeviceCount = 50;
        const int TagsPerDevice = 500;
        var opts = new CcsOptions { Pipeline = pipeOpts };
        for (int d = 1; d <= DeviceCount; d++)
        {
            opts.OpcServers.Add(new OpcServerOptions
            {
                ServerId = $"TAG_SCALE_{d:D2}",
                Protocol = OpcProtocol.Simulation,
                PollIntervalMs = 200,
                Devices = { new DeviceOptions
                {
                    DeviceId = $"PLC_TS_{d:D2}", Machine = $"M_{d:D2}",
                    Tags = Enumerable.Range(1, TagsPerDevice).Select(t => new TagOptions
                    {
                        TagName = $"T_{t:D4}",
                        NodeId = "Ramp:min=0,max=10000,step=1",
                        Mode = AcquisitionMode.Polling,
                        DataType = TagDataType.Double,
                        SamplingIntervalMs = 200
                    }).ToList()
                }}
            });
        }

        long memBefore = GC.GetTotalMemory(true);
        var swStart = Stopwatch.StartNew();
        await mgr.StartAsync(opts, cts.Token);
        swStart.Stop();

        var drainCts = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
        var workers = Enumerable.Range(0, pipeOpts.WriterParallelism).Select(_ => Task.Run(async () =>
        {
            var batch = new List<TagReading>(pipeOpts.BatchSize);
            try
            {
                await foreach (var item in queue.DequeueAllAsync(drainCts.Token))
                {
                    batch.Add(item);
                    if (batch.Count >= pipeOpts.BatchSize)
                    {
                        await dispatcher.DispatchAsync(batch.ToArray(), drainCts.Token);
                        batch.Clear();
                    }
                }
            }
            catch (OperationCanceledException) { }
            if (batch.Count > 0)
                await dispatcher.DispatchAsync(batch.ToArray(), CancellationToken.None);
        }, CancellationToken.None)).ToArray();

        var swRun = Stopwatch.StartNew();
        await Task.Delay(2500, cts.Token);
        swRun.Stop();
        long memAfter = GC.GetTotalMemory(false);

        await mgr.DisposeAsync();
        await Task.Delay(150, cts.Token);
        for (int w = 0; w < 200 && queue.Count > 0; w++) await Task.Delay(10, cts.Token);
        drainCts.Cancel();
        await Task.WhenAll(workers);

        double ingestRate = metrics.TotalReadings / swRun.Elapsed.TotalSeconds;
        double dispatchRate = sink.RowsWritten / swRun.Elapsed.TotalSeconds;
        double memDeltaMb = (memAfter - memBefore) / (1024.0 * 1024.0);

        _out.WriteLine($"[BENCHMARK 03 - 25,000 CONFIGURED TAGS PIPELINE THROUGHPUT]");
        _out.WriteLine($"  Devices Connected   : {DeviceCount} | Tags Configured : {DeviceCount * TagsPerDevice:N0}");
        _out.WriteLine($"  StartAll Connect    : {swStart.ElapsedMilliseconds} ms");
        _out.WriteLine($"  Total Ingested      : {metrics.TotalReadings:N0} readings in {swRun.Elapsed.TotalSeconds:F2}s = {ingestRate:N0} tags/sec");
        _out.WriteLine($"  Dispatched via 2x500: {sink.RowsWritten:N0} rows across {sink.BatchCount:N0} batches ({dispatchRate:N0} rows/sec)");
        _out.WriteLine($"  Peak Queue Depth    : {metrics.PeakQueueDepth:N0} / {pipeOpts.QueueCapacity:N0}");
        _out.WriteLine($"  Managed Heap Delta  : {memDeltaMb:F2} MB");
        _out.WriteLine($"  Dropped Readings    : {mgr.DroppedReadings}");

        mgr.DeviceStatuses.Count.Should().Be(DeviceCount);
        mgr.DroppedReadings.Should().Be(0);
        metrics.TotalReadings.Should().BeGreaterThan(25_000);
        sink.RowsWritten.Should().Be(metrics.TotalReadings);
    }
}
