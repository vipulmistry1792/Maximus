# 05 · `Maximus.Infrastructure.Opc` Developer Guide (Industrial Protocol Drivers)

- **Path:** `src\Maximus.Infrastructure.Opc\Maximus.Infrastructure.Opc.csproj`
- **Target Framework:** `net8.0-windows`
- **Dependencies:** `Maximus.Application`, `Maximus.Infrastructure`
- **External Packages:** `OPCFoundation.NetStandard.Opc.Ua.Client`, `Sharp7`, `S7netplus`, `TitaniumAS.Opc.Client.NetCore` *(Modbus TCP/RTU, EtherNet/IP, MQTT, and BACnet/IP are 100% pure managed C# with zero extra NuGet dependencies).*

---

## Architecture

`OpcConnectionManager` owns one `IOpcProvider` instance per enabled `ServerConfiguration`, constructed cleanly via `OpcProviderFactory.Create(OpcServerDescriptor)`:

```
OpcServerDescriptor (Protocol + EndpointUrl + Auth + Timings)
   └─> OpcProviderFactory
         ├─ OpcProtocol.Simulation  -> SimulationOpcProvider
         ├─ OpcProtocol.Da          -> OpcDaProvider (Native COM via OpcDaComClient)
         ├─ OpcProtocol.Ua          -> OpcUaProvider (OPC Foundation .NET Standard)
         ├─ OpcProtocol.S7          -> S7Provider (Sharp7 ISO-on-TCP + H-CPU failover)
         ├─ OpcProtocol.ModbusTcp   -> ModbusProvider (ModbusTcpTransport)
         ├─ OpcProtocol.ModbusRtu   -> ModbusProvider (ModbusRtuTransport COM / TCP gateway)
         ├─ OpcProtocol.EtherNetIp  -> EtherNetIpProvider (CIP TCP 44818)
         ├─ OpcProtocol.Mqtt        -> MqttProvider (MQTT v3.1.1 TCP / TLS)
         └─ OpcProtocol.Bacnet      -> BacnetProvider (ASHRAE 135 BACnet/IP UDP 47808)
```

---

## Shared Base Classes (`Providers\`)

- **`OpcProviderBase.cs`:** Implements `IOpcProvider` event plumbing (`Emit`, `SetStatus` deduplicating unchanged state transitions).
- **`EndpointParser.cs`:** Parses scheme/host/port/query parameters, comma-separated failover lists (`host1:port,host2:port`), `?backupHost=...&backupPort=...`, and scalar payload coercion.
- **`PollingOpcProviderBase.cs`:** Used by polling drivers (`ModbusProvider`, `EtherNetIpProvider`, `BacnetProvider`). Provides:
  - Non-reentrant `_readCycleRunning` timer groups per `SamplingIntervalMs`
  - Automatic exponential-backoff reconnect (`1s..30s`) when `IsTransportHealthy == false`
  - Failure-threshold transitions (`Online` -> `Degraded` -> `Faulted`)

---

## Protocol Drivers Reference

### 1. Siemens S7 (`S7\S7Provider.cs`, `S7\S7Address.cs`)
- Pure-managed Sharp7 ISO-on-TCP (`port 102`).
- Endpoint: `s7://192.168.0.10?rack=0&slot=1&backupHost=192.168.0.20&backupRack=0&backupSlot=2`.
- Supports `DBn.DBXx.y`, `DBn.DBBx[.maxLen]` (S7 STRING 2-byte header + ASCII), `DBn.DBWx`, `DBn.DBDx`, and `M`/`I`/`Q` operands.
- Single `_ioLock` serializes non-thread-safe `S7Client` calls. Automatic primary <-> standby CPU failover on connect/read errors.

### 2. OPC UA (`Ua\OpcUaProvider.cs`) & Browsing (`Browsing\OpcBrowseService.cs`)
- Supports comma-separated or `?backupHost=` failover endpoints (`ParseEndpoints`).
- `KeepAlive` callback recovers `Degraded -> Online` on healthy keepalives and transitions to `Faulted` after 3 consecutive bad keepalives.
- Replaces prior server `Subscription` on `SubscribeAsync` so edits do not leak server subscriptions.

### 3. OPC DA Classic (`Da\OpcDaProvider.cs`, `Da\OpcDaComClient.cs`)
- Uses native Windows COM interfaces (`IOPCServer`, `IOPCItemMgt`, `IOPCSyncIO`) directly on a dedicated STA thread (avoids needing optional `OPCDAAuto.dll`).
- Supports multi-ProgID failover (`ProgID1,ProgID2`), ItemID->`MonitoredTag` metadata resolution, and consistent `Good`/`Uncertain`/`Bad` quality mapping (`0xC0`/`0x40`).

### 4. Modbus TCP & Modbus RTU (`Modbus\`)
- **`ModbusAddress.cs`:** Supports `HR:100`, `40001`, `IR:10`, `C:0`, `DI:5`, bit-of-register `HR:100.3`, unit override `2@HR:100`, swaps (`ABCD`/`CDAB`/`BADC`/`DCBA`), `?unsigned=true`, `?scale=0.1&offset=5`.
- **`ModbusCodec.cs`:** FC01–FC04 reads, FC05/FC06/FC15/FC16 writes, echo verification (`ValidateWriteEcho`), CRC-16 (`0xA001`), and `DecodeFromBlockPayload`.
- **`ModbusTransport.cs`:** `ModbusTcpTransport` (TCP KeepAlive, failover list, retries) and `ModbusRtuTransport` (Windows COM `Win32SerialConnection` with `t3.5` inter-frame guard + RTU-over-TCP gateway with `DrainTcpRxBuffer` on framing noise).
- **`ModbusProvider.cs`:** Coalesces nearby tags per `(UnitId, Area)` (`maxGap=8`, up to `125` regs / `2000` coils) with automatic sparse-hole blacklisting + single-tag fallback.

### 5. EtherNet/IP / CIP (`EtherNetIp\`)
- **`CipCodec.cs` & `EtherNetIpProvider.cs`:**
  - TCP `44818` encapsulation (`RegisterSession`, `SendRRData`, `UnregisterSession`, `ListIdentity`).
  - Batches reads via **CIP `MultipleServicePacket` (`0x0A`)** (~420-byte chunks) and automatically downgrades on `0x08` (*Service Not Supported*, e.g. Micro800) or `0x11` (*Reply Too Large*).
  - Supports multi-hop CIP routes (`?path=1,0,2,192.168.2.10,1,0`), direct mode (`?direct=true`), bit-of-integer syntax (`StatusWord.3` -> `ReadModifyWrite` `0x4E`), and `CIP:class/inst/attr` explicit calls.

### 6. MQTT v3.1.1 (`Mqtt\`)
- **`MqttPacketCodec.cs` & `MqttProvider.cs`:**
  - Supports TCP `1883` and TLS `8883` (`mqtts://` / `UseSecurity=true`, optional `?allowUntrustedCert=true`), Last Will & Testament (`?lwtTopic=...&lwtPayload=...`), and CleanSession.
  - Background auto-reconnect across multi-broker lists with exponential backoff + automatic `SUBSCRIBE` replay.
  - Wildcard (`+`/`#`) matching, JSON path extraction (`topic#$.metrics.temp`), optional structured JSON write (`?jsonWrite=true`), QoS 1 `PUBACK` awaiting, and composite `${DeviceId}::${TagName}` isolation.

### 7. BACnet/IP (`Bacnet\`)
- **`BacnetCodec.cs` & `BacnetProvider.cs`:**
  - ASHRAE 135 Annex J UDP (`47808`). Supports `ReadPropertyMultiple` (`0x0E`) batching with automatic fallback to `ReadProperty` (`0x0C`) on Reject/Abort.
  - Supports `AI`/`AO`/`AV`/`BI`/`BO`/`BV`/`MI`/`MO`/`MV`, array index (`AV:1:87[8]`), command priority (`AO:2:PresentValue@8`), NPDU DNET/DADR routing (`?dnet=10&dadr=5`), BBMD foreign device registration (`?bbmd=true&ttl=120`), and strict `InvokeId` filtering.

---

## How to Add a New Protocol Properly

1. Add the enum value to `OpcProtocol` in `src\Maximus.Core\Enums\Enums.cs`.
2. Add protocol suffix stripping (e.g. `_MYPROTO`) to `MultiMachineRecipeOptions.Canonicalize` in `src\Maximus.Configuration\MachineRecipeOptions.cs`.
3. Implement `<MyProto>Provider : PollingOpcProviderBase` (or `OpcProviderBase` if event/push-driven) under `src\Maximus.Infrastructure.Opc\<MyProto>\`.
   - **Rule (C# 12 CS9202):** Never keep `Span<T>` / `ReadOnlySpan<T>` locals across an `await` inside `async` methods; extract packet building/parsing into sync codec methods.
   - **Rule (Fault isolation):** Catch per-tag/per-chunk non-cancellation exceptions inside `ReadAsync` and return `Quality.Bad` so healthy sibling tags continue logging.
4. Register the new `case` in `OpcProviderFactory.cs`.
5. Add UI hints in `Maximus.ConfigUI\Views\Servers\Edit.cshtml` and `Tags\Edit.cshtml`. (`ServersController.Protocols` updates automatically from `Enum.GetNames<OpcProtocol>()`).
6. Add wire-level loopback tests in `tests\Maximus.ProtocolTests\ProtocolIntegrationTests.cs`.
