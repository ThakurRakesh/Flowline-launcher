using System.Reflection;
using System.Security.Cryptography;
using Android.Content;
using Android.Content.PM;

namespace Flowline.Security;

/// <summary>
/// Startup anti-tamper check. If the APK was re-signed (modified), Flowline refuses to run and exits
/// cleanly. It never deletes files or corrupts itself. Disabled when no signer hash was set at build.
/// </summary>
public static class IntegrityGuard
{
    public static string? Expected =>
        typeof(IntegrityGuard).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "SignerSha256")?.Value;

    public static bool IsTrusted(Context ctx)
    {
        try
        {
            var expected = Expected;
            if (string.IsNullOrWhiteSpace(expected)) return true; // dev builds
            var actual = CurrentSignerSha256(ctx);
            return actual is not null && string.Equals(actual, expected.Replace(":", ""), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) { FlowApp.Log("Integrity", ex); return false; }
    }

    public static string? CurrentSignerSha256(Context ctx)
    {
        var pm = ctx.PackageManager!;
        byte[]? cert = null;
        if (OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            var info = pm.GetPackageInfo(ctx.PackageName!, PackageInfoFlags.SigningCertificates);
            cert = info?.SigningInfo?.GetApkContentsSigners()?.FirstOrDefault()?.ToByteArray();
        }
        else
        {
#pragma warning disable CA1422
            var info = pm.GetPackageInfo(ctx.PackageName!, PackageInfoFlags.Signatures);
            cert = info?.Signatures?.FirstOrDefault()?.ToByteArray();
#pragma warning restore CA1422
        }
        return cert is null ? null : Convert.ToHexString(SHA256.HashData(cert));
    }
}
