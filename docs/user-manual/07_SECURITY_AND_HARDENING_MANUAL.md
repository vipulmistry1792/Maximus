# Maximus — Complete Software User Manual
## Part 7: Enterprise Security, OT Hardening & 21 CFR Part 11 Guide

---

### 1. Authentication, Sessions & 21 CFR Part 11 Controls
- **Unique User Identity:** Shared accounts are prohibited; every user signs in with a unique username in `Maximus.ConfigUI`, `Maximus.Auth.Wpf`, or `Maximus.Auth.WinCC`.
- **Password Policy & Hashing:** Passwords are hashed using PBKDF2/Argon2id (never stored or returned in plaintext) with configurable minimum length, complexity, expiry days, and password history enforcement.
- **Brute-Force & Session Protection:** ConfigUI enforces per-IP rate limiting on login, account lockout after failed attempts, sliding idle session timeout, HTTP-only/SameSite cookies, and instant revocation via `SessionRevocationRegistry`.
- **Electronic Signatures & Audit Trail:** Batch report sign-offs (`SignOffForm`) require username, password, and signature meaning (`Checked By` / `Verified By`), linked to the record with UTC timestamps and protected audit trails.

### 2. RBAC & Backend Authorization
- **Deny-by-Default Roles (`CcsRoles`):** `SuperAdmin`, `SystemAdmin`, `SecurityAdmin`, `Engineer`, `Operator`, `Maintenance`, `Viewer`, `Auditor` (plus internal `SystemService`).
- **Backend Enforcement:** Every controller in `Maximus.ConfigUI` enforces `[Authorize(Policy = ...)]` and `[ValidateAntiForgeryToken]` on state-changing requests—security never relies solely on hiding UI buttons.

### 3. Industrial Write Authorization Gateway (`IIndustrialWriteAuthorizationService`)
Before any write reaches a PLC or OPC server (`WriteTagAsync`), the gateway checks:
1. Authenticated human or explicit `SystemService` identity
2. Role and device/tag write permissions (`PLC.Write`)
3. Target data type and engineering range limits
4. Simulation vs production device separation
5. Security audit logging of allowed and rejected writes

### 4. OT Protocol & Network Segmentation
- **Encrypted / Authenticated Protocols:**
  - **OPC UA:** Supports `SignAndEncrypt`, trusted certificate stores, chain/expiry validation (`ICertificateValidationService`), and failover endpoint certificate checks.
  - **MQTT:** Supports TLS certificate validation, client certificates, broker authentication, and message size limits.
- **Legacy Industrial Protocols (Important Limitation):**
  - **Modbus TCP/RTU, Siemens S7, BACnet/IP, EtherNet/IP, and OPC DA (DCOM)** do **not** provide native protocol encryption in standard field deployments. Isolate these devices behind an **OT VLAN / Industrial DMZ** with strict firewall allowlists (ports `102`, `502`, `44818`, `47808`, `4840`) and never expose PLC interfaces directly to the public internet.

### 5. Database, CSV, Secrets & Worker Hardening
- **SQL Injection Prevention:** All runtime values use parameterized EF Core / `DbCommand` parameters; dynamic table/column identifiers in `DynamicMappingSink`, `TargetTableProvisioner`, `ModbusFleetProvisioner`, and `EnergyAnalyticsService` are validated against strict regex allowlists (`^[A-Za-z_][A-Za-z0-9_]*$`).
- **CSV / Excel Export Safety:** `CsvTagLogger`, `EnergyAnalyticsService`, and WinCC/Desktop exports neutralize leading `=`, `+`, `-`, `@` characters against formula injection.
- **Secret Protection & Logging:** Production credentials should use Windows DPAPI / `ISecretProtectionService` or protected environment configuration rather than plaintext Git files; Serilog redacts connection strings, passwords, and tokens from logs.
- **Worker Endpoint Protection:** `/live/snapshot`, `/health/*`, and `/metrics` on `Maximus.Worker` should remain loopback/management-network restricted.
- **Licensing Integrity:** `Maximus.Licensing` verifies signed `.lic` files using Ed25519 asymmetric signatures.
