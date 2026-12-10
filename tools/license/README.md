# CCS License tooling

A secure, per-machine licensing scheme: RSA-2048 signed licenses bound to a machine's hardware ID,
with configurable duration (Trial / 1Year / Lifetime). The app verifies every license against an
embedded public key; the private key never leaves the issuer.

## Files
- `ccs_license_gen.py` — the generator/verifier CLI.
- `keys/ccs_license_private.pem` — **SECRET**. The issuer's signing key. Never commit or ship it.
- `keys/ccs_license_public.pem` — public key (also embedded in `src/Maximus.Licensing/PublicKey.cs`).
- `samples/*.lic` — example licenses (demo machine IDs; not valid on a real machine).

## One-time setup (issuer)
```bash
python ccs_license_gen.py --init-keys      # creates the key pair + src/Maximus.Licensing/PublicKey.cs
```
Commit `PublicKey.cs` and `keys/ccs_license_public.pem`. Keep `keys/ccs_license_private.pem` offline.

## Issuing a license
1. On the **target** machine, read its Machine ID (printed by the app — see the integration doc).
2. Issue:
```bash
python ccs_license_gen.py issue \
    --machine CCS720 --machine-id <ID-from-target> \
    --edition 1Year --issued-to "Granules India Ltd." \
    --out CCS720.lic
```
   Editions: `Trial` (30 days), `1Year` (365 days), `Lifetime` (no expiry).
3. Send `CCS720.lic` to the site; drop it at the app's `license/CCS720.lic`.

## Inspecting / verifying
```bash
python ccs_license_gen.py show CCS720.lic                       # display + signature check
python ccs_license_gen.py verify --machine-id <ID> CCS720.lic   # full check; exit 0 = valid, 2 = invalid
```

## Security properties
- **Tamper-proof:** any change to a field breaks the RSA signature → `Tampered`.
- **Machine-bound:** the license only validates on the machine whose ID it carries → `WrongMachine`.
- **Time-bound:** past `expiresUtc` → `Expired`.
- **Offline:** validation needs only the embedded public key; no server call.

The signed unit is the exact payload byte string (stored base64 as `payloadB64`); the C# validator
verifies those bytes directly, so there is no JSON-canonicalisation gap between issuer and app.
