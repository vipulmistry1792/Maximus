# CCS License Generator

Two equivalent tools that issue machine-bound, RSA-signed `.ccslic` licenses. See
`docs/11-Licensing-And-Notifications.md` for the full model.

- `MaximusLicenseGen/` — C# console (reuses `Maximus.Core/Licensing`). Build standalone:
  `dotnet run --project MaximusLicenseGen -- <command>`
- `license_tool.py` — Python reference (same format, no .NET needed).
- `keys/` — a **demo** RSA keypair. `public.pem` is embedded in the app.
- `samples/` — example licenses (CCS720 1-year, CCS320 trial, CCS1025 lifetime).

## ⚠ Security
`keys/private.pem` is a demo key committed only so the samples validate out of the box.
**Before production:** run `keygen`, store `private.pem` offline and secret, and paste the new
`public.pem` into `src/Maximus.Core/Licensing/LicenseServices.cs` (`LicensePublicKey.Pem`). Anyone
holding the private key can mint licenses.

## Quick start
```
# once: make a keypair (replaces the demo one)
dotnet run --project MaximusLicenseGen -- keygen keys

# on the target PC, get its host id (to host-lock)
dotnet run --project MaximusLicenseGen -- hostid

# issue a 1-year license for CCS720 bound to that host
dotnet run --project MaximusLicenseGen -- issue --machine CCS720 --edition OneYear \
    --host <hostid> --key keys/private.pem --out CCS720.ccslic

# install CCS720.ccslic on the machine PC and point Ccs:License:FilePath at it
```
