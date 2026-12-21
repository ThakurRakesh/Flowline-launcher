using System.Security.Cryptography;
using System.Text;

namespace Flowline.Core.Security;

/// <summary>
/// AES-256-GCM authenticated encryption with PBKDF2-SHA256 (600k) password keys.
/// Envelope: "FLB2" | flags(1) | salt(16) | nonce(12) | tag(16) | [pqcSigLen(4) | pqcPub | pqcSig] | ciphertext.
/// When the platform supports it, the envelope is additionally sealed with an ML-DSA-65 (FIPS 204)
/// post-quantum signature so tampering is detectable even by a quantum-capable attacker.
/// </summary>
public static class CryptoBox
{
    public const int Iterations = 600_000;
    private static readonly byte[] Magic = "FLB2"u8.ToArray();
    private const byte FlagPqc = 1;

    public static bool PqcAvailable
    {
        get { try { return MLDsa.IsSupported; } catch { return false; } }
    }

    public static byte[] DeriveKey(string password, byte[] salt, int iterations = Iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, 32);

    public static byte[] EncryptWithPassword(byte[] plain, string password, int iterations = Iterations)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        var salt = RandomNumberGenerator.GetBytes(16);
        var key = DeriveKey(password, salt, iterations);
        try { return Seal(plain, key, salt); }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    public static byte[] DecryptWithPassword(byte[] box, string password, int iterations = Iterations)
    {
        if (box.Length < 4 + 1 + 16 + 12 + 16 || !box.AsSpan(0, 4).SequenceEqual(Magic))
            throw new CryptographicException("Not a Flowline backup.");
        var salt = box.AsSpan(5, 16).ToArray();
        var key = DeriveKey(password, salt, iterations);
        try { return Open(box, key); }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    /// <summary>Encrypt with a raw 256-bit key (e.g. one unwrapped by the Android Keystore).</summary>
    public static byte[] Seal(byte[] plain, byte[] key, byte[]? salt = null)
    {
        if (key.Length != 32) throw new ArgumentException("AES-256 key must be 32 bytes.");
        salt ??= new byte[16];
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var cipher = new byte[plain.Length];
        using (var aes = new AesGcm(key, 16)) aes.Encrypt(nonce, plain, cipher, tag, Magic);

        using var ms = new MemoryStream();
        ms.Write(Magic);
        bool pqc = PqcAvailable;
        ms.WriteByte(pqc ? FlagPqc : (byte)0);
        ms.Write(salt); ms.Write(nonce); ms.Write(tag);
        if (pqc)
        {
            using var dsa = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65);
            var pub = dsa.ExportMLDsaPublicKey();
            var sig = dsa.SignData(Concat(nonce, tag, cipher));
            ms.Write(BitConverter.GetBytes(pub.Length)); ms.Write(pub);
            ms.Write(BitConverter.GetBytes(sig.Length)); ms.Write(sig);
        }
        ms.Write(cipher);
        return ms.ToArray();
    }

    public static byte[] Open(byte[] box, byte[] key)
    {
        if (box.Length < 49 || !box.AsSpan(0, 4).SequenceEqual(Magic)) throw new CryptographicException("Bad envelope.");
        int p = 4;
        byte flags = box[p++];
        p += 16; // salt
        var nonce = box.AsSpan(p, 12).ToArray(); p += 12;
        var tag = box.AsSpan(p, 16).ToArray(); p += 16;
        byte[]? pub = null, sig = null;
        if ((flags & FlagPqc) != 0)
        {
            int pl = BitConverter.ToInt32(box, p); p += 4;
            if (pl <= 0 || pl > 8192) throw new CryptographicException("Bad PQC key.");
            pub = box.AsSpan(p, pl).ToArray(); p += pl;
            int sl = BitConverter.ToInt32(box, p); p += 4;
            if (sl <= 0 || sl > 16384) throw new CryptographicException("Bad PQC signature.");
            sig = box.AsSpan(p, sl).ToArray(); p += sl;
        }
        var cipher = box.AsSpan(p).ToArray();
        if (pub is not null && sig is not null && PqcAvailable)
        {
            using var dsa = MLDsa.ImportMLDsaPublicKey(MLDsaAlgorithm.MLDsa65, pub);
            if (!dsa.VerifyData(Concat(nonce, tag, cipher), sig)) throw new CryptographicException("PQC signature invalid.");
        }
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, cipher, tag, plain, Magic); // throws on tamper
        return plain;
    }

    private static byte[] Concat(params byte[][] parts)
    {
        var r = new byte[parts.Sum(x => x.Length)];
        int o = 0;
        foreach (var x in parts) { Buffer.BlockCopy(x, 0, r, o, x.Length); o += x.Length; }
        return r;
    }

    /// <summary>Salted PBKDF2 hash for PINs: "pbkdf2$iter$saltB64$hashB64".</summary>
    public static string HashSecret(string secret, int iterations = 210_000)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var h = DeriveKey(secret, salt, iterations);
        return $"pbkdf2${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(h)}";
    }

    public static bool VerifySecret(string secret, string? stored)
    {
        if (string.IsNullOrEmpty(stored) || secret is null) return false;
        var parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2" || !int.TryParse(parts[1], out var it) || it < 10_000) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = DeriveKey(secret, salt, it);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }
}
