using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Maximus.Reporting.Engine.Mobile
{
    public sealed class OfflineCacheEnvelope
    {
        public string EntityKey { get; set; } = string.Empty;
        public string DeviceId { get; set; } = string.Empty;
        public bool ReadOnly { get; set; } = true;
        public DateTimeOffset ExpiresAtUtc { get; set; }
        public string IvBase64 { get; set; } = string.Empty;
        public string CipherBase64 { get; set; } = string.Empty;
        public string HmacBase64 { get; set; } = string.Empty;
    }

    /// <summary>
    /// Provides RFC-6238 TOTP Multi-Factor Authentication and AES-256 + HMAC-SHA256 encrypted
    /// read-only offline cache envelopes for Mobile PWA clients (zero external NuGet dependencies).
    /// </summary>
    public static class MobileSecurityService
    {
        public static byte[] GenerateMfaSecret(int byteLength = 20)
        {
            var bytes = new byte[byteLength];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return bytes;
        }

        public static string ComputeTotpCode(byte[] secret, DateTimeOffset utcNow, int digits = 6, int periodSeconds = 30)
        {
            long timestep = utcNow.ToUnixTimeSeconds() / periodSeconds;
            var counterBytes = BitConverter.GetBytes(timestep);
            if (BitConverter.IsLittleEndian) Array.Reverse(counterBytes);

            using var hmac = new HMACSHA1(secret);
            var hash = hmac.ComputeHash(counterBytes);
            int offset = hash[hash.Length - 1] & 0x0F;
            int binary = ((hash[offset] & 0x7F) << 24)
                         | ((hash[offset + 1] & 0xFF) << 16)
                         | ((hash[offset + 2] & 0xFF) << 8)
                         | (hash[offset + 3] & 0xFF);

            int mod = (int)Math.Pow(10, digits);
            return (binary % mod).ToString(new string('0', digits));
        }

        public static bool ValidateTotpCode(byte[] secret, string code, DateTimeOffset utcNow, int allowedDriftSteps = 1)
        {
            if (secret == null || secret.Length == 0 || string.IsNullOrWhiteSpace(code))
                return false;

            var trimmed = code.Trim();
            for (int step = -allowedDriftSteps; step <= allowedDriftSteps; step++)
            {
                var candidate = ComputeTotpCode(secret, utcNow.AddSeconds(step * 30));
                if (FixedTimeEquals(candidate, trimmed))
                    return true;
            }
            return false;
        }

        public static OfflineCacheEnvelope EncryptReadOnlyOfflinePayload(
            string entityKey,
            string deviceId,
            byte[] plainBytes,
            byte[] deviceMasterKey32Bytes,
            TimeSpan ttl)
        {
            if (deviceMasterKey32Bytes == null || deviceMasterKey32Bytes.Length < 32)
                throw new ArgumentException("32-byte key required.", nameof(deviceMasterKey32Bytes));

            var encKey = DeriveSubKey(deviceMasterKey32Bytes, "ENC");
            var macKey = DeriveSubKey(deviceMasterKey32Bytes, "MAC");

            byte[] iv = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(iv);

            byte[] cipher;
            using (var aes = Aes.Create())
            {
                aes.Key = encKey;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using var ms = new MemoryStream();
                using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                    cs.Write(plainBytes, 0, plainBytes.Length);
                cipher = ms.ToArray();
            }

            var expires = DateTimeOffset.UtcNow.Add(ttl);
            var mac = ComputeEnvelopeMac(macKey, entityKey, deviceId, expires, iv, cipher);

            return new OfflineCacheEnvelope
            {
                EntityKey = entityKey,
                DeviceId = deviceId,
                ReadOnly = true,
                ExpiresAtUtc = expires,
                IvBase64 = Convert.ToBase64String(iv),
                CipherBase64 = Convert.ToBase64String(cipher),
                HmacBase64 = Convert.ToBase64String(mac)
            };
        }

        public static byte[] DecryptReadOnlyOfflinePayload(
            OfflineCacheEnvelope envelope,
            byte[] deviceMasterKey32Bytes,
            DateTimeOffset utcNow)
        {
            if (envelope == null) throw new ArgumentNullException(nameof(envelope));
            if (utcNow > envelope.ExpiresAtUtc)
                throw new InvalidOperationException("Offline cache envelope has expired.");

            var encKey = DeriveSubKey(deviceMasterKey32Bytes, "ENC");
            var macKey = DeriveSubKey(deviceMasterKey32Bytes, "MAC");

            var iv = Convert.FromBase64String(envelope.IvBase64);
            var cipher = Convert.FromBase64String(envelope.CipherBase64);
            var expectedMac = ComputeEnvelopeMac(macKey, envelope.EntityKey, envelope.DeviceId, envelope.ExpiresAtUtc, iv, cipher);

            if (!FixedTimeEquals(Convert.ToBase64String(expectedMac), envelope.HmacBase64))
                throw new CryptographicException("Offline cache integrity check failed (tampered envelope).");

            using var aes = Aes.Create();
            aes.Key = encKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var ms = new MemoryStream();
            using (var cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Write))
                cs.Write(cipher, 0, cipher.Length);
            return ms.ToArray();
        }

        private static byte[] DeriveSubKey(byte[] master, string purpose)
        {
            using var hmac = new HMACSHA256(master);
            return hmac.ComputeHash(Encoding.UTF8.GetBytes(purpose));
        }

        private static byte[] ComputeEnvelopeMac(
            byte[] macKey,
            string entityKey,
            string deviceId,
            DateTimeOffset expiresAtUtc,
            byte[] iv,
            byte[] cipher)
        {
            using var hmac = new HMACSHA256(macKey);
            var meta = Encoding.UTF8.GetBytes($"{entityKey}|{deviceId}|{expiresAtUtc.ToUnixTimeMilliseconds()}|");
            var input = new byte[meta.Length + iv.Length + cipher.Length];
            Buffer.BlockCopy(meta, 0, input, 0, meta.Length);
            Buffer.BlockCopy(iv, 0, input, meta.Length, iv.Length);
            Buffer.BlockCopy(cipher, 0, input, meta.Length + iv.Length, cipher.Length);
            return hmac.ComputeHash(input);
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
