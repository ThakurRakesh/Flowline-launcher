using System.Security.Cryptography;
using System.Text;
using Flowline.Core;
using Flowline.Core.Ai;
using Flowline.Core.Search;
using Flowline.Core.Security;
using Flowline.Core.Settings;
using Flowline.Core.Themes;
using Flowline.Core.Usage;

namespace Flowline.Tests;

public class CalculatorTests
{
    [Theory]
    [InlineData("2+3*4", 14)]
    [InlineData("(2+3)*4", 20)]
    [InlineData("2^10", 1024)]
    [InlineData("-5+2", -3)]
    [InlineData("200*15%", 30)]
    [InlineData("sqrt(81)", 9)]
    [InlineData("10÷4", 2.5)]
    public void Evaluates(string expr, double expected)
    {
        Assert.True(Calculator.TryEvaluate(expr, out var r));
        Assert.Equal(expected, r, 6);
    }

    [Theory]
    [InlineData("whatsapp")]
    [InlineData("5/0")]
    [InlineData("((((")]
    [InlineData("")]
    [InlineData("2+")]
    public void RejectsWithoutThrowing(string expr) => Assert.False(Calculator.TryEvaluate(expr, out _));

    [Fact]
    public void DeepNestingDoesNotOverflow() =>
        Assert.False(Calculator.TryEvaluate(new string('(', 150) + "1" + new string(')', 150), out _));
}

public class UnitConverterTests
{
    [Theory]
    [InlineData("5 km to m", "5,000 m")]
    [InlineData("100 c to f", "212 f")]
    [InlineData("1 gb in mb", "1,024 mb")]
    public void Converts(string q, string expected)
    {
        Assert.True(UnitConverter.TryConvert(q, out var r));
        Assert.Equal(expected, r);
    }

    [Fact] public void MismatchedDimensionsFail() => Assert.False(UnitConverter.TryConvert("5 kg to km", out _));
}

public class FuzzyTests
{
    private static readonly string[] Apps = { "WhatsApp", "YouTube", "YouTube Music", "Google Maps", "Settings", "Spotify" };

    [Fact] public void PrefixWins() => Assert.Equal("YouTube", FuzzyMatcher.Rank(Apps, a => a, "you").First());
    [Fact] public void InitialsMatch() => Assert.Equal("Google Maps", FuzzyMatcher.Rank(Apps, a => a, "gm").First());
    [Fact] public void TypoTolerant() => Assert.Contains("Spotify", FuzzyMatcher.Rank(Apps, a => a, "spotfy"));
    [Fact] public void NoMatchIsEmpty() => Assert.Empty(FuzzyMatcher.Rank(Apps, a => a, "zzzz"));
}

public class SuggestionTests
{
    [Fact]
    public void LearnsTimeOfDay()
    {
        var e = new SuggestionEngine();
        var morning = new DateTimeOffset(2026, 12, 21, 8, 0, 0, TimeSpan.Zero);
        var night = morning.AddHours(14);
        for (int i = 0; i < 10; i++)
        {
            e.RecordLaunch("news", new UsageContext(morning.AddDays(-i), false, false));
            e.RecordLaunch("netflix", new UsageContext(night.AddDays(-i), false, false));
        }
        Assert.Equal("news", e.Suggest(new[] { "news", "netflix" }, new UsageContext(morning, false, false))[0]);
        Assert.Equal("netflix", e.Suggest(new[] { "news", "netflix" }, new UsageContext(night, false, false))[0]);
    }

    [Fact]
    public void HeadphonesBoostMusic()
    {
        var e = new SuggestionEngine();
        var t = new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
        for (int i = 0; i < 6; i++) { e.RecordLaunch("music", new UsageContext(t.AddDays(-i), true, false)); e.RecordLaunch("mail", new UsageContext(t.AddDays(-i), false, false)); }
        Assert.Equal("music", e.Suggest(new[] { "music", "mail" }, new UsageContext(t, true, false))[0]);
    }

    [Fact] public void UnknownAppsScoreZero() => Assert.Equal(0, new SuggestionEngine().Score("x", new UsageContext(DateTimeOffset.UtcNow, false, false)));
}

public class CryptoTests
{
    [Fact]
    public void BackupRoundTrip()
    {
        var s = new LauncherSettings();
        s.Favorites.Add(new FavoriteItem { AppKey = "com.whatsapp/.Main#0" });
        s.Theme.Motion = LiveMotion.Aurora;
        var blob = SettingsStore.ExportBackup(s, new SuggestionEngine(), "correct horse", "1.0", iterations: 1000);
        var back = SettingsStore.ImportBackup(blob, "correct horse", iterations: 1000);
        Assert.Equal("com.whatsapp/.Main#0", back.Settings.Favorites[0].AppKey);
        Assert.Equal(LiveMotion.Aurora, back.Settings.Theme.Motion);
    }

