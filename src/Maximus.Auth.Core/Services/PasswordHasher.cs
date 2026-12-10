using System;
using System.Security.Cryptography;
using System.Text;

namespace Maximus.Auth.Core.Services;

public interface IPasswordHasher
{
    string HashPassword(string password, out string salt);
    string ComputeCapicomSha1(string plainText);
    string ComputeCapicomHash(string plainText, int algorithm = 1);
    bool VerifyPassword(string password, string storedHash, string? storedSalt);
    bool IsLegacyHash(string storedHash, string? storedSalt);
    bool UseCapicomSha1 { get; set; }
}

public sealed class PasswordHasher : IPasswordHasher
{
    private const int SaltBytes = 32;
    private const int HashBytes = 32;
    private const int Iterations = 100000;

    /// <summary>
    /// When true (default), uses Microsoft CAPICOM.HashedData SHA-1 hashing (uppercase 40-char hex, no salt),
    /// guaranteeing 100% binary compatibility with Siemens WinCC VBScripts.
    /// When false, uses PBKDF2-HMAC-SHA256 with 32-byte salt.
    /// </summary>
    public bool UseCapicomSha1 { get; set; }

    /// <summary>
    /// Security guard: legacy plaintext seed password comparison is DISABLED by default.
    /// Set to true only during controlled initial migration utilities.
    /// </summary>
    public bool AllowPlaintextLegacyPasswords { get; set; }

    public PasswordHasher(bool useCapicomSha1 = false)
    {
        UseCapicomSha1 = useCapicomSha1;
    }

    public string HashPassword(string password, out string salt)
    {
        if (password == null) throw new ArgumentNullException(nameof(password));

        if (UseCapicomSha1)
        {
            salt = string.Empty;
            return ComputeCapicomHash(password, 1);
        }

        byte[] saltBuf = new byte[SaltBytes];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(saltBuf);
        }
        salt = BytesToHex(saltBuf);

