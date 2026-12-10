# Maximus — Complete Software User Manual
## Part 8: In-Depth Protocol, Field-by-Field, INI & Diagnostics Reference

---

## 1. All 9 Industrial Protocols — Exact Endpoint & Tag Addressing Guide

| Protocol | `ServerConfiguration.Protocol` | Endpoint URL Syntax & Options | Tag `NodeId` Examples |
|---|---|---|---|
| **Siemens S7** | `S7` | `s7://192.168.1.10?rack=0&slot=2&timeoutMs=3000` (supports S7-300/400/1200/1500) | `DB90.DBD44` (Real/DWord), `DB90.DBW10` (Int), `DB90.DBX0.0` (Bool), `DB10.DBS20.32` (String), `M0.0`, `I0.1`, `Q0.2` |
| **OPC UA** | `Ua` | `opc.tcp://192.168.1.20:4840` (`UseSecurity=true` enforces `SignAndEncrypt` + cert validation; failover supported) | `ns=2;s=Machine1.Temperature`, `ns=3;i=1004` |
| **OPC DA (COM)** | `Da` | ProgID such as `OPCServer.WinCC.1` or `Kepware.KEPServerEX.V6` (Windows STA thread) | `Tag_Name`, `Channel1.Device1.Temp` |
| **Modbus TCP** | `ModbusTcp` | `modbustcp://192.168.1.50:502?unitId=1&wordOrder=cdab&timeoutMs=3000&maxGap=8` | `HR:3000`, `2@HR:3000` (unit 2), `IR:100`, `COIL:0`, `DI:5`, `HR:100.3` (bit 3), `?scale=0.1&unsigned=true` |
| **Modbus RTU / RTU-over-TCP** | `ModbusRtu` | Serial: `modbusrtu://COM3?baud=9600&parity=None&dataBits=8&stopBits=1`<br>RS-485 Ethernet Gateway: `rtutcp://192.168.1.50:502?wordOrder=cdab` | `1@HR:3000`, `32@HR:3018` (multi-drop meters on one RS-485 bus) |
| **EtherNet/IP** | `EtherNetIp` | `enip://192.168.1.30:44818?slot=0` | `Program:MainProgram.Temp_PV`, `Batch_Trigger` |
| **MQTT v3.1.1** | `Mqtt` | `mqtt://broker:1883` or `mqtts://broker:8883` (TLS + client cert + username/password) | `plant/line1/temp`, `sensors/+/humidity` |
| **BACnet/IP** | `Bacnet` | `bacnet://192.168.1.40:47808?deviceId=1001` | `AI:1`, `AV:5`, `BI:2`, `BV:3` |
| **Simulation** | `Simulation` | `sim://line1` (or global `Service:SimulationMode = true`) | `Sim.Sine1`, `Sim.Ramp1`, `Sim.Bool1` |

---

## 2. `TagWriteMapping` — Complete Field-by-Field Dictionary

