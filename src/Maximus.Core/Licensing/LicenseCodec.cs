using System.Text;
using System.Text.Json;

namespace Maximus.Core.Licensing;

/// <summary>
/// Reads and writes the <c>.ccslic</c> token: <c>base64url(payloadJson) + "." + base64url(signature)</c>.
/// Verification always uses the token's own payload bytes (never a re-serialized copy), so a license
/// issued by any generator that produces the same JSON shape — including the Python reference tool —
/// validates here without a byte-for-byte canonicalization contract.
/// </summary>
public static class LicenseCodec
{
    private const string Iso = "yyyy-MM-ddTHH:mm:ssZ";

    /// <summary>Builds the exact JSON bytes to be signed (keys sorted, compact). Used by the signer.</summary>
    public static byte[] BuildPayloadBytes(License l)
    {
        // Hand-built compact JSON with alphabetically sorted keys, matching the reference tool.
        var sb = new StringBuilder();
        sb.Append('{');
        sb.Append("\"edition\":").Append(Str(l.Edition.ToString())).Append(',');
        sb.Append("\"expiresUtc\":").Append(l.ExpiresUtc is null ? "null" : Str(l.ExpiresUtc.Value.UtcDateTime.ToString(Iso))).Append(',');
        sb.Append("\"features\":").Append(Arr(l.Features)).Append(',');
        sb.Append("\"hostId\":").Append(Str(l.HostId ?? "")).Append(',');
        sb.Append("\"issuedTo\":").Append(Str(l.IssuedTo ?? "")).Append(',');
        sb.Append("\"issuedUtc\":").Append(Str(l.IssuedUtc.UtcDateTime.ToString(Iso))).Append(',');
        sb.Append("\"licenseId\":").Append(Str(l.LicenseId)).Append(',');
        sb.Append("\"machineName\":").Append(Str(l.MachineName)).Append(',');
        sb.Append("\"schema\":").Append(l.Schema);
        sb.Append('}');
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public static string Encode(byte[] payload, byte[] signature) =>
        B64Url(payload) + "." + B64Url(signature);

    /// <summary>Splits a token into its parts. Returns false on any structural problem.</summary>
    public static bool TryDecode(string token, out License license, out byte[] payloadBytes, out byte[] signature)
    {
        license = new License();
        payloadBytes = Array.Empty<byte>();
        signature = Array.Empty<byte>();
        if (string.IsNullOrWhiteSpace(token)) return false;
        var parts = token.Trim().Split('.');
        if (parts.Length != 2) return false;
        try
        {
            payloadBytes = FromB64Url(parts[0]);
            signature = FromB64Url(parts[1]);
            license = Parse(payloadBytes);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static License Parse(byte[] payloadBytes)
    {
        using var doc = JsonDocument.Parse(payloadBytes);
        var r = doc.RootElement;
        string S(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        DateTimeOffset D(string k) => DateTimeOffset.Parse(S(k)).ToUniversalTime();
        DateTimeOffset? DN(string k) =>
            r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String
                ? DateTimeOffset.Parse(v.GetString()!).ToUniversalTime() : (DateTimeOffset?)null;
        var features = new List<string>();
        if (r.TryGetProperty("features", out var fa) && fa.ValueKind == JsonValueKind.Array)
            foreach (var e in fa.EnumerateArray()) features.Add(e.GetString() ?? "");
        Enum.TryParse<LicenseEdition>(S("edition"), out var ed);
        return new License
        {
            LicenseId = S("licenseId"),
            MachineName = S("machineName"),
            HostId = S("hostId"),
            Edition = ed,
            IssuedUtc = D("issuedUtc"),
            ExpiresUtc = DN("expiresUtc"),
            IssuedTo = S("issuedTo"),
            Features = features,
            Schema = r.TryGetProperty("schema", out var sc) && sc.ValueKind == JsonValueKind.Number ? sc.GetInt32() : 1
        };
    }

    private static string Str(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    private static string Arr(IReadOnlyList<string> items) => "[" + string.Join(",", items.Select(Str)) + "]";

    private static string B64Url(byte[] b) =>
        Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromB64Url(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4) { case 2: s += "=="; break; case 3: s += "="; break; }
        return Convert.FromBase64String(s);
    }
}
