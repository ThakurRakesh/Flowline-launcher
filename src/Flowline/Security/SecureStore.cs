using System.Text;
using Android.Content;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;

namespace Flowline.Security;

/// <summary>
/// Files at rest are AES-256-GCM encrypted with a key that lives inside the Android Keystore
/// (hardware-backed where the phone has a TEE/StrongBox). The key never leaves secure hardware.
/// Layout: "FLS1" | iv(12) | ciphertext+tag.
/// </summary>
public static class SecureStore
{
    private const string Alias = "flowline.settings.aes256";
    private static readonly byte[] Magic = "FLS1"u8.ToArray();

    private static IKey GetKey()
    {
        var ks = KeyStore.GetInstance("AndroidKeyStore")!;
        ks.Load(null);
        if (ks.GetKey(Alias, null) is IKey k) return k;
        var gen = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, "AndroidKeyStore")!;
        gen.Init(new KeyGenParameterSpec.Builder(Alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)
            .SetKeySize(256)
            .SetRandomizedEncryptionRequired(true)
            .Build());
        return gen.GenerateKey()!;
    }

    public static byte[] Encrypt(byte[] plain)
    {
        var c = Cipher.GetInstance("AES/GCM/NoPadding")!;
        c.Init(CipherMode.EncryptMode, GetKey());
        var iv = c.GetIV()!;
        var body = c.DoFinal(plain)!;
        return Magic.Concat(iv).Concat(body).ToArray();
    }

    public static byte[] Decrypt(byte[] box)
    {
        if (box.Length < 4 + 12 + 16 || !box.AsSpan(0, 4).SequenceEqual(Magic)) throw new InvalidDataException("bad box");
        var c = Cipher.GetInstance("AES/GCM/NoPadding")!;
        c.Init(CipherMode.DecryptMode, GetKey(), new GCMParameterSpec(128, box[4..16]));
        return c.DoFinal(box[16..])!;
    }

    public static string? ReadText(Context ctx, string name)
    {
        try
        {
            var path = Path.Combine(ctx.FilesDir!.AbsolutePath, name);
            if (!File.Exists(path)) return null;
            return Encoding.UTF8.GetString(Decrypt(File.ReadAllBytes(path)));
        }
        catch (Exception ex) { FlowApp.Log("SecureStore.Read " + name, ex); return null; } // corrupt → defaults
    }

    public static void WriteText(Context ctx, string name, string text)
    {
        var path = Path.Combine(ctx.FilesDir!.AbsolutePath, name);
        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, Encrypt(Encoding.UTF8.GetBytes(text)));
        File.Move(tmp, path, overwrite: true); // atomic replace: a crash mid-write never corrupts settings
    }
}
