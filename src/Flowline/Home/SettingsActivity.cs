using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Widget;
using Flowline.Core;
using Flowline.Core.Security;
using Flowline.Core.Settings;
using Flowline.Core.Themes;
using Flowline.Data;
using Flowline.Services;
using Flowline.UI;
using AndroidSettings = Android.Provider.Settings;

namespace Flowline.Home;

/// <summary>All settings pages. Every page has Back and Home; the phone's Back key goes to the previous page.</summary>
[Activity(Label = "Flowline settings", Exported = false, Theme = "@android:style/Theme.DeviceDefault.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize)]
public sealed class SettingsActivity : Activity
{
    private const int ReqExport = 8101, ReqImport = 8102, ReqContacts = 8103;
    private readonly Stack<string> _pages = new();
    private FrameLayout _root = null!;
    private LinearLayout _body = null!;
    private TextView _title = null!;
    private FrameLayout _loader = null!;
    private LiveBackgroundView? _preview;
    private string? _pendingPassword;
    private int _scrollY;
    private ScrollView _scroll = null!;

    private static LauncherSettings S => FlowApp.Instance.Settings;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Window!.SetDecorFitsSystemWindows(false);
        _pages.Push("root");
        var start = Intent?.GetStringExtra("page");
        if (!string.IsNullOrEmpty(start)) _pages.Push(start);
        Render();
    }

#pragma warning disable CS0672, CA1422
    public override void OnBackPressed()
    {
        if (Sheet.CloseTop()) return;
        if (_pages.Count > 1) { _pages.Pop(); _scrollY = 0; Render(); }
        else Finish();
    }
#pragma warning restore CS0672, CA1422

    private void Go(string page) { _pages.Push(page); _scrollY = 0; Render(); }
    private void Home() { var i = new Intent(this, typeof(MainActivity)); i.AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop); StartActivity(i); Finish(); }

    private void Change(Action<LauncherSettings> a, bool keepScroll = true)
    {
        if (keepScroll) _scrollY = _scroll?.ScrollY ?? 0;
        FlowApp.Instance.UpdateSettings(a);
        Render();
    }

    private void Render()
    {
        Ui.Refresh(this);
        Window!.SetStatusBarColor(Android.Graphics.Color.Transparent);
        Window.InsetsController?.SetSystemBarsAppearance(Ui.P.Dark ? 0 : (int)(WindowInsetsControllerAppearance.LightStatusBars | WindowInsetsControllerAppearance.LightNavigationBars),
            (int)(WindowInsetsControllerAppearance.LightStatusBars | WindowInsetsControllerAppearance.LightNavigationBars));
        _root = new FrameLayout(this);
        _root.SetBackgroundColor(Ui.C(Ui.P.Bg));
        var col = Ui.Column(this);

        var header = Ui.Row(this, 6);
        header.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 8), Ui.Dp(this, 12), Ui.Dp(this, 8));
        var back = Ui.Text(this, "‹ Back", 16, medium: true); back.SetTextColor(Ui.C(Ui.P.Accent));
        back.SetPadding(Ui.Dp(this, 6), Ui.Dp(this, 12), Ui.Dp(this, 10), Ui.Dp(this, 12));
        Ui.Clickable(back, OnBackPressed);
        _title = Ui.Text(this, "", 24, heading: true);
        _title.SetSingleLine(true); _title.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        var home = Ui.Text(this, "⌂ Home", 16, medium: true); home.SetTextColor(Ui.C(Ui.P.Accent));
        home.SetPadding(Ui.Dp(this, 10), Ui.Dp(this, 12), Ui.Dp(this, 6), Ui.Dp(this, 12));
        Ui.Clickable(home, Home);
        header.AddView(back); header.AddView(_title, new LinearLayout.LayoutParams(0, -2, 1)); header.AddView(home);
        col.AddView(header);

        _scroll = new ScrollView(this);
        _body = Ui.Column(this, 10);
        int side = Math.Max(Ui.Dp(this, 16), (Resources!.DisplayMetrics!.WidthPixels - Ui.Dp(this, 720)) / 2); // centred column on tablets/desktop
        _body.SetPadding(side, Ui.Dp(this, 4), side, Ui.Dp(this, 32));
        _scroll.AddView(_body);
        col.AddView(_scroll, new LinearLayout.LayoutParams(-1, 0, 1));
        _root.AddView(col, new FrameLayout.LayoutParams(-1, -1));

        _loader = new FrameLayout(this) { Visibility = ViewStates.Gone, Clickable = true };
        _loader.SetBackgroundColor(Ui.C(Ui.P.Bg, 210));
        var pb = new ProgressBar(this) { Indeterminate = true };
        _loader.AddView(pb, new FrameLayout.LayoutParams(-2, -2, GravityFlags.Center));
        _root.AddView(_loader, new FrameLayout.LayoutParams(-1, -1));

        _root.SetOnApplyWindowInsetsListener(new Insets(col));
        _preview = null;
        try
        {
            switch (_pages.Peek())
            {
                case "theme": ThemePage(); break;
                case "focus": FocusPage(); break;
                case "hidden": HiddenPage(); break;
                case "search": SearchPage(); break;
                case "gestures": GesturesPage(); break;
                case "backup": BackupPage(); break;
                case "security": SecurityPage(); break;
                case "permissions": PermissionsPage(); break;
                case "about": AboutPage(); break;
                default: RootPage(); break;
            }
        }
        catch (Exception ex) { FlowApp.Log("Settings", ex); _body.AddView(Ui.Text(this, "Something went wrong on this page.", 15, muted: true)); }
        SetContentView(_root);
        var y = _scrollY;
        _scroll.Post(() => _scroll.ScrollTo(0, y));
    }

    private sealed class Insets(View v) : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View view, WindowInsets insets)
        {
            var b = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.Ime());
            v.SetPadding(b.Left, b.Top, b.Right, b.Bottom);
            return insets;
        }
    }

    // ---------------------------------------------------------------- helpers
    private void Title(string t) => _title.Text = t;

    private void Section(string t)
    {
        var tv = Ui.Text(this, t.ToUpperInvariant(), 12, muted: true, medium: true);
        tv.LetterSpacing = 0.08f; tv.SetPadding(Ui.Dp(this, 4), Ui.Dp(this, 14), 0, 0);
        _body.AddView(tv);
    }

    private void Note(string t) => _body.AddView(Ui.Text(this, t, 13, muted: true));

    private void Nav(string title, string sub, Action a)
    {
        var c = Ui.Column(this);
        c.SetPadding(Ui.Dp(this, 16), Ui.Dp(this, 14), Ui.Dp(this, 16), Ui.Dp(this, 14));
        c.Background = Ui.Ripple(Ui.Rounded(Ui.P.Surface, Ui.Dp(this, 18), Ui.P.Border, Ui.Dp(this, 1)), Ui.P.Accent);
        c.AddView(Ui.Text(this, title, 17, medium: true));
        c.AddView(Ui.Text(this, sub, 13, muted: true));
        Ui.Clickable(c, a);
        _body.AddView(c);
    }

    private void Toggle(string title, string sub, bool value, Action<LauncherSettings, bool> set)
    {
        var r = Ui.Row(this, 10);
        r.SetPadding(Ui.Dp(this, 16), Ui.Dp(this, 12), Ui.Dp(this, 12), Ui.Dp(this, 12));
        r.Background = Ui.Rounded(Ui.P.Surface, Ui.Dp(this, 18), Ui.P.Border, Ui.Dp(this, 1));
        var c = Ui.Column(this);
        c.AddView(Ui.Text(this, title, 16, medium: true));
        if (sub.Length > 0) c.AddView(Ui.Text(this, sub, 13, muted: true));
        r.AddView(c, new LinearLayout.LayoutParams(0, -2, 1));
        var sw = new Switch(this) { Checked = value };
        Ui.Hand(sw);
        sw.CheckedChange += (_, e) => Change(s => set(s, e.IsChecked));
        r.AddView(sw);
        Ui.Clickable(r, () => sw.Toggle());
        _body.AddView(r);
    }

    private void Chips(IEnumerable<(string Label, bool Selected, Action Click)> items)
    {
        var strip = Ui.ChipStrip(this, out var row);
        foreach (var (l, sel, click) in items) row.AddView(Ui.Chip(this, l, sel, click));
        _body.AddView(strip);
    }

    private void Slider(string label, float value, float min, float max, Func<float, string> fmt, Action<LauncherSettings, float> set, Action<float>? live = null)
    {
        var t = Ui.Text(this, $"{label}: {fmt(value)}", 15);
        _body.AddView(t);
        var sb = new SeekBar(this) { Max = 1000, Progress = (int)((value - min) / (max - min) * 1000) };
        Ui.Hand(sb);
        sb.ProgressChanged += (_, e) => { if (!e.FromUser) return; var v = min + e.Progress / 1000f * (max - min); t.Text = $"{label}: {fmt(v)}"; live?.Invoke(v); };
        sb.StopTrackingTouch += (_, _) => { var v = min + sb.Progress / 1000f * (max - min); Change(s => set(s, v)); };
        _body.AddView(sb);
    }

    private void Open(Intent i) { try { StartActivity(i); } catch (Exception ex) { FlowApp.Log("Open", ex); Ui.Toast(this, "Not available on this phone"); } }

    // ---------------------------------------------------------------- pages
    private void RootPage()
    {
        Title("Settings");
        Nav("Theme Studio", "Live themes, colours, fonts, icons, clock", () => Go("theme"));
        Nav("Widgets", "Add, reorder, resize and remove widgets", () =>
        {
            var i = new Intent(this, typeof(MainActivity)); i.SetAction(MainActivity.ActionManageWidgets); i.AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
            StartActivity(i); Finish();
        });
        Nav("Focus & Usage Breaker", "Focus sessions, breather pauses, daily limits", () => Go("focus"));
        Nav("Hidden apps", $"{S.HiddenApps.Count} hidden", () => Go("hidden"));
        Nav("Search", "Engine, contacts, calculator", () => Go("search"));
        Nav("Gestures & home", "Double-tap, swipes, suggestions, headset apps", () => Go("gestures"));
        Nav("Backup & restore", "Encrypted backup of layout and settings", () => Go("backup"));
        Nav("Security", "PIN, owner account, app integrity", () => Go("security"));
        Nav("Permissions", "Default launcher, notifications, usage access", () => Go("permissions"));
        Nav("About Flowline", "Version, licences", () => Go("about"));
        Section("Leave");
        _body.AddView(Ui.Button(this, "Exit Flowline (choose another home app)", () => Open(new Intent(AndroidSettings.ActionHomeSettings))));
    }

    private void ThemePage()
    {
        Title("Theme Studio");
        var t = S.Theme;

        // Live preview card
        var frame = new FrameLayout(this) { ClipToOutline = true };
        frame.Background = Ui.Rounded(Ui.P.Bg, Ui.Dp(this, 24), Ui.P.Border, Ui.Dp(this, 1));
        _preview = new LiveBackgroundView(this);
        _preview.Apply(t);
        frame.AddView(_preview, new FrameLayout.LayoutParams(-1, -1));
        var pc = Ui.Column(this, 4);
        pc.SetPadding(Ui.Dp(this, 20), Ui.Dp(this, 16), Ui.Dp(this, 20), Ui.Dp(this, 16));
        pc.AddView(Ui.Text(this, DateTime.Now.ToString(t.Use24h ? "HH:mm" : "h:mm"), 44, heading: true));
        pc.AddView(Ui.Text(this, DateTime.Now.ToString("dddd, d MMMM"), 13, muted: true));
        foreach (var (name, note) in new[] { ("Messages", "See you at 7 ✦"), ("Music", ""), ("Camera", "") })
        {
            var r = Ui.Row(this, 12);
            var dot = new View(this) { Background = Ui.Rounded(Ui.P.Accent, Ui.Dp(this, 14)) };
            r.AddView(dot, new LinearLayout.LayoutParams(Ui.Dp(this, t.IconSizeDp * 0.7f), Ui.Dp(this, t.IconSizeDp * 0.7f)));
            var c = Ui.Column(this);
            c.AddView(Ui.Text(this, name, 19, medium: true));
            if (note.Length > 0) c.AddView(Ui.Text(this, note, 12, muted: true));
            r.AddView(c);
            pc.AddView(r);
        }
        frame.AddView(pc);
        _body.AddView(frame, new LinearLayout.LayoutParams(-1, Ui.Dp(this, 290)));
        var contrast = Palettes.Contrast(Ui.P.Text, Ui.P.Bg);
        if (contrast < 4.5) Note($"⚠ Text contrast is {contrast:0.0}:1 — below 4.5:1 it can be hard to read.");

        Section("Palette");
        Chips(new[] { ("Warm Linen", t.PaletteId == "warm-linen", (Action)(() => Change(s => s.Theme.PaletteId = "warm-linen"))) }
            .Concat(Palettes.All.Where(p => p.Id != "warm-linen").Select(p => (p.Name, t.PaletteId == p.Id, (Action)(() => Change(s => { s.Theme.PaletteId = p.Id; s.Theme.Motion = p.SuggestedMotion; }))))));
        Section("Day / night");
        Chips(new (string, bool, Action)[]
        {
            ("Follow system", t.FollowSystemNight && !t.ForceNight, () => Change(s => { s.Theme.FollowSystemNight = true; s.Theme.ForceNight = false; })),
            ("Always day", !t.FollowSystemNight && !t.ForceNight, () => Change(s => { s.Theme.FollowSystemNight = false; s.Theme.ForceNight = false; })),
            ("Always night", t.ForceNight, () => Change(s => { s.Theme.ForceNight = true; })),
        });

        Section("Accent colour");
        Chips(new (string, bool, Action)[] { ("Palette default", t.CustomAccent is null, () => Change(s => s.Theme.CustomAccent = null)) }
            .Concat(new[] { ("Steel", "#5B8FA8"), ("Gold", "#C49A6C"), ("Saffron", "#FF9933"), ("Rose", "#D9728C"), ("Mint", "#4FB39A"), ("Violet", "#8C7AE6"), ("Coral", "#F07A5A") }
            .Select(x => (x.Item1, t.CustomAccent == x.Item2, (Action)(() => Change(s => s.Theme.CustomAccent = x.Item2))))));
        var hex = Guards.Field(this, "Custom hex, e.g. #3FA7D6", false, false);
        hex.InputType = Android.Text.InputTypes.ClassText;
        _body.AddView(hex);
        var hexRow = Ui.Row(this, 8);
        hexRow.AddView(Ui.Chip(this, "Set accent", false, () => ApplyHex(hex.Text, (s, v) => s.Theme.CustomAccent = v)));
        hexRow.AddView(Ui.Chip(this, "Set background", false, () => ApplyHex(hex.Text, (s, v) => s.Theme.CustomBackground = v)));
        hexRow.AddView(Ui.Chip(this, "Set text", false, () => ApplyHex(hex.Text, (s, v) => s.Theme.CustomText = v)));
        hexRow.AddView(Ui.Chip(this, "Reset colours", false, () => Change(s => { s.Theme.CustomAccent = s.Theme.CustomBackground = s.Theme.CustomText = null; })));
        var hs = new HorizontalScrollView(this) { HorizontalScrollBarEnabled = false }; hs.AddView(hexRow); _body.AddView(hs);

        Section("Live motion");
        Chips(Enum.GetValues<LiveMotion>().Select(m => (m.ToString(), t.Motion == m, (Action)(() => Change(s => s.Theme.Motion = m)))));
        Slider("Speed", t.MotionSpeed, 0.25f, 3f, v => $"{v:0.00}×", (s, v) => s.Theme.MotionSpeed = v, v => { if (_preview is not null) _preview.Speed = v; });
        Slider("Density", t.MotionDensity, 5, 150, v => $"{(int)v}", (s, v) => s.Theme.MotionDensity = (int)v);
        Slider("Intensity", t.MotionOpacity, 0, 100, v => $"{(int)v}%", (s, v) => s.Theme.MotionOpacity = (int)v, v => { if (_preview is not null) _preview.Opacity = (int)v; });
        Toggle("Reduce motion", "Turns animations off (saves battery)", t.ReduceMotion, (s, v) => s.Theme.ReduceMotion = v);
        Toggle("Show system wallpaper", "Use your wallpaper behind Flowline", t.UseWallpaper, (s, v) => s.Theme.UseWallpaper = v);
        if (t.UseWallpaper) Slider("Wallpaper dim", t.WallpaperDim, 0, 90, v => $"{(int)v}%", (s, v) => s.Theme.WallpaperDim = (int)v);

        Section("Fonts");
        Note("Body text");
        Chips(Ui.FontChoices.Select(f => (f.Name, t.FontId == f.Id, (Action)(() => Change(s => s.Theme.FontId = f.Id)))));
        Note("Clock and headings");
        Chips(Ui.FontChoices.Select(f => (f.Name, t.HeadingFontId == f.Id, (Action)(() => Change(s => s.Theme.HeadingFontId = f.Id)))));
        Slider("Text size", t.TextScale, 0.7f, 1.8f, v => $"{v * 100:0}%", (s, v) => s.Theme.TextScale = v);

        Section("Icons");
        Chips(Enum.GetValues<IconStyle>().Select(i => (i switch { IconStyle.TextOnly => "Text only", IconStyle.Themed => "Themed (Anycon)", _ => i.ToString() }, t.Icons == i, (Action)(() => Change(s => s.Theme.Icons = i)))));
        Slider("Icon size", t.IconSizeDp, 24, 72, v => $"{(int)v} dp", (s, v) => s.Theme.IconSizeDp = (int)v);
        var packs = IconCache.InstalledIconPacks(this);
        Note(packs.Count == 0 ? "No icon packs installed. Any ADW/Nova-compatible pack from the Play Store will show up here." : "Icon pack");
        if (packs.Count > 0)
            Chips(new (string, bool, Action)[] { ("None", t.IconPackPackage is null, () => Change(s => s.Theme.IconPackPackage = null)) }
                .Concat(packs.Select(p => (p.Label, t.IconPackPackage == p.Package, (Action)(() => Change(s => s.Theme.IconPackPackage = p.Package))))));

        Section("Clock");
        Toggle("24-hour clock", "", t.Use24h, (s, v) => s.Theme.Use24h = v);
        Toggle("Show seconds", "", t.ShowClockSeconds, (s, v) => s.Theme.ShowClockSeconds = v);
        _body.AddView(Ui.Button(this, "Reset Theme Studio to Warm Linen", () => Change(s => s.Theme = new ThemeSettings())));
    }

    private void ApplyHex(string? text, Action<LauncherSettings, string> set)
    {
        var v = Palettes.TryParse(text);
        if (v is null) { Ui.Toast(this, "Use #RRGGBB, for example #3FA7D6"); return; }
        Change(s => set(s, "#" + (text ?? "").Trim().TrimStart('#').ToUpperInvariant()));
    }

    private void FocusPage()
    {
        Title("Focus & Usage Breaker");
        var f = S.Focus;
        bool active = f is not null && f.EndsAt > DateTimeOffset.Now;
        Section("Focus session");
        if (active)
        {
            Note($"Focus is on until {f!.EndsAt.ToLocalTime():HH:mm}. {f.BlockedPackages.Count} apps blocked.");
            _body.AddView(Ui.Button(this, "End focus now", () => Guards.RequireUnlock(this, _root, "End focus early", () => Change(s => s.Focus = null))));
        }
        else
        {
            Note("Blocks the apps you choose below until the timer ends.");
            Chips(new[] { 25, 50, 90, 180 }.Select(m => ($"Start {m} min", false, (Action)(() =>
            {
                var blocked = S.UsageRules.Select(r => r.Package).Distinct().ToList();
                if (blocked.Count == 0) { Ui.Toast(this, "First add apps to Usage Breaker (swipe an app left › Usage Breaker)"); return; }
                Change(s => s.Focus = new FocusSession { EndsAt = DateTimeOffset.Now.AddMinutes(m), BlockedPackages = blocked });
            }))));
        }
        Section("Apps with Usage Breaker");
        if (!Guards.HasUsageAccess(this)) Nav("Allow usage access", "Needed to measure today's time per app", () => Open(new Intent(AndroidSettings.ActionUsageAccessSettings)));
        if (S.UsageRules.Count == 0) Note("None yet. On the home screen, swipe an app left and choose Usage Breaker.");
        foreach (var r in S.UsageRules.ToList())
        {
            var label = FlowApp.Instance.Apps.All.FirstOrDefault(a => a.Package == r.Package)?.Label ?? r.Package;
            var used = Guards.UsedToday(this, r.Package);
            Nav(label, $"{(r.Breather ? $"{r.BreatherSeconds}s breather" : "No breather")} · {(r.DailyLimitMinutes > 0 ? $"{r.DailyLimitMinutes} min/day" : "no limit")} · today {Core.Usage.UsageBreaker.Describe(used)}",
                () => Change(s => s.UsageRules.RemoveAll(x => x.Package == r.Package)));
        }
        if (S.UsageRules.Count > 0) Note("Tap an app to remove its rule.");
    }

    private void HiddenPage()
    {
        Title("Hidden apps");
        Note("Hidden apps don't appear in the list or search. Tap one to unhide it.");
        foreach (var k in S.HiddenApps.ToList())
        {
            var app = FlowApp.Instance.Apps.Find(k);
            Nav(app?.Label ?? k, "Tap to unhide", () => Change(s => s.HiddenApps.Remove(k)));
        }
        if (S.HiddenApps.Count == 0) Note("Nothing hidden. Swipe an app left › Hide app.");
    }

    private void SearchPage()
    {
        Title("Search");
        Section("Web search engine");
        Chips(Enum.GetValues<SearchEngine>().Select(e => (e.ToString(), S.Engine == e, (Action)(() => Change(s => s.Engine = e)))));
        Toggle("Search contacts", "Find people by name from the search bar", S.SearchContacts, (s, v) =>
        {
            s.SearchContacts = v;
            if (v && CheckSelfPermission(Android.Manifest.Permission.ReadContacts) != Permission.Granted)
                RequestPermissions(new[] { Android.Manifest.Permission.ReadContacts }, ReqContacts);
        });
        Note("Built in and offline: calculator (12*8, 15% of 200, sqrt(81)), unit converter (5 km to mi, 100 f to c, 2 gb in mb), settings shortcuts and typo-tolerant app search.");
    }

    private void GesturesPage()
    {
        Title("Gestures & home");
        var acts = new[] { ("lock", "Lock screen"), ("notifications", "Notifications"), ("search", "Search"), ("drawer", "All apps"), ("settings", "Settings"), ("none", "Nothing") };
        Section("Double-tap");
        Chips(acts.Select(a => (a.Item2, S.DoubleTapAction == a.Item1, (Action)(() => Change(s => s.DoubleTapAction = a.Item1)))));
        Section("Swipe down");
        Chips(acts.Select(a => (a.Item2, S.SwipeDownAction == a.Item1, (Action)(() => Change(s => s.SwipeDownAction = a.Item1)))));
        Section("Swipe up");
        Chips(acts.Select(a => (a.Item2, S.SwipeUpAction == a.Item1, (Action)(() => Change(s => s.SwipeUpAction = a.Item1)))));
        Section("Home");
        Toggle("Flow AI suggestions", "Learns on this phone which apps you open when, and shows them above your favourites", S.ShowSuggestions, (s, v) => s.ShowSuggestions = v);
        Toggle("Notification previews", "Show the latest message under each favourite", S.ShowNotificationPreviews, (s, v) => s.ShowNotificationPreviews = v);
        Toggle("Headphone-aware", "Move music apps to the top when headphones connect", S.HeadsetMediaApps, (s, v) => s.HeadsetMediaApps = v);
        _body.AddView(Ui.Button(this, "Reset Flow AI learning", () => { FlowApp.Instance.Model.Stats.Clear(); FlowApp.Instance.ScheduleSave(); Ui.Toast(this, "Flow AI reset"); }));
    }

    private void BackupPage()
    {
        Title("Backup & restore");
        Note($"Backups are encrypted with AES-256-GCM using a key derived from your password (PBKDF2-SHA256, {CryptoBox.Iterations:N0} rounds). " +
             (CryptoBox.PqcAvailable ? "This phone also seals them with an ML-DSA-65 post-quantum signature." : "Post-quantum (ML-DSA) sealing is not supported by this phone's crypto library, so it is skipped."));
        var pw = Guards.Field(this, "Backup password (min 8 characters)", false, true);
        _body.AddView(pw);
        _body.AddView(Ui.Button(this, "Create encrypted backup", () =>
        {
            if ((pw.Text ?? "").Length < 8) { Ui.Toast(this, "Use at least 8 characters"); return; }
            _pendingPassword = pw.Text;
            var i = new Intent(Intent.ActionCreateDocument); i.AddCategory(Intent.CategoryOpenable); i.SetType("application/octet-stream");
            i.PutExtra(Intent.ExtraTitle, $"Flowline-backup-{DateTime.Now:yyyyMMdd-HHmm}.flowline");
            StartActivityForResult(i, ReqExport);
        }, primary: true));
        _body.AddView(Ui.Button(this, "Restore from backup", () =>
        {
            if (string.IsNullOrEmpty(pw.Text)) { Ui.Toast(this, "Enter the backup password first"); return; }
            _pendingPassword = pw.Text;
            var i = new Intent(Intent.ActionOpenDocument); i.AddCategory(Intent.CategoryOpenable); i.SetType("*/*");
            StartActivityForResult(i, ReqImport);
        }));
        Note("Includes favourites, folders, hidden and locked apps, names, widgets layout, theme, gestures, Usage Breaker rules and Flow AI learning. Widgets themselves must be re-added after restoring on a new phone.");
    }

    protected override void OnActivityResult(int requestCode, [GeneratedEnum] Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        var uri = data?.Data;
        var pw = _pendingPassword; _pendingPassword = null;
        if (resultCode != Result.Ok || uri is null || pw is null) return;
        _loader.Visibility = ViewStates.Visible;
        var version = PackageManager!.GetPackageInfo(PackageName!, 0)?.VersionName ?? "1";
        Task.Run(() =>
        {
            if (requestCode == ReqExport)
            {
                var bytes = SettingsStore.ExportBackup(S, FlowApp.Instance.Model, pw, version);
                using var os = ContentResolver!.OpenOutputStream(uri, "wt")!;
                os.Write(bytes, 0, bytes.Length);
                return "Backup saved";
            }
            if (requestCode == ReqImport)
            {
                using var ins = ContentResolver!.OpenInputStream(uri)!;
                using var ms = new MemoryStream();
                ins.CopyTo(ms);
                if (ms.Length > 20 * 1024 * 1024) return "File is too large";
                var p = SettingsStore.ImportBackup(ms.ToArray(), pw);
                p.Settings.Widgets.Clear(); // widget ids are per-device
                RunOnUiThread(() => FlowApp.Instance.ReplaceSettings(p.Settings, p.Model));
                return "Restored";
            }
            return "";
        }).ContinueWith(t => RunOnUiThread(() =>
        {
            _loader.Visibility = ViewStates.Gone;
            Ui.Toast(this, t.IsFaulted ? "Wrong password or damaged file" : t.Result);
            if (!t.IsFaulted) Render();
        }));
    }

    private void SecurityPage()
    {
        Title("Security");
        Section("PIN");
        Note(string.IsNullOrEmpty(S.PinHash) ? "No PIN yet. A PIN protects hidden apps, locked apps, focus overrides and ending focus early." : "PIN is set. Fingerprint / face unlock is offered first when available.");
        var pin = Guards.Field(this, "New PIN (4–8 digits)", true, true);
        _body.AddView(pin);
        _body.AddView(Ui.Button(this, string.IsNullOrEmpty(S.PinHash) ? "Set PIN" : "Change PIN", () =>
        {
            var p = pin.Text ?? "";
            if (p.Length < 4 || p.Length > 8 || !p.All(char.IsDigit)) { Ui.Toast(this, "Use 4–8 digits"); return; }
            void Save() { _loader.Visibility = ViewStates.Visible; Task.Run(() => CryptoBox.HashSecret(p)).ContinueWith(h => RunOnUiThread(() => { _loader.Visibility = ViewStates.Gone; Change(s => s.PinHash = h.Result); Ui.Toast(this, "PIN saved"); })); }
            if (string.IsNullOrEmpty(S.PinHash)) Save(); else Guards.RequireUnlock(this, _root, "Change PIN", Save);
        }, primary: true));
        if (!string.IsNullOrEmpty(S.PinHash))
            _body.AddView(Ui.Button(this, "Remove PIN", () => Guards.RequireUnlock(this, _root, "Remove PIN", () => Change(s => { s.PinHash = null; s.LockedApps.Clear(); }))));
        Section("Owner account");
        Note(SuperAdmin.IsConfigured ? "Owner recovery is set up. Use “Forgot PIN?” on any PIN screen." : "Owner recovery is not set up in this build (see README › Owner account).");
        Section("Protection");
        Note("• Settings and Flow AI data are AES-256-GCM encrypted with a key held in the Android Keystore.\n• Backups: AES-256-GCM + PBKDF2, plus ML-DSA post-quantum seal where supported.\n• PIN and owner sign-in lock out after repeated wrong tries.\n• App integrity: " +
             (string.IsNullOrEmpty(Security.IntegrityGuard.Expected) ? "signature check not configured in this build." : "signature verified at every start."));
    }

    private void PermissionsPage()
    {
        Title("Permissions");
        Nav("Default home app", "Make Flowline open when you press Home", () => Open(new Intent(AndroidSettings.ActionHomeSettings)));
        Nav("Notification access " + (FlowNotificationService.IsEnabled(this) ? "✓" : ""), "Previews, badges, direct reply, music card", () => Open(new Intent(AndroidSettings.ActionNotificationListenerSettings)));
        Nav("Usage access " + (Guards.HasUsageAccess(this) ? "✓" : ""), "Usage Breaker and screen time", () => Open(new Intent(AndroidSettings.ActionUsageAccessSettings)));
        Nav("Double-tap to lock " + (FlowAccessibilityService.Current is not null ? "✓" : ""), "Accessibility service used only to lock the screen", () => Open(new Intent(AndroidSettings.ActionAccessibilitySettings)));
    }

    private void AboutPage()
    {
        Title("About");
        var v = PackageManager!.GetPackageInfo(PackageName!, 0)?.VersionName ?? "1.0.0";
        _body.AddView(Ui.Text(this, "Flowline", 40, heading: true));
        Note($"Version {v}\nA calm, one-handed home screen.\n\nCopyright © 2026 Rakesh Kumar. All rights reserved.\n\nFonts: DM Sans, Cormorant Garamond, Poppins, Space Grotesk, Lexend — SIL Open Font License 1.1.");
    }
}