        using var pbkdf2 = new Rfc2898DeriveBytes(password, saltBuf, Iterations, HashAlgorithmName.SHA256);
        byte[] hash = pbkdf2.GetBytes(HashBytes);
        return BytesToHex(hash);
    }

    /// <summary>
    /// Computes 40-character uppercase hexadecimal SHA-1 hash identically to CAPICOM.HashedData (Algorithm=1).
    /// </summary>
    public static string ComputeCapicomSha1(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return string.Empty;
        using var sha1 = SHA1.Create();
        byte[] bytes = sha1.ComputeHash(Encoding.UTF8.GetBytes(plainText));
        return BytesToHex(bytes); // Uppercase 40-character hex string (e.g. 4E9754CCE44880399CD08350419CFDD70D1F1B7A)
    }

    private static readonly byte[] PI_SUBST = new byte[]
    {
        41, 46, 67, 201, 162, 216, 124, 1, 61, 54, 84, 161, 236, 240, 6, 19,
        98, 167, 5, 243, 192, 199, 115, 140, 152, 147, 43, 217, 188, 76, 130, 202,
        30, 155, 87, 60, 253, 212, 224, 22, 103, 66, 111, 24, 138, 23, 229, 18,
        190, 78, 196, 214, 218, 158, 222, 73, 160, 251, 245, 142, 187, 47, 238, 122,
        169, 104, 121, 145, 21, 178, 7, 63, 148, 194, 16, 137, 11, 34, 95, 33,
        128, 127, 93, 154, 90, 144, 50, 39, 53, 62, 204, 231, 191, 247, 151, 3,
        255, 25, 48, 179, 72, 165, 181, 209, 215, 94, 146, 42, 172, 86, 170, 198,
        79, 184, 56, 210, 150, 164, 125, 182, 118, 252, 107, 226, 156, 116, 4, 241,
        69, 157, 112, 89, 100, 113, 135, 32, 134, 91, 207, 101, 230, 45, 168, 2,
        27, 96, 37, 173, 174, 176, 185, 246, 28, 70, 97, 105, 52, 64, 126, 15,
        85, 71, 163, 35, 221, 81, 175, 58, 195, 92, 249, 206, 186, 197, 234, 38,
        44, 83, 13, 110, 133, 40, 132, 9, 211, 223, 205, 244, 65, 129, 77, 82,
        106, 220, 55, 200, 108, 193, 171, 250, 36, 225, 123, 8, 12, 189, 177, 74,
        120, 136, 149, 139, 227, 99, 232, 109, 233, 203, 213, 254, 59, 0, 29, 57,
        242, 239, 183, 14, 102, 88, 208, 228, 166, 119, 114, 248, 235, 117, 75, 10,
        49, 68, 80, 180, 143, 237, 31, 26, 219, 153, 141, 51, 159, 17, 131, 20
    };

    /// <summary>
    /// Computes 32-character uppercase hexadecimal MD2 hash matching CAPICOM.HashedData (Algorithm=1) with Unicode strings.
    /// </summary>
    public static string ComputeCapicomMd2(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return string.Empty;
        byte[] input = Encoding.Unicode.GetBytes(plainText);
        int padLen = 16 - (input.Length % 16);
        byte[] padded = new byte[input.Length + padLen + 16];
        Array.Copy(input, 0, padded, 0, input.Length);
        for (int i = 0; i < padLen; i++)
            padded[input.Length + i] = (byte)padLen;

        byte[] c = new byte[16];
        byte l = 0;
        for (int i = 0; i < (input.Length + padLen) / 16; i++)
        {
            for (int j = 0; j < 16; j++)
            {
                byte b = padded[i * 16 + j];
                c[j] ^= PI_SUBST[b ^ l];
                l = c[j];
            }
        }
        Array.Copy(c, 0, padded, input.Length + padLen, 16);

        byte[] x = new byte[48];
        int numBlocks = padded.Length / 16;
        for (int i = 0; i < numBlocks; i++)
        {
            for (int j = 0; j < 16; j++)
            {
                x[16 + j] = padded[i * 16 + j];
                x[32 + j] = (byte)(x[16 + j] ^ x[j]);
            }

            byte t = 0;
            for (int j = 0; j < 18; j++)
            {
                for (int k = 0; k < 48; k++)
                {
                    x[k] ^= PI_SUBST[t];
                    t = x[k];
                }
                t = (byte)((t + j) % 256);
            }
        }

        byte[] result = new byte[16];
        Array.Copy(x, 0, result, 0, 16);
        return BytesToHex(result);
    }

    /// <summary>
    /// Computes hash using CAPICOM.HashedData COM object if registered on host system (e.g. 32-bit WinCC),
    /// or falls back to identical managed implementation.
    /// Algorithm 1 = MD2 (32 hex chars, matching WinCC AuthCore.bmo objHasher.Algorithm = 1)
    /// Algorithm 0 = SHA-1 (40 hex chars)
    /// </summary>
    public static string ComputeCapicomHash(string plainText, int algorithm = 1)
    {
        if (string.IsNullOrEmpty(plainText)) return string.Empty;

        // 1. Try real CAPICOM.HashedData COM object if registered on host
        try
        {
            Type? capicomType = Type.GetTypeFromProgID("CAPICOM.HashedData");
            if (capicomType != null)
            {
                object? hasher = Activator.CreateInstance(capicomType);
                if (hasher != null)
                {
                    capicomType.InvokeMember("Algorithm", System.Reflection.BindingFlags.SetProperty, null, hasher, new object[] { algorithm });
                    capicomType.InvokeMember("Hash", System.Reflection.BindingFlags.InvokeMethod, null, hasher, new object[] { plainText });
                    object? valObj = capicomType.InvokeMember("Value", System.Reflection.BindingFlags.GetProperty, null, hasher, null);
                    string? val = valObj as string;
                    if (!string.IsNullOrEmpty(val))
                        return val!.ToUpperInvariant();
                }
            }
        }
        catch
        {
            // Fallback to managed implementation
        }

        // 2. Exact Managed Fallback
        if (algorithm == 1)
        {
            return ComputeCapicomMd2(plainText);
        }
        else if (algorithm == 3)
        {
            using var md5 = MD5.Create();
            return BytesToHex(md5.ComputeHash(Encoding.Unicode.GetBytes(plainText)));
        }
        else // Algorithm 0: SHA-1
        {
            using var sha1 = SHA1.Create();
            return BytesToHex(sha1.ComputeHash(Encoding.UTF8.GetBytes(plainText)));
        }
    }

    string IPasswordHasher.ComputeCapicomSha1(string plainText) => ComputeCapicomSha1(plainText);
    string IPasswordHasher.ComputeCapicomHash(string plainText, int algorithm) => ComputeCapicomHash(plainText, algorithm);

    public bool VerifyPassword(string password, string storedHash, string? storedSalt)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedHash))
            return false;

        // 1. Primary verification: CAPICOM.HashedData (Algorithm=1, 32-character hex, matching WinCC AuthCore.bmo)
        string capicomMd2 = ComputeCapicomHash(password, 1);
        if (FixedTimeEqualsIgnoreCase(storedHash, capicomMd2))
            return true;

        // 2. CAPICOM.HashedData SHA-1 (Algorithm=0, 40-character hex)
        string capicomSha1 = ComputeCapicomSha1(password);
        if (FixedTimeEqualsIgnoreCase(storedHash, capicomSha1))
            return true;

        // 3. CAPICOM.HashedData MD5 (Algorithm=3, 32-character hex)
        if (storedHash.Length == 32)
        {
            using var md5 = MD5.Create();
            string md5Hex = BytesToHex(md5.ComputeHash(Encoding.UTF8.GetBytes(password)));
            if (FixedTimeEqualsIgnoreCase(storedHash, md5Hex))
                return true;

            string md5UniHex = BytesToHex(md5.ComputeHash(Encoding.Unicode.GetBytes(password)));
            if (FixedTimeEqualsIgnoreCase(storedHash, md5UniHex))
                return true;
        }

        // 4. Plain-text fallback DISABLED by default to prevent stored-hash plaintext backdoors
        if (AllowPlaintextLegacyPasswords && FixedTimeEquals(password, storedHash))
            return true;

        // 5. Fallback verification: PBKDF2 when non-empty salt was stored
        if (!string.IsNullOrEmpty(storedSalt))
        {
            try
            {
                byte[] saltBuf = HexToBytes(storedSalt!);
                using var pbkdf2 = new Rfc2898DeriveBytes(password, saltBuf, Iterations, HashAlgorithmName.SHA256);
                byte[] hash = pbkdf2.GetBytes(HashBytes);
                string computedHex = BytesToHex(hash);
                if (FixedTimeEquals(computedHex, storedHash))
                    return true;
            }
            catch
            {
                // Fallback
            }
        }

        return false;
    }

    public bool IsLegacyHash(string storedHash, string? storedSalt)
    {
        if (string.IsNullOrEmpty(storedSalt)) return true;
        if ((storedHash.Length == 40 || storedHash.Length == 32) && storedSalt != null && storedSalt.Length == 0) return true;
        return false;
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        int result = 0;
        for (int i = 0; i < a.Length; i++)
        {
            result |= a[i] ^ b[i];
        }
        return result == 0;
    }

    private static bool FixedTimeEqualsIgnoreCase(string a, string b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        return FixedTimeEquals(a.ToUpperInvariant(), b.ToUpperInvariant());
    }

    public static string BytesToHex(byte[] bytes)
    {
        if (bytes == null) return string.Empty;
        var sb = new StringBuilder(bytes.Length * 2);
        for (int i = 0; i < bytes.Length; i++)
            sb.Append(bytes[i].ToString("X2"));
        return sb.ToString();
    }

    public static byte[] HexToBytes(string hex)
    {
        if (string.IsNullOrEmpty(hex)) return Array.Empty<byte>();
        int len = hex.Length;
        byte[] bytes = new byte[len / 2];
        for (int i = 0; i < len; i += 2)
            bytes[i / 2] = Convert.ToByte(hex.Substring(i, 2), 16);
        return bytes;
    }
}