    [Fact]
    public void WrongPasswordFails()
    {
        var blob = CryptoBox.EncryptWithPassword("hi"u8.ToArray(), "a", 1000);
        Assert.ThrowsAny<CryptographicException>(() => CryptoBox.DecryptWithPassword(blob, "b", 1000));
    }

    [Fact]
    public void TamperIsDetected()
    {
        var blob = CryptoBox.EncryptWithPassword(Encoding.UTF8.GetBytes("secret settings"), "pw", 1000);
        blob[^1] ^= 0x55;
        Assert.ThrowsAny<CryptographicException>(() => CryptoBox.DecryptWithPassword(blob, "pw", 1000));
    }

    [Fact]
    public void GarbageIsRejected() =>
        Assert.ThrowsAny<CryptographicException>(() => CryptoBox.DecryptWithPassword(new byte[10], "pw", 1000));

    [Fact]
    public void PinHashVerifies()
    {
        var h = CryptoBox.HashSecret("2580", 10_000);
        Assert.True(CryptoBox.VerifySecret("2580", h));
        Assert.False(CryptoBox.VerifySecret("0000", h));
        Assert.False(CryptoBox.VerifySecret("2580", "junk"));
    }

    [Fact] public void SuperAdminRejectsEmpty() => Assert.False(SuperAdmin.Verify("", ""));
}

public class RateLimitTests
{
    [Fact]
    public void LocksAfterFiveFailures()
    {
        var now = DateTimeOffset.UtcNow;
        var rl = new RateLimiter(() => now);
        for (int i = 0; i < 4; i++) rl.RecordFailure();
        Assert.False(rl.IsLocked);
        rl.RecordFailure();
        Assert.True(rl.IsLocked);
        now = now.AddSeconds(31);
        Assert.False(rl.IsLocked);
    }

    [Fact]
    public void TokenBucketThrottles()
    {
        var now = DateTimeOffset.UtcNow;
        var b = new TokenBucket(2, 1, () => now);
        Assert.True(b.TryTake()); Assert.True(b.TryTake()); Assert.False(b.TryTake());
        now = now.AddSeconds(1.1);
        Assert.True(b.TryTake());
    }
}

/// <summary>Startup crash guards: whatever is on disk, the launcher must open.</summary>
public class StartupCrashTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{\"Theme\":null,\"Favorites\":null,\"Widgets\":null}")]
    [InlineData("{\"Theme\":{\"TextScale\":-5,\"MotionSpeed\":999,\"IconSizeDp\":0}}")]
    [InlineData("{\"Favorites\":[null,{}],\"Engine\":\"NoSuchEngine\"}")]
    public void CorruptSettingsFallBackToSafeDefaults(string? json)
    {
        var s = SettingsStore.Load(json);
        Assert.NotNull(s.Theme);
        Assert.NotNull(s.Favorites);
        Assert.InRange(s.Theme.TextScale, 0.7f, 1.8f);
        Assert.InRange(s.Theme.IconSizeDp, 24, 72);
        Assert.InRange(s.Theme.MotionSpeed, 0.25f, 3f);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("garbage")]
    public void CorruptModelFallsBack(string? json) => Assert.NotNull(SettingsStore.LoadModel(json));

    [Fact]
    public void SettingsRoundTrip()
    {
        var s = SettingsStore.Defaults();
        s.HiddenApps.Add("a");
        Assert.Equal("a", SettingsStore.Load(SettingsStore.Save(s)).HiddenApps[0]);
    }

    [Fact]
    public void EveryPaletteResolves()
    {
        foreach (var p in Palettes.All)
        {
            var r = Palettes.Resolve(new ThemeSettings { PaletteId = p.Id }, systemNight: true);
            Assert.True(Palettes.Contrast(r.Text, r.Bg) >= 4.5, $"{p.Id} text contrast too low");
        }
        Assert.Equal(Palettes.WarmLinenDay.Id, Palettes.Resolve(new ThemeSettings { PaletteId = "missing" }, false).Id);
        Assert.True(Palettes.Resolve(new ThemeSettings(), systemNight: true).Dark);
    }

    [Fact] public void BadCustomColorIgnored() => Assert.Null(Palettes.TryParse("#zzz"));
}

public class UsageBreakerTests
{
    [Fact]
    public void Verdicts()
    {
        var s = new LauncherSettings();
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(LaunchVerdict.Allow, UsageBreaker.Check(s, "x", TimeSpan.Zero, now));
        s.UsageRules.Add(new UsageRule { Package = "x", DailyLimitMinutes = 30 });
        Assert.Equal(LaunchVerdict.Breather, UsageBreaker.Check(s, "x", TimeSpan.FromMinutes(5), now));
        Assert.Equal(LaunchVerdict.LimitReached, UsageBreaker.Check(s, "x", TimeSpan.FromMinutes(31), now));
        s.Focus = new FocusSession { EndsAt = now.AddMinutes(10), BlockedPackages = { "x" } };
        Assert.Equal(LaunchVerdict.BlockedByFocus, UsageBreaker.Check(s, "x", TimeSpan.Zero, now));
    }
}
