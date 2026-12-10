# 14 — Security Standards Mapping & Residual Risk Register

## 1. Standards Mapping Summary

| Standard / Framework | Control Area | Implemented Solution Evidence | Implementation Status |
| :--- | :--- | :--- | :--- |
| **IEC 62443-3-3** | SR 1.1 / SR 1.2 Authentication & Identification | `ConfigUiAuthService`, `AuthenticationService`, `RbacAuthorizationService`, `SecurityPrincipal` | Implemented (ConfigUI + Auth DB) |
| **IEC 62443-3-3** | SR 1.7 Strength of Password-Based Auth | `PasswordHasher` (PBKDF2-HMAC-SHA256 100k iter), plaintext backdoor disabled (`AllowPlaintextLegacyPasswords=false`), `PasswordPolicyValidator` | Implemented |
| **IEC 62443-3-3** | SR 2.1 Authorization Enforcement | `RbacAuthorizationService` (8 roles + 21 permissions + device boundary), `IndustrialWriteAuthorizationService` | Implemented |
| **IEC 62443-3-3** | SR 2.8 Auditable Events | `SecurityAuditService` (Serilog + hash-chained SQL `AuditHistory`), `Maximus.Auth` audit + WinCC `CL_TRAILDATA` | Implemented |
| **IEC 62443-3-3** | SR 3.1 Communication Integrity & Conduits | `OpcUaProvider` (anti-downgrade + `CertificateValidationService`), `MqttProvider` (TLS + ACLs) | Implemented for UA/MQTT; **Network segmentation required for S7/Modbus/EIP/BACnet** |
| **IEC 62443-3-3** | SR 7.1 DoS Protection | `MqttPacketCodec` `maxPacketBytes`, ConfigUI rate limiting, `IndustrialWriteAuthorizationService` write burst limiter | Implemented |
| **OWASP ASVS (Web)** | V2/V4/V5/V12 Auth, Access, CSRF, Upload, Headers | `AccountController`, `SessionRevocationRegistry`, controller `[Authorize]` + `[ValidateAntiForgeryToken]`, `DesktopSettingsService` traversal guard, security headers | Implemented |
| **FDA 21 CFR Part 11** | §11.10 / §11.200 / §11.300 Closed System Controls | Unique IDs, aging, lockout, throttling, transparent CAPICOM->PBKDF2 upgrade, 4-eyes sign-off tags, timestamped audit trails | Technical controls implemented; **formal IQ/OQ/PQ validation & procedural SOPs required per customer site** |

## 2. Residual Risk Register (Transparent Engineering Disclosure)

| Risk ID | Area | Residual Exposure & Honest Limitation | Recommended Mitigation |
| :--- | :--- | :--- | :--- |
| **R-01** | Legacy Cleartext Industrial Protocols | **Siemens S7 (Port 102), Classic Modbus TCP/RTU (Port 502), EtherNet/IP (Port 44818), and BACnet/IP Annex J (UDP 47808)** do NOT possess native encryption or peer authentication in this driver implementation (Modbus/TLS, CIP Security, and BACnet/SC are not implemented). | Mandatory OT network micro-segmentation (Purdue L1/L2 VLAN + stateful OT firewall ACLs), IPsec/VPN tunnels over untrusted links, and `?readOnly=true` where writeback is unused. |
| **R-02** | Legacy WinCC Hash Interop (`CAPICOM_SHA1`) | `Maximus.Auth.WinCC.ini` supports legacy `HashAlgorithm = CAPICOM_SHA1` so existing WinCC stations do not break before migration. Legacy MD2/SHA-1 hashes lack cryptographic salt. | Configure `HashAlgorithm = PBKDF2` after all WinCC stations deploy updated controls; run interactive logins to auto-upgrade legacy rows cleanly. |
| **R-03** | MFA / TOTP Absent | Native Time-based One-Time Password (MFA/TOTP) enrollment UI is not built into `ConfigUI` or `Maximus.Auth.Wpf`. | Compensate via VPN MFA, Windows AD smartcard/MFA logon at operator/engineering jump hosts, and dual-operator PLC write approval (`RequireDualSignOffTags`). |
| **R-04** | ConfigUI HTTPS Offload (`EnforceHttps=false` default) | `CcsSecurityOptions.EnforceHttps` defaults `false` to preserve out-of-box localhost HTTP startup; unencrypted HTTP on a remote LAN would expose auth cookies/CSRF headers. | Terminate TLS 1.2/1.3 via IIS / reverse proxy (or Kestrel certificate) and set `Ccs:Security:EnforceHttps = true` before remote admin access. |
| **R-05** | DevExpress `22.2.3` Build Mismatch on Dev Host | `Maximus.Reporting.Desktop` and `Maximus.Reporting.WinCC` target DevExpress `22.2.3`, while local NuGet resolves `25.1.3`, causing `DXPaperKind` (`CS0266`) compile errors on this host. | Build/publish `Maximus.Reporting.Desktop` and `Maximus.Reporting.WinCC` on the DevExpress `22.2.3`-licensed build agent (or update `PaperKind` casts intentionally during a DevExpress 25.1 migration). |
| **R-06** | Windows DPAPI LocalMachine Scope | `dpapi:` secrets (`configui_admins.dpapi.json`, encrypted config strings) are tied to the encrypting Windows machine key and cannot simply be file-copied to another host without re-protecting. | Store CI/CD / deployment secrets via `env:` or run `SecretProtectionService.Protect(...)` during target-machine provisioning; secure `%ProgramData%\Velox\CCS` NTFS ACLs. |
