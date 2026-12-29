using System.Text.Json.Serialization;

namespace Flowline.Core;

/// <summary>An installed, launchable app. Key = "package/activity#userSerial".</summary>
public sealed record AppEntry(string Key, string Label, string Package, string Activity, long UserSerial, string Category)
{
    public static string MakeKey(string package, string activity, long userSerial) => $"{package}/{activity}#{userSerial}";
    public char SectionLetter
    {
        get
        {
            var c = Label.Length > 0 ? char.ToUpperInvariant(Label[0]) : '#';
            return c is >= 'A' and <= 'Z' ? c : '#';
        }
    }
}

/// <summary>A home-screen favorite: either a single app or a pop-up folder of apps.</summary>
public sealed class FavoriteItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string? AppKey { get; set; }
    public string? FolderName { get; set; }
    public List<string> FolderApps { get; set; } = new();
    [JsonIgnore] public bool IsFolder => FolderName is not null;
}

public enum LiveMotion { None, Orbs, Stars, Waves, Aurora, Particles, Rain }
public enum IconStyle { Original, Themed, Circle, Squircle, TextOnly }

/// <summary>User-tunable look (Theme Studio). All values have safe defaults.</summary>
public sealed class ThemeSettings
{
    public string PaletteId { get; set; } = "warm-linen";
    public bool FollowSystemNight { get; set; } = true;
    public bool ForceNight { get; set; }
    public string? CustomAccent { get; set; }
    public string? CustomBackground { get; set; }
    public string? CustomText { get; set; }
    public string FontId { get; set; } = "dm-sans";
    public string HeadingFontId { get; set; } = "cormorant";
    public float TextScale { get; set; } = 1.0f;
    public IconStyle Icons { get; set; } = IconStyle.Themed;
    public string? IconPackPackage { get; set; }
    public int IconSizeDp { get; set; } = 40;
    public LiveMotion Motion { get; set; } = LiveMotion.Orbs;
    public float MotionSpeed { get; set; } = 1.0f;   // 0.25 .. 3
    public int MotionDensity { get; set; } = 40;     // 5 .. 150
    public int MotionOpacity { get; set; } = 60;     // 0 .. 100
    public bool UseWallpaper { get; set; }
    public int WallpaperDim { get; set; } = 30;      // 0 .. 90
    public bool ShowClockSeconds { get; set; }
    public bool Use24h { get; set; } = true;
    public bool ReduceMotion { get; set; }
}

public sealed class WidgetSlot
{
    public int WidgetId { get; set; }
    public int HeightDp { get; set; } = 180;
    public int Order { get; set; }
    public string? Provider { get; set; }
}

public sealed class UsageRule
{
    public string Package { get; set; } = "";
    public bool Breather { get; set; } = true;        // pause screen before opening
    public int BreatherSeconds { get; set; } = 5;
    public int DailyLimitMinutes { get; set; }        // 0 = no limit
}

public sealed class FocusSession
{
    public DateTimeOffset EndsAt { get; set; }
    public List<string> BlockedPackages { get; set; } = new();
}

public enum SearchEngine { DuckDuckGo, Google, Bing, Brave, Startpage }

public sealed class LauncherSettings
{
    public int SchemaVersion { get; set; } = 1;
    public List<FavoriteItem> Favorites { get; set; } = new();
    public List<string> HiddenApps { get; set; } = new();
    public List<string> LockedApps { get; set; } = new();
    public Dictionary<string, string> RenamedApps { get; set; } = new();
    public ThemeSettings Theme { get; set; } = new();
    public List<WidgetSlot> Widgets { get; set; } = new();
    public bool WidgetsAsStack { get; set; } = true;
    public List<UsageRule> UsageRules { get; set; } = new();
    public FocusSession? Focus { get; set; }
    public SearchEngine Engine { get; set; } = SearchEngine.DuckDuckGo;
    public bool SearchContacts { get; set; }
    public bool ShowNotificationPreviews { get; set; } = true;
    public bool HeadsetMediaApps { get; set; } = true;
    public bool ShowSuggestions { get; set; } = true;
    public bool GroupDrawerByCategory { get; set; }
    public string DoubleTapAction { get; set; } = "lock";
    public string SwipeDownAction { get; set; } = "notifications";
    public string SwipeUpAction { get; set; } = "search";
    public string? PinHash { get; set; }
    public bool OnboardingDone { get; set; }
    /// <summary>
    /// Summary: Version of the copyright notice the user accepted, 0 if never.
    /// Working: Set by Accept on the copyright screen; saved encrypted with the other settings.
    /// Purpose: Lets Legal.CopyrightNotice.MustShow show the notice only once per notice version.
    /// </summary>
    public int AcceptedCopyrightVersion { get; set; }
}
