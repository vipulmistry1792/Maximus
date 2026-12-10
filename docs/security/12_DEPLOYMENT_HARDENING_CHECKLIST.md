# 12 — Deployment Hardening & Plant Network Checklist

## 1. Network Segmentation & Firewall Port Matrix (Purdue / IEC 62443)

| Traffic Flow | Default Port | Transport | Firewall / Segment Rule |
| :--- | :--- | :--- | :--- |
| Operator Browser -> `Maximus.ConfigUI` | `443` (HTTPS via IIS/Reverse Proxy) | TLS 1.2/1.3 | Allow only from Engineering/Admin Subnet (`Level 3`). Bind Kestrel `5000` locally behind reverse proxy (`EnforceHttps = true`). |
| `Maximus.Worker` Health & Prometheus | `Svc:HealthPort` (e.g., `5050`) | HTTP Loopback | **`RestrictHealthEndpointToLoopback = true`** keeps bound to `127.0.0.1` only. Do not expose to plant WAN. |
| `Maximus.Worker` / `ConfigUI` -> SQL Server | `1433` | TLS / TDS | Enforce SQL Server TLS (`Encrypt=True`; trust CA cert rather than `TrustServerCertificate=True` where PKI exists). |
| `Maximus.Worker` -> OPC UA Servers | `4840` | OPC UA TCP (`SignAndEncrypt`) | Allow `Worker -> PLC/UA` IP allowlist ONLY; keep `UseSecurity = true`. |
| `Maximus.Worker` -> Siemens S7 PLCs | `102` | Cleartext ISO-on-TCP | **Isolate to OT PLC VLAN (`Level 1/2`)**; restrict via L3/L4 ACL to exact PLC IP + Worker IP only. |
| `Maximus.Worker` -> Modbus TCP / EtherNet/IP / BACnet | `502` / `44818` / `47808` | Cleartext Industrial | **Isolate to dedicated OT VLANs**; configure `?readOnly=true` on monitoring-only endpoints. |
| `Maximus.Worker` -> MQTT Broker | `8883` (`mqtts://`) | TLS 1.2/1.3 | Require broker TLS + credentials (`dpapi:`/`env:`) + broker ACLs matching `?readTopics`/`?writeTopics`. |

## 2. Windows & SQL Server Hardening Steps
1. **Dedicated Least-Privilege Accounts**: Create distinct non-admin service accounts (e.g., `svc_ccs_worker`, `svc_ccs_ui`) — never run `Maximus.Worker` or `ConfigUI` as `LocalSystem` or domain admin unless DCOM/local hardware constraints strictly mandate it.
2. **DCOM Hardening (if OPC DA used)**: Enforce Windows DCOM Packet Integrity (`RequireIntegrityActivationAuthenticationLevel`), restrict OPC DA `ProgID` COM Launch & Activation ACLs strictly to the Worker service account, and disallow anonymous DCOM activation.
3. **Database Least Privilege**: Grant application accounts minimum required roles; separate backup operator privileges and store SQL backups on ACL-restricted encrypted shares.
4. **Initial ConfigUI Bootstrap**: Navigate to `/Account/Setup` immediately post-install to create the initial DPAPI-protected `SuperAdmin` account (or enable `dbo.Users` Part 11 integration), and configure a non-empty `[Security] DesignerPassword` hash in any WinCC Reporting `.ini` files if Report Designer access is needed.
5. **Production Sanity Gate**: Confirm `ASPNETCORE_ENVIRONMENT=Production`, `Ccs:Service:SimulationMode=false`, and `Ccs:Security:RequireAuthentication=true` prior to plant sign-off.
