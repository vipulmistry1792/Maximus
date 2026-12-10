# 11 — X.509 Certificates, Cryptographic Licensing & Secret Lifecycle

## 1. X.509 Certificate Validation (`CertificateValidationService`)
Implemented in `src\Maximus.Infrastructure\Security\CertificateValidationService.cs`:
- Checks `NotBefore` and `NotAfter` UTC bounds cleanly.
- Computes early expiration warning flag (`IsExpiringSoon`) against configurable `CertificateExpiryWarningDays` (default 30 days).
- Evaluates `SslPolicyErrors` and `X509ChainStatus` when `RequireChainValidation = true` (default for OPC UA & MQTT TLS).
- Matches `ExpectedHost` against Subject Alternative Name (`DnsFromAlternativeName`) or Common Name (`DnsName`), supporting single-label wildcards (`*.domain.tld`).
- Used consistently by both `MqttProvider` (TLS `RemoteCertificateValidationCallback`) and OPC UA configuration.

## 2. Offline Cryptographic Licensing (`Maximus.Licensing`)
`src\Maximus.Licensing\LicenseValidator.cs` validates signed JSON license payloads offline:
- Parses `payloadB64` (authoritative base64 bytes — avoids JSON formatting tampering) and RSA-SHA256 `signature` using the embedded `PublicKey.Pem` (`RSASignaturePadding.Pkcs1`), verified independently against machine binding (`MachineId`) and expiry timestamps.
- Missing/invalid signatures classify cleanly as `LicenseStatus.Tampered` or `LicenseStatus.Malformed` without allowing execution bypass when `LicensingOptions.Enforce = true`.

## 3. Secret Protection & Key Rotation Runbook (`SecretProtectionService`)
To protect connection strings or MQTT credentials prior to deployment without modifying application code:
1. Prefer Windows service/user environment variables (`env:CCS_DB_CONN`) scoped strictly to the service account or machine.
2. When secrets must reside inside `appsettings.json` or `.ini` files, encrypt via `SecretProtectionService.Protect(secret)` on the target Windows server (`DataProtectionScope.LocalMachine`, entropy `"Maximus.DataService::Secrets::v1"`) producing `dpapi:<base64>`.
3. Protect `%ProgramData%\Velox\CCS\configui_admins.dpapi.json` with Windows NTFS ACLs granting `Full Control` only to `SYSTEM`, `Administrators`, and the dedicated ConfigUI service account.
4. Note: `dpapi:` blobs are bound to the encryption host's Windows machine key. Re-encrypt secrets on new/cloned VMs during disaster recovery or backup restore.
