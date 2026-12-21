# Flowline.Core — API usage

`Flowline.Core` is a plain .NET 10 library (no Android types) so every rule can be unit-tested on any PC.
Flowline has no web API; this documents the in-process API the app uses.

## Search

```csharp
using Flowline.Core.Search;

Calculator.TryEvaluate("200*15%", out var v);      // true, v = 30
Calculator.Format(1234.5);                         // "1,234.5"
UnitConverter.TryConvert("5 km to mi", out var r); // true, r = "3.106856 mi"
var top = FuzzyMatcher.Rank(apps, a => a.Label, "gm", max: 8); // initials, prefix, typos
```

## Flow AI (on-device suggestions)

```csharp
using Flowline.Core.Ai;

var ai = new SuggestionEngine();
ai.RecordLaunch(appKey, new UsageContext(DateTimeOffset.Now, Headphones: true, Charging: false));
IReadOnlyList<string> next = ai.Suggest(candidateKeys, ctx, count: 5);
```
Counts decay with a 14-day half-life, conditioned on time of day (8 × 3 h buckets), weekday/weekend,
headphones and charging. Nothing leaves the phone.

## Settings and backup

```csharp
using Flowline.Core.Settings;

LauncherSettings s = SettingsStore.Load(json);      // never throws; bad data → safe defaults
string json2 = SettingsStore.Save(s);
byte[] box = SettingsStore.ExportBackup(s, ai, password, "1.0.0");
BackupPayload p = SettingsStore.ImportBackup(box, password); // throws CryptographicException on wrong password/tamper
```

## Crypto

```csharp
using Flowline.Core.Security;

byte[] sealed = CryptoBox.EncryptWithPassword(data, "pw");   // AES-256-GCM, PBKDF2-SHA256 600k
byte[] plain  = CryptoBox.DecryptWithPassword(sealed, "pw");
string pinHash = CryptoBox.HashSecret("2580");               // pbkdf2$iter$salt$hash
bool ok = CryptoBox.VerifySecret("2580", pinHash);           // constant-time
bool pqc = CryptoBox.PqcAvailable;                           // ML-DSA-65 seal when the platform supports it
var limiter = new RateLimiter();                             // 5 fails → 30 s lock, doubling, max 1 h
```

## Usage Breaker

```csharp
using Flowline.Core.Usage;

LaunchVerdict v = UsageBreaker.Check(settings, "com.instagram.android", usedToday, DateTimeOffset.Now);
// Allow | Breather | LimitReached | BlockedByFocus
```

## Themes

```csharp
using Flowline.Core.Themes;

Palette p = Palettes.Resolve(settings.Theme, systemNight: true); // Warm Linen Day/Night, OLED, Glass…
double ratio = Palettes.Contrast(p.Text, p.Bg);                 // WCAG contrast check
```
