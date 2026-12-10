# 15 — Device Communication & Multi-Protocol Benchmark Report

## 1. Benchmark Host & Test Environment
- **Host Hardware (Observed):** Intel Core Ultra 5 225U, **2 logical CPUs**, **8 GB RAM**, Windows (.NET 8.0.34 Release build)
- **Benchmark Harness:** [DeviceCommunicationBenchmarkTests.cs](file:///E:/Maximus/tests/Maximus.ProtocolTests/DeviceCommunicationBenchmarkTests.cs)
- **Scope Note:** Measurements exercise live `OpcConnectionManager`, `OpcProviderFactory`, `DeadbandFilter`, `BackgroundTaskQueue`, `BatchDispatcher`, and real loopback TCP/UDP protocol servers/sockets (`ModbusTcp`, `ModbusRtu`-over-TCP, `EtherNetIp`, `Mqtt`, `Bacnet`) alongside `Simulation` using an in-memory counting sink (isolating protocol, threading, queueing, and batching throughput independently of downstream SQL Server disk IOPS). Live Siemens S7 (`S7`), OPC UA (`Ua`), and DCOM (`Da`) hardware endpoints were verified via factory construction (`ProtocolIntegrationTests`) rather than live PLC hardware in this run.

---

## 2. Measured Live Benchmark Results

| Benchmark Scenario | Simultaneous Protocols | Concurrent Devices | Configured Tags | Connect / Start Time | Measured Throughput | Heap Delta | Drops |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **01 — Multi-Protocol Concurrency** | **6 simultaneous** (`Simulation`, `ModbusTcp`, `ModbusRtu`, `EtherNetIp`, `Mqtt`, `Bacnet`) | **12 / 12** Online | **106** | **73 ms** | **568 readings/sec** (852 readings flushed in 1.5s) | — | **0** |
| **02 — Device Connection Scaling** | `ModbusTcp` + `Simulation` | **150 / 150** Online (50 TCP sockets + 100 Sim) | **3,000** | **113 ms** (0.75 ms/dev) | **11,992 readings/sec** (24,000 in 2.00s) | **4.16 MB** | **0** |
| **03 — Tag Scaling & Pipeline Dispatch** | `Simulation` + `BatchDispatcher` (2x500) | **50 / 50** Online | **25,000** | **255 ms** | **117,191 tags/sec** (293,000 rows / 587 batches in 2.50s) | **26.16 MB** | **0** |

---

## 3. Architectural Scaling Limits & Protocol Batching Mechanics

| Layer / Component | Configured Default / Limit | Scaling Characteristics |
| :--- | :--- | :--- |
| **Simultaneous Protocols** | All **9** `OpcProtocol` drivers supported in `OpcProviderFactory` (`Simulation`, `Da`, `Ua`, `S7`, `ModbusTcp`, `ModbusRtu`, `EtherNetIp`, `Mqtt`, `Bacnet`) | Each configured `OpcServerOptions` runs an independent driver instance, isolated polling loop (`PollLoopAsync`) or push subscription, and reconnection state machine inside `OpcConnectionManager`. No global protocol lock blocks one protocol when another stalls or reconnects. |
| **Startup Connection Ordering** | Sequential `foreach` inside `OpcConnectionManager.StartAsync` | Devices connect sequentially at service startup (`~0.75 ms/dev` locally). With unreachable PLCs (3s–5s TCP timeout each), 50 offline PLCs would delay startup sequentially before entering independent exponential backoff reconnects (`ReconnectLoopAsync`, capped at `60s`). |
| **Protocol Wire Batching** | • **Modbus:** Coalesced contiguous register/coil blocks (`maxGap` default `8`, max `64`)<br>• **EtherNet/IP:** CIP `MultipleServicePacket` (`0x0A`, default `20`, max `64` tags/packet)<br>• **BACnet/IP:** `ReadPropertyMultiple` (`0x0E`, default `12`, max `40` props/packet)<br>• **Polling providers:** 1 shared timer per `SamplingIntervalMs` | Reduces 100 contiguous Modbus registers or 40 BACnet properties down to 1 network packet per poll cycle instead of 100 separate round trips. *Exception:* `SimulationOpcProvider.SubscribeAsync` creates one `Timer` per tag; use `AcquisitionMode.Polling` for high Simulation tag counts. |
| **Bounded Pipeline Queue** | `PipelineOptions.QueueCapacity = 100,000`, `BatchSize = 500`, `BatchFlushIntervalMs = 2000`, `WriterParallelism = 2` | `BackgroundTaskQueue` uses lock-free `Channel<TagReading>` (`SingleWriter = false`, `SingleReader = false`). If SQL Server falls behind and fills 100,000 queued items, `OpcConnectionManager.OnValue` increments `DroppedReadings` (or spills to SQLite `StoreForwardStore` after `BatchDispatcher` failures when `StoreAndForward = true`). |
| **Existing Seed Configurations** | Checked in `db/` scripts | Seed SQL templates currently define ~361 tags (Blender WinCC), ~787 tags (`CCS320`), ~1,006 tags (`CCS720`), and ~1,121 tags (`CCS1025`). |

---

## 4. Production Bottleneck Found & Fixed During Benchmark
- **Root Cause Found:** `MonitoredTagResolver.Resolve` (`src\Maximus.Application\Resolvers\MonitoredTagResolver.cs`) contained a synchronous `Console.WriteLine($"TAG={tag.TagName} NODE={tag.NodeId} MODE={tag.Mode}");` per configured tag. Under 25,000 tags, startup stalled for **>26 seconds** before completing initialization.
- **Fix Applied:** Removed the hot-path `Console.WriteLine`. Startup for 25,000 tags dropped to **255 ms**.
- **Production SQL Bottleneck Guidance:** While in-memory acquisition and batching sustained **117,191 tags/sec** on 2 CPU cores, real end-to-end sustained throughput depends on SQL Server write speed (`TagHistory` / `DynamicMappingSink` / `CommonRecipeService` indexes & disk IOPS). Increase `Pipeline:WriterParallelism` cautiously (note `QueueWriterHostedService` warns `WriterParallelism = 1` gives strict per-batch-trigger determinism) and use deadband filtering + reasonable `PollIntervalMs` (`>= 500–1000 ms`) for PLC CPU health.
