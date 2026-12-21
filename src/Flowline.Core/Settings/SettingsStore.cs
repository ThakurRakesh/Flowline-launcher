using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Flowline.Core.Ai;

namespace Flowline.Core.Settings;

[JsonSourceGenerationOptions(WriteIndented = false, UseStringEnumConverter = true, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(LauncherSettings))]
[JsonSerializable(typeof(SuggestionEngine))]
[JsonSerializable(typeof(BackupPayload))]
public partial class FlowJson : JsonSerializerContext;

public sealed class BackupPayload
{
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string AppVersion { get; set; } = "";
    public LauncherSettings Settings { get; set; } = new();
    public SuggestionEngine? Model { get; set; }
}

/// <summary>Never-throw (de)serialization: corrupt or missing data falls back to defaults so the launcher always opens.</summary>
public static class SettingsStore
{
    public static LauncherSettings Load(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Defaults();
        try
        {
            var s = JsonSerializer.Deserialize(json, FlowJson.Default.LauncherSettings) ?? Defaults();
            return Sanitize(s);
        }
        catch (JsonException) { return Defaults(); }
        catch (NotSupportedException) { return Defaults(); }
    }

    public static string Save(LauncherSettings s) => JsonSerializer.Serialize(s, FlowJson.Default.LauncherSettings);

    public static SuggestionEngine LoadModel(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new SuggestionEngine();
        try { return JsonSerializer.Deserialize(json, FlowJson.Default.SuggestionEngine) ?? new SuggestionEngine(); }
        catch (Exception e) when (e is JsonException or NotSupportedException) { return new SuggestionEngine(); }
    }

    public static string SaveModel(SuggestionEngine m) => JsonSerializer.Serialize(m, FlowJson.Default.SuggestionEngine);

    public static byte[] ExportBackup(LauncherSettings s, SuggestionEngine? m, string password, string appVersion, int iterations = Security.CryptoBox.Iterations)
    {
        var payload = new BackupPayload { Settings = s, Model = m, AppVersion = appVersion };
        var json = JsonSerializer.SerializeToUtf8Bytes(payload, FlowJson.Default.BackupPayload);
        return Security.CryptoBox.EncryptWithPassword(json, password, iterations);
    }

    public static BackupPayload ImportBackup(byte[] data, string password, int iterations = Security.CryptoBox.Iterations)
    {
        var json = Security.CryptoBox.DecryptWithPassword(data, password, iterations);
        var p = JsonSerializer.Deserialize(json, FlowJson.Default.BackupPayload) ?? throw new InvalidDataException("Empty backup");
        p.Settings = Sanitize(p.Settings ?? Defaults());
        return p;
    }

    public static LauncherSettings Defaults() => new();

    /// <summary>Clamp every user value into a safe range so bad data can never crash the UI.</summary>
    public static LauncherSettings Sanitize(LauncherSettings s)
    {
        s.Favorites ??= new(); s.HiddenApps ??= new(); s.LockedApps ??= new(); s.RenamedApps ??= new();
        s.Widgets ??= new(); s.UsageRules ??= new(); s.Theme ??= new();
        var t = s.Theme;
        t.TextScale = Math.Clamp(t.TextScale is > 0 ? t.TextScale : 1f, 0.7f, 1.8f);
        t.IconSizeDp = Math.Clamp(t.IconSizeDp, 24, 72);
        t.MotionSpeed = Math.Clamp(t.MotionSpeed is > 0 ? t.MotionSpeed : 1f, 0.25f, 3f);
        t.MotionDensity = Math.Clamp(t.MotionDensity, 5, 150);
        t.MotionOpacity = Math.Clamp(t.MotionOpacity, 0, 100);
        t.WallpaperDim = Math.Clamp(t.WallpaperDim, 0, 90);
        t.PaletteId = string.IsNullOrWhiteSpace(t.PaletteId) ? "warm-linen" : t.PaletteId;
        foreach (var w in s.Widgets) w.HeightDp = Math.Clamp(w.HeightDp, 60, 600);
        foreach (var r in s.UsageRules) { r.BreatherSeconds = Math.Clamp(r.BreatherSeconds, 1, 60); r.DailyLimitMinutes = Math.Clamp(r.DailyLimitMinutes, 0, 1440); }
        s.Favorites.RemoveAll(f => f is null || (f.AppKey is null && f.FolderName is null));
        if (s.Favorites.Count > 30) s.Favorites.RemoveRange(30, s.Favorites.Count - 30);
        return s;
    }
}