| Field | Allowed Values / Default | Detailed Behavior |
|---|---|---|
| `Name` | Text | Friendly label shown in ConfigUI lists and validation output. |
| `SourceType` | `Tag` (default), `Constant`, `Now` | `Tag` reads from `TagKey`; `Constant` writes literal `ConstantValue`; `Now` writes current timestamp. |
| `TagKey` | `TagMaster.TagKey` | Required when `SourceType = Tag`. Ignored for `Constant` / `Now`. |
| `ConstantValue` | String literal | Literal value written when `SourceType = Constant` (e.g. `Pending`, `Line-1`, `0`). |
| `TimestampFormat` | e.g. `yyyy-MM-dd HH:mm:ss` | Optional format for `SourceType = Now` when targeting string columns; blank writes `DateTime`. |
| `TargetTable` | SQL table name | Destination table (`Batch_Data_Prod`, `Meter_001`, `Daily_Meter_Summary`, etc.). Auto-created by `TargetTableProvisioner`. |
| `TargetColumn` | SQL column name | Destination column name (validated against strict regex `^[A-Za-z_][A-Za-z0-9_]*$`). |
| `RowGroup` | Text (optional) | All enabled mappings sharing `(TargetTable, RowGroup)` write together as **one single SQL row**. |
| `Operation` | `Insert`, `Update`, `Upsert` | `Update`/`Upsert` locate rows using `KeyColumn` + `KeyTagKey` (comma-separated positional lists). |
| `Trigger` | `OnChange`, `OnInterval`, `OnTrigger`, `OnBatchEnd` | Controls *when* the RowGroup writes. |
| `TriggerTagKey` | Boolean/numeric tag | Required for `OnTrigger` / `OnBatchEnd`. |
| `TriggerEdgeMode` | `Rising`, `Falling`, `RisingAndFalling`, `AnyChange` | Edge detection mode for `OnTrigger` / `OnBatchEnd` / `OnChange`. |
| `IntervalMs` | Integer (default `60000`) | Fixed interval in ms for `OnInterval` when `IntervalTagKey` is blank. |
| `IntervalTagKey` / `IntervalTagUnit` | Tag + `Milliseconds` / `Seconds` / `Minutes` | Overrides `IntervalMs` from a live PLC/HMI tag. |
| `EnableTagKey` / `EnableTagValue` | Tag + optional number | Legacy single gate: logs only while `EnableTagKey == EnableTagValue` (or `true` when blank). |
| `ConditionsJson` / `ConditionLogic` | JSON array + `AND` / `OR` | Multi-condition gate supporting `==`, `!=`, `>`, `>=`, `<`, `<=`, `Between`, `In`, `NotIn` across all triggers. |
| `DwellMs` | Integer >= 0 | Condition/trigger must remain continuously true for `DwellMs` before writing. |
| `CooldownMs` | Integer >= 0 | Minimum wait (ms) after a successful write before this RowGroup can fire again. |
| `HeartbeatIntervalMs` | Integer >= 0 | `OnChange` only: forces a write if value stays unchanged longer than `HeartbeatIntervalMs`. |
| `SuppressStartupEdge` | `true` / `false` | `OnTrigger`/`OnBatchEnd`: ignores an already-high bit on the first reading after startup/reconnect. |
| `IdempotencyColumns` | Comma-separated column names | Prevents duplicate inserts if all listed columns match an existing row in `TargetTable`. |
| `Aggregate` | `Last`, `First`, `Min`, `Max`, `Avg`, `Count` | Aggregation over readings accumulated between writes (reset after each write). |
| `Scale` / `Offset` | `double` (`1.0` / `0.0`) | Linear scaling: `(Value * Scale) + Offset`. |
| `FormatString` | .NET format (`0.00`) | Formats numeric output when targeting string columns. |
| `GoodQualityOnly` | `true` / `false` | When `true`, `Bad`/`Uncertain` readings are excluded from writes. |

---

## 3. `Maximus.Worker` HTTP Endpoints Reference (`HealthPort`, default `8080`)

| Endpoint | Purpose | Who Uses It |
|---|---|---|
| `GET /health/live` | Process liveness check (`200 OK`) | Windows monitoring / load balancer |
| `GET /health/ready` | Checks pipeline queue + SQL DB readiness | Operations / monitoring |
| `GET /metrics` | Prometheus metrics (`ccs_readings_total`, queue depth, dropped count) | Prometheus / Grafana |
| `GET /live/snapshot` | Returns JSON: `haRole`, `nodeId`, `leaderNodeId`, `queueDepth`, `droppedReadings`, `devices[]`, `tags[]`, `triggerDiagnostics[]` | `Maximus.ConfigUI` Live Monitor & Dry-Run SQL Preview |

---

## 4. `ReportConfig.ini` Key Reference (`Maximus.Reporting.WinCC`)

| INI Section | Key | Default | Purpose |
|---|---|---|---|
| `[CCS]` | `ConnectionString`, `CommandTimeoutSeconds`, `MaxTrendRows` | — | SQL connection and query bounds for Batch Reports |
| `[Audit]` | `Enabled`, `ConnectionString`, `UtcOffsetMinutes` | `true` | Audit trail database source |
| `[Alarm]` | `Enabled`, `ConnectionString`, `DatabasePattern` | `true` | WinCC / CCS alarm database source |
| `[Report]` | `Machine`, `SiteName`, `SerialNumber`, `EquipmentId`, `ShowBatchSize`, `ShowLotNo`, `RequireSignOff`, `DraftWatermarkUntilApproved` | `CCS720-0101` | Cover page, `Machine Serial No` in repeating page header, and 21 CFR Part 11 sign-off rules |
| `[UI]` | `DefaultTab`, `ShowBatchTab`, `ShowAlarmTab`, `ShowAuditTab` | `Batches`, `true` | Controls which report tabs are visible in `CcsReportControl` |
| `[Security]` | `DesignerPassword`, `AllowReportDesign` | `true` | Protects `IniConfigEditorForm` and XtraReport Template Designer |
