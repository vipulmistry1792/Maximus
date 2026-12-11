#!/usr/bin/env python3
"""
CCS License tool — reference implementation of the .ccslic format (RSA-2048 / SHA-256).

This is a working, runnable generator/validator. The C# app (Maximus.Core/Licensing) and the C#
generator (Program.cs) use the *identical* format, so a license issued here validates in the app
and vice-versa. Keeping a scriptable copy also lets CI issue licenses without the .NET toolchain.

Format:  a .ccslic file is  base64url(payload_json) + "." + base64url(signature)
         signature = RSA-PKCS1v15-SHA256 over the exact payload_json bytes, made with the private
         key. The app embeds only the PUBLIC key, so licenses cannot be forged or edited without
         the private key (tamper-proof).

Commands:
  keygen  --out-dir keys/                          create private.pem + public.pem
  issue   --machine CCS720 --edition OneYear \
          --host <hostid> --key keys/private.pem --out CCS720.ccslic
  show    CCS720.ccslic
  verify  CCS720.ccslic --pub keys/public.pem [--machine CCS720] [--host <hostid>]

Editions: Trial (30 days), OneYear (365 days), Lifetime (no expiry).
"""
import argparse, base64, json, sys, uuid, os
from datetime import datetime, timezone, timedelta
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import rsa, padding
from cryptography.exceptions import InvalidSignature

EDITIONS = {"Trial": 30, "OneYear": 365, "Lifetime": None}


def b64u(b): return base64.urlsafe_b64encode(b).decode().rstrip("=")
def b64u_dec(s): return base64.urlsafe_b64decode(s + "=" * (-len(s) % 4))
def now(): return datetime.now(timezone.utc)


def keygen(args):
    os.makedirs(args.out_dir, exist_ok=True)
    key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
    priv = key.private_bytes(serialization.Encoding.PEM,
                             serialization.PrivateFormat.PKCS8,
                             serialization.NoEncryption())
    pub = key.public_key().public_bytes(serialization.Encoding.PEM,
                                         serialization.PublicFormat.SubjectPublicKeyInfo)
    open(os.path.join(args.out_dir, "private.pem"), "wb").write(priv)
    open(os.path.join(args.out_dir, "public.pem"), "wb").write(pub)
    print(f"Wrote {args.out_dir}/private.pem (KEEP SECRET) and public.pem (embed in the app).")


def canonical(payload: dict) -> bytes:
    # Stable byte representation so C# and Python sign/verify identical bytes.
    return json.dumps(payload, separators=(",", ":"), sort_keys=True).encode("utf-8")


def issue(args):
    days = EDITIONS[args.edition]
    issued = now()
    expires = None if days is None else issued + timedelta(days=days)
    payload = {
        "licenseId": str(uuid.uuid4()),
        "machineName": args.machine,
        "hostId": args.host or "",           # optional host lock; "" = any host
        "edition": args.edition,
        "issuedUtc": issued.strftime("%Y-%m-%dT%H:%M:%SZ"),
        "expiresUtc": None if expires is None else expires.strftime("%Y-%m-%dT%H:%M:%SZ"),
        "issuedTo": args.issued_to or "Granules India Ltd.",
        "features": args.features.split(",") if args.features else ["collect", "report"],
        "schema": 1,
    }
    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    key = serialization.load_pem_private_key(open(args.key, "rb").read(), password=None)
    body = canonical(payload)
    sig = key.sign(body, padding.PKCS1v15(), hashes.SHA256())
    token = b64u(body) + "." + b64u(sig)
    open(args.out, "w").write(token)
    print(f"Issued license for {args.machine} ({args.edition}) -> {args.out}")
    _print_details(payload)


def _decode(path):
    token = open(path).read().strip()
    body_b64, sig_b64 = token.split(".")
    payload = json.loads(b64u_dec(body_b64))
    return payload, b64u_dec(body_b64), b64u_dec(sig_b64)


def _status(payload):
    exp = payload["expiresUtc"]
    if exp is None:
        return "Valid (Lifetime)", None
    exp_dt = datetime.strptime(exp, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=timezone.utc)
    days = (exp_dt - now()).days
    return ("Expired" if days < 0 else "Valid"), days


def _print_details(payload):
    status, days = _status(payload)
    print("  ---------------------------------------------")
    print(f"  Machine Name : {payload['machineName']}")
    print(f"  Machine ID   : {payload['hostId'] or '(any host)'}")
    print(f"  Edition      : {payload['edition']}")
    print(f"  License Key  : {payload['licenseId']}")
    print(f"  Issue Date   : {payload['issuedUtc']}")
    print(f"  Expiry Date  : {payload['expiresUtc'] or 'Never (Lifetime)'}")
    print(f"  Status       : {status}" + (f"  ({days} days left)" if days is not None else ""))
    print(f"  Issued To    : {payload['issuedTo']}")
    print(f"  Features     : {', '.join(payload['features'])}")
    print("  ---------------------------------------------")


def show(args):
    payload, _, _ = _decode(args.file)
    _print_details(payload)


def verify(args):
    payload, body, sig = _decode(args.file)
    pub = serialization.load_pem_public_key(open(args.pub, "rb").read())
    try:
        pub.verify(sig, body, padding.PKCS1v15(), hashes.SHA256())
    except InvalidSignature:
        print("INVALID: signature does not verify — license is forged or tampered.")
        return 2
    status, days = _status(payload)
    problems = []
    if status == "Expired":
        problems.append("expired")
    if args.machine and args.machine != payload["machineName"]:
        problems.append(f"machine mismatch (license is for {payload['machineName']})")
    if args.host and payload["hostId"] and args.host != payload["hostId"]:
        problems.append("host mismatch (license bound to a different host)")
    _print_details(payload)
    if problems:
        print("RESULT: NOT VALID —", "; ".join(problems))
        return 1
    print("RESULT: VALID — signature OK, machine OK, not expired.")
    return 0


def main():
    p = argparse.ArgumentParser(description="CCS license tool (.ccslic, RSA-2048/SHA-256)")
    sub = p.add_subparsers(required=True)
    k = sub.add_parser("keygen"); k.add_argument("--out-dir", default="keys"); k.set_defaults(f=keygen)
    i = sub.add_parser("issue")
    i.add_argument("--machine", required=True); i.add_argument("--edition", choices=EDITIONS, default="OneYear")
    i.add_argument("--host", default=""); i.add_argument("--key", required=True); i.add_argument("--out", required=True)
    i.add_argument("--issued-to", default=""); i.add_argument("--features", default=""); i.set_defaults(f=issue)
    s = sub.add_parser("show"); s.add_argument("file"); s.set_defaults(f=show)
    v = sub.add_parser("verify"); v.add_argument("file"); v.add_argument("--pub", required=True)
    v.add_argument("--machine", default=""); v.add_argument("--host", default=""); v.set_defaults(f=verify)
    args = p.parse_args()
    rc = args.f(args)
    sys.exit(rc or 0)


if __name__ == "__main__":
    main()
