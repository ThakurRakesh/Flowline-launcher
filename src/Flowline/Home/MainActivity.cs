using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Media;
using Android.OS;
using Android.Provider;
using Android.Runtime;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using Flowline.Core;
using Flowline.Core.Ai;
using Flowline.Core.Search;
using Flowline.Core.Usage;
using Flowline.Data;
using Flowline.Security;
using Flowline.Services;
using Flowline.UI;
using MediaController = Android.Media.Session.MediaController;

namespace Flowline.Home;

[Activity(Label = "Flowline", MainLauncher = true, Theme = "@android:style/Theme.DeviceDefault.Light.NoActionBar", Exported = true, LaunchMode = LaunchMode.SingleTask,
    StateNotNeeded = true, ClearTaskOnLaunch = true, ExcludeFromRecents = true,
    WindowSoftInputMode = SoftInput.AdjustResize, ScreenOrientation = ScreenOrientation.FullUser,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Density)]
[IntentFilter(new[] { Intent.ActionMain }, Categories = new[] { Intent.CategoryHome, Intent.CategoryDefault, Intent.CategoryLauncher })]
public sealed partial class MainActivity : Activity
{
    public const string ActionManageWidgets = "com.thakurrakesh.flowline.MANAGE_WIDGETS";
    private FrameLayout _root = null!;
    private LiveBackgroundView _bg = null!;
    private LinearLayout _favs = null!, _suggest = null!, _media = null!, _widgets = null!, _searchResults = null!;
    private ScrollView _favScroll = null!;
    private TextView _clock = null!, _date = null!;
    private FrameLayout _drawer = null!, _search = null!, _loader = null!;
    private ListView _drawerList = null!;
    private DrawerAdapter _drawerAdapter = null!;
    private WaveAlphabetView _alpha = null!;
    private EditText _searchBox = null!;
    private WidgetController? _widgetCtl;
    private bool _uiReady;
    private GestureDetector _gestures = null!;
    private readonly Handler _ui = new(Looper.MainLooper!);
    private bool _headphones, _showHidden, _downOnRow;
    private string _themeStamp = "";
    private AudioDeviceCallback? _audioCb;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _ = new IconCache(this);
        try { BuildUi(); _uiReady = true; }
        catch (Exception ex)
        {
            FlowApp.Log("BuildUi", ex);
            // Safe fallback: never leave the user without a home screen. Reset the theme and try once more.
            try { FlowApp.Instance.Settings.Theme = new ThemeSettings(); BuildUi(); _uiReady = true; }
            catch (Exception ex2) { FlowApp.Log("BuildUi fallback", ex2); ShowMinimalHome(); return; }
        }

        if (!IntegrityGuard.IsTrusted(this)) { ShowTampered(); return; }

        // first launch (or a new notice version): the copyright screen covers the home screen until Accept
        if (Flowline.Core.Legal.CopyrightNotice.MustShow(FlowApp.Instance.Settings.AcceptedCopyrightVersion)) Ui.Safe(ShowCopyright);

        ShowLoader("Loading your apps…");
        Task.Run(() =>
        {
            try { FlowApp.Instance.Apps.Reload(); } catch (Exception ex) { FlowApp.Log("Load", ex); }
        }).ContinueWith(_ => RunOnUiThread(() =>
        {
            HideLoader();
            SeedFavoritesIfEmpty();
            RefreshAll();
            // onboarding waits until the copyright notice is accepted
            if (!FlowApp.Instance.Settings.OnboardingDone) { if (_copyright is null) Onboarding(); else _afterCopyright = Onboarding; }
            if (Intent?.Action == ActionManageWidgets) _widgetCtl?.ShowManager(GoHome);
        }));

        FlowApp.Instance.Apps.Changed += OnAppsChanged;
        FlowNotificationService.Changed += OnNotifs;
        FlowApp.Instance.SettingsChanged += OnSettingsChanged;
        RegisterAudio();
    }

    protected override void OnDestroy()
    {
        FlowApp.Instance.Apps.Changed -= OnAppsChanged;
        FlowNotificationService.Changed -= OnNotifs;
        FlowApp.Instance.SettingsChanged -= OnSettingsChanged;
        try { if (_audioCb is not null) ((AudioManager)GetSystemService(AudioService)!).UnregisterAudioDeviceCallback(_audioCb); } catch { }
        _ui.RemoveCallbacksAndMessages(null);
        base.OnDestroy();
    }

    private void OnAppsChanged() => RunOnUiThread(() => { if (_uiReady) Ui.Safe(RefreshAll); });
    private void OnNotifs() => RunOnUiThread(() => { if (_uiReady) Ui.Safe(() => { RefreshFavorites(); RefreshMedia(); }); });
    private void OnSettingsChanged() => RunOnUiThread(() => { if (!_uiReady) return; if (ThemeStamp() != _themeStamp) Recreate(); else Ui.Safe(RefreshAll); });

    protected override void OnStart() { base.OnStart(); _widgetCtl?.Start(); }
    protected override void OnStop() { base.OnStop(); _widgetCtl?.Stop(); }

    protected override void OnResume()
    {
        base.OnResume();
        if (!_uiReady) return;
        if (ThemeStamp() != _themeStamp) { Recreate(); return; }
        Ui.Safe(TickClock);
        Ui.Safe(RefreshMedia);
        Ui.Safe(RefreshSuggestions);
        _bg.Visibility = ViewStates.Visible;
    }

    protected override void OnPause() { base.OnPause(); _ui.RemoveCallbacksAndMessages(null); }

    /// <summary>Home pressed while already home: close everything and go back to the top.</summary>
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        if (!_uiReady) return;
        if (intent?.Action == ActionManageWidgets) { Sheet.CloseAll(); _widgetCtl?.ShowManager(GoHome); return; }
        GoHome();
    }

    private void GoHome()
    {
        Sheet.CloseAll(); HideSearch(); HideDrawer();
        _favScroll.SmoothScrollTo(0, 0);
    }

    /// <summary>The phone's Back button never exits or crashes the launcher: it steps back one layer.</summary>
#pragma warning disable CS0672, CA1422
    public override void OnBackPressed()
    {
        if (!_uiReady) return;
        if (_copyright is not null) return; // Back stays on the copyright screen
        if (Sheet.CloseTop()) return;
        if (_search.Visibility == ViewStates.Visible) { HideSearch(); return; }
        if (_drawer.Visibility == ViewStates.Visible) { HideDrawer(); return; }
        // Already at home root: stay here.
    }
#pragma warning restore CS0672, CA1422

    protected override void OnActivityResult(int requestCode, [GeneratedEnum] Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        Ui.Safe(() => _widgetCtl?.OnActivityResult(requestCode, resultCode));
    }

    private static string ThemeStamp()
    {
        var t = FlowApp.Instance.Settings.Theme;
        return string.Join('|', t.PaletteId, t.ForceNight, t.FollowSystemNight, t.CustomAccent, t.CustomBackground, t.CustomText, t.FontId, t.HeadingFontId,
            t.TextScale, t.Icons, t.IconPackPackage, t.IconSizeDp, t.Motion, t.MotionSpeed, t.MotionDensity, t.MotionOpacity, t.UseWallpaper, t.WallpaperDim, t.ReduceMotion);
    }

    // ===================================================================== UI
    private void BuildUi()
    {
        Ui.Refresh(this);
        IconCache.Instance.Clear();
        _themeStamp = ThemeStamp();
        var t = FlowApp.Instance.Settings.Theme;
        if (t.UseWallpaper) Window!.AddFlags(WindowManagerFlags.ShowWallpaper); else Window!.ClearFlags(WindowManagerFlags.ShowWallpaper);
        WindowCompat.EdgeToEdge(Window, Ui.P.Dark);

        _root = new FrameLayout(this);
        _bg = new LiveBackgroundView(this);
        _bg.Apply(t);
        if (t.UseWallpaper) _bg.SetBackgroundColor(Ui.C(0xFF000000, (int)(t.WallpaperDim * 2.55)));
        _root.AddView(_bg, Match());

        var content = Ui.Column(this);
        content.SetPadding(Ui.Dp(this, 4), 0, Ui.Dp(this, 4), 0);

        // Header: clock + date
        var header = Ui.Column(this);
        header.SetPadding(Ui.Dp(this, 20), Ui.Dp(this, 18), Ui.Dp(this, 48), Ui.Dp(this, 8));
        _clock = Ui.Text(this, "", 58, heading: true);
        _date = Ui.Text(this, "", 15, muted: true);
        Ui.Clickable(_clock, () => Start(new Intent(AlarmClock.ActionShowAlarms)));
        Ui.Clickable(_date, () => Start(new Intent(Intent.ActionView, Android.Net.Uri.Parse($"content://com.android.calendar/time/{Java.Lang.JavaSystem.CurrentTimeMillis()}"))));
        header.AddView(_clock); header.AddView(_date);
        content.AddView(header);

        _widgets = Ui.Column(this);
        _widgets.SetPadding(Ui.Dp(this, 12), 0, Ui.Dp(this, 44), Ui.Dp(this, 6));
        content.AddView(_widgets);
        _widgetCtl = new WidgetController(this, _root, _widgets);

        _media = Ui.Column(this);
        _media.Visibility = ViewStates.Gone;
        content.AddView(_media, new LinearLayout.LayoutParams(-1, -2) { LeftMargin = Ui.Dp(this, 14), RightMargin = Ui.Dp(this, 48), BottomMargin = Ui.Dp(this, 6) });

        _suggest = Ui.Row(this, 10);
        _suggest.SetPadding(Ui.Dp(this, 20), Ui.Dp(this, 4), Ui.Dp(this, 48), Ui.Dp(this, 4));
        content.AddView(_suggest);

        _favScroll = new ScrollView(this) { VerticalScrollBarEnabled = false, OverScrollMode = OverScrollMode.Never };
        _favs = Ui.Column(this);
        _favs.SetPadding(0, Ui.Dp(this, 4), Ui.Dp(this, 36), Ui.Dp(this, 8));
        _favScroll.AddView(_favs);
        content.AddView(_favScroll, new LinearLayout.LayoutParams(-1, 0, 1));

        // Search pill
        var pill = Ui.Row(this, 10);
        pill.SetPadding(Ui.Dp(this, 18), Ui.Dp(this, 13), Ui.Dp(this, 18), Ui.Dp(this, 13));
        pill.Background = Ui.Ripple(Ui.Rounded(Ui.P.Surface, Ui.Dp(this, 26), Ui.P.Border, Ui.Dp(this, 1)), Ui.P.Accent);
        pill.AddView(Ui.Text(this, "⌕", 18, muted: true));
        pill.AddView(Ui.Text(this, "Search apps, contacts, maths, web", 15, muted: true), new LinearLayout.LayoutParams(0, -2, 1));
        var gear = Ui.Text(this, "⚙", 18, muted: true);
        Ui.Clickable(gear, OpenSettings);
        pill.AddView(gear);
        Ui.Clickable(pill, ShowSearch);
        content.AddView(pill, new LinearLayout.LayoutParams(-1, -2) { LeftMargin = Ui.Dp(this, 14), RightMargin = Ui.Dp(this, 14), BottomMargin = Ui.Dp(this, 10), TopMargin = Ui.Dp(this, 4) });

        _root.AddView(content, Match());

        // Drawer (all apps) + wave alphabet
        _drawer = new FrameLayout(this) { Visibility = ViewStates.Gone };
        _drawer.SetBackgroundColor(Ui.C(Ui.P.Bg));
        _drawerList = new ListView(this) { Divider = null, VerticalScrollBarEnabled = false, FastScrollEnabled = false };
        _drawerList.SetPadding(0, Ui.Dp(this, 8), Ui.Dp(this, 40), Ui.Dp(this, 24));
        _drawerList.SetClipToPadding(true);
        _drawerAdapter = new DrawerAdapter(this);
        _drawerList.Adapter = _drawerAdapter;
        _drawer.AddView(_drawerList, Match());
        _root.AddView(_drawer, Match());

        _alpha = new WaveAlphabetView(this);
        _alpha.SetPadding(0, Ui.Dp(this, 120), 0, Ui.Dp(this, 90));
        _alpha.DragStarted += ShowDrawer;
        _alpha.LetterSelected += l => { int pos = _drawerAdapter.PositionOf(l); if (pos >= 0) _drawerList.SetSelectionFromTop(pos, 0); };
        _root.AddView(_alpha, new FrameLayout.LayoutParams(Ui.Dp(this, 40), -1, GravityFlags.End));

        // Search overlay
        _search = new FrameLayout(this) { Visibility = ViewStates.Gone };
        _search.SetBackgroundColor(Ui.C(Ui.P.Bg));
        var sCol = Ui.Column(this, 8);
        sCol.SetPadding(Ui.Dp(this, 16), Ui.Dp(this, 16), Ui.Dp(this, 16), Ui.Dp(this, 8));
        var sTop = Ui.Row(this, 8);
        var sBack = Ui.Text(this, "‹ Back", 15, medium: true); sBack.SetTextColor(Ui.C(Ui.P.Accent));
        sBack.SetPadding(Ui.Dp(this, 4), Ui.Dp(this, 12), Ui.Dp(this, 8), Ui.Dp(this, 12));
        Ui.Clickable(sBack, HideSearch);
        _searchBox = Guards.Field(this, "Search apps, contacts, 12*8, 5 km to mi…", numeric: false, password: false);
        _searchBox.InputType = InputTypes.ClassText | InputTypes.TextFlagNoSuggestions;
        _searchBox.ImeOptions = ImeAction.Go;
        _searchBox.TextChanged += (_, _) => RunSearch();
        _searchBox.EditorAction += (_, e) => { if (e.ActionId == ImeAction.Go) { OpenFirstResult(); e.Handled = true; } };
        var sHome = Ui.Text(this, "⌂", 20, medium: true); sHome.SetTextColor(Ui.C(Ui.P.Accent));
        sHome.SetPadding(Ui.Dp(this, 8), Ui.Dp(this, 10), Ui.Dp(this, 4), Ui.Dp(this, 10));
        Ui.Clickable(sHome, GoHome);
        sTop.AddView(sBack); sTop.AddView(_searchBox, new LinearLayout.LayoutParams(0, -2, 1)); sTop.AddView(sHome);
        sCol.AddView(sTop);
        var sScroll = new ScrollView(this);
        _searchResults = Ui.Column(this, 4);
        sScroll.AddView(_searchResults);
        sCol.AddView(sScroll, new LinearLayout.LayoutParams(-1, 0, 1));
        _search.AddView(sCol, Match());
        _root.AddView(_search, Match());

        // Loader overlay
        _loader = new FrameLayout(this) { Visibility = ViewStates.Gone, Clickable = true };
        _loader.SetBackgroundColor(Ui.C(Ui.P.Bg, 200));
        var lc = Ui.Column(this, 12); lc.SetGravity(GravityFlags.Center);
        lc.AddView(new ProgressBar(this) { Indeterminate = true });
        lc.AddView(Ui.Text(this, "", 15, muted: true));
        _loader.AddView(lc, new FrameLayout.LayoutParams(-2, -2, GravityFlags.Center));
        _root.AddView(_loader, Match());

        _root.SetOnApplyWindowInsetsListener(new InsetsListener(content, _drawerList, sCol));
        SetContentView(_root);
        _gestures = new GestureDetector(this, new HomeGestures(this));
    }

    private static FrameLayout.LayoutParams Match() => new(-1, -1);

    public override bool DispatchTouchEvent(MotionEvent? ev)
    {
        if (ev is not null && !Sheet.AnyOpen && _drawer.Visibility != ViewStates.Visible && _search.Visibility != ViewStates.Visible)
        {
            if (ev.ActionMasked == MotionEventActions.Down) _downOnRow = HitsInteractive(ev);
            try { _gestures.OnTouchEvent(ev); } catch { }
        }
        try { return base.DispatchTouchEvent(ev); } catch (Exception ex) { FlowApp.Log("Touch", ex); return true; }
    }

    private bool HitsInteractive(MotionEvent ev)
    {
        bool Inside(View v)
        {
            if (v.Visibility != ViewStates.Visible) return false;
            var loc = new int[2]; v.GetLocationOnScreen(loc);
            return ev.RawX >= loc[0] && ev.RawX <= loc[0] + v.Width && ev.RawY >= loc[1] && ev.RawY <= loc[1] + v.Height;
        }
        for (int i = 0; i < _favs.ChildCount; i++) if (Inside(_favs.GetChildAt(i)!)) return true;
        return Inside(_widgets) || Inside(_media) || Inside(_suggest) || Inside(_alpha) || Inside(_clock) || Inside(_date);
    }

    private sealed class HomeGestures(MainActivity a) : GestureDetector.SimpleOnGestureListener
    {
        public override bool OnDown(MotionEvent e) => true;
        public override bool OnDoubleTap(MotionEvent e) { if (!a._downOnRow) a.DoAction(FlowApp.Instance.Settings.DoubleTapAction); return true; }
        public override void OnLongPress(MotionEvent e) { if (!a._downOnRow) a.HomeMenu(); }
        public override bool OnFling(MotionEvent? e1, MotionEvent e2, float vx, float vy)
        {
            if (e1 is null || Math.Abs(vy) < Math.Abs(vx) * 1.4f || Math.Abs(vy) < 1200) return false;
            if (vy > 0 && a._favScroll.ScrollY == 0) a.DoAction(FlowApp.Instance.Settings.SwipeDownAction);
            else if (vy < 0 && !a._favScroll.CanScrollVertically(1)) a.DoAction(FlowApp.Instance.Settings.SwipeUpAction);
            return true;
        }
    }

    private sealed class InsetsListener(View content, View list, View search) : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
        {
            var bars = WindowCompat.Bars(insets);
            content.SetPadding(content.PaddingLeft, bars.T, content.PaddingRight, bars.B);
            list.SetPadding(list.PaddingLeft, bars.T + 16, list.PaddingRight, bars.B + 24);
            search.SetPadding(search.PaddingLeft, bars.T + 16, search.PaddingRight, bars.B + 8);
            return insets;
        }
    }

    // ===================================================================== Actions
    private void DoAction(string action)
    {
        switch (action)
        {
            case "notifications": ExpandNotifications(); break;
            case "search": ShowSearch(); break;
            case "drawer": ShowDrawer(); break;
            case "lock":
                if (!FlowAccessibilityService.LockScreen() && !FlowLockAdmin.LockNow(this))
                {
                    var s = Sheet.Show(_root, "Double-tap to lock", GoHome);
                    s.Body.AddView(Ui.Text(this, "Allow Flowline to lock the screen. It asks only for the screen-lock permission and can't do anything else.", 14, muted: true));
                    s.Body.AddView(Ui.Button(this, "Allow screen lock", () => { s.Close(); Start(FlowLockAdmin.EnableIntent(this)); }, primary: true));
                }
                break;
            case "settings": OpenSettings(); break;
        }
    }

    private void ExpandNotifications()
    {
        try
        {
            var sb = GetSystemService("statusbar");
            var cls = Java.Lang.Class.ForName("android.app.StatusBarManager");
            cls.GetMethod("expandNotificationsPanel")!.Invoke(sb);
        }
        catch (Exception ex) { FlowApp.Log("Expand", ex); }
    }

    private void HomeMenu()
    {
        var s = Sheet.Show(_root, "Home");
        s.Item("Widgets", () => { s.Close(); _widgetCtl?.ShowManager(GoHome); }, "Add, reorder, resize, remove");
        s.Item("Theme Studio", () => { s.Close(); OpenSettings("theme"); }, "Live themes, colours, fonts, icons");
        s.Item("Wallpaper", () => { s.Close(); Start(Intent.CreateChooser(new Intent(Intent.ActionSetWallpaper), "Wallpaper")); });
        s.Item("Flowline settings", () => { s.Close(); OpenSettings(); });
    }

    private void OpenSettings() => OpenSettings(null);
    private void OpenSettings(string? page)
    {
        var i = new Intent(this, typeof(SettingsActivity));
        if (page is not null) i.PutExtra("page", page);
        Start(i);
    }

    private void Start(Intent i)
    {
        try { StartActivity(i); } catch (Exception ex) { FlowApp.Log("Start", ex); Ui.Toast(this, "No app can open this"); }
    }

    public void LaunchApp(AppEntry app, View? from = null)
    {
        var s = FlowApp.Instance.Settings;
        void Open()
        {
            Android.Graphics.Rect? r = null;
            if (from is not null) { var loc = new int[2]; from.GetLocationOnScreen(loc); r = new(loc[0], loc[1], loc[0] + from.Width, loc[1] + from.Height); }
            if (FlowApp.Instance.Apps.Launch(app, r))
            {
                var bm = (BatteryManager?)GetSystemService(BatteryService);
                FlowApp.Instance.Model.RecordLaunch(app.Key, new UsageContext(DateTimeOffset.Now, _headphones, bm?.IsCharging ?? false));
                FlowApp.Instance.ScheduleSave();
            }
            else Ui.Toast(this, "Couldn't open " + app.Label);
        }
        void CheckUsage()
        {
            var used = Guards.UsedToday(this, app.Package);
            var verdict = UsageBreaker.Check(s, app.Package, used, DateTimeOffset.Now);
            if (verdict == LaunchVerdict.Allow) Open();
            else Guards.Breather(this, _root, app, verdict, used, Open);
        }
        if (s.LockedApps.Contains(app.Key)) Guards.RequireUnlock(this, _root, $"Open {app.Label}", CheckUsage);
        else CheckUsage();
    }

    // ===================================================================== Clock / header
    private void TickClock()
    {
        var t = FlowApp.Instance.Settings.Theme;
        var now = DateTime.Now;
        _clock.Text = now.ToString(t.Use24h ? (t.ShowClockSeconds ? "HH:mm:ss" : "HH:mm") : (t.ShowClockSeconds ? "h:mm:ss" : "h:mm"));
        var bm = (BatteryManager?)GetSystemService(BatteryService);
        int batt = bm?.GetIntProperty((int)BatteryProperty.Capacity) ?? -1;
        _date.Text = now.ToString("dddd, d MMMM") + (batt > 0 ? $"  ·  {batt}%" + (bm!.IsCharging ? " ⚡" : "") : "");
        int delay = t.ShowClockSeconds ? 1000 - now.Millisecond : (60 - now.Second) * 1000;
        _ui.PostDelayed(TickClock, Math.Max(200, delay));
    }

    // ===================================================================== Data → views
    private void RefreshAll()
    {
        if (!_uiReady || !FlowApp.Instance.Apps.Loaded) return;
        RefreshFavorites();
        RefreshSuggestions();
        RefreshMedia();
        Ui.Safe(() => _widgetCtl?.Rebuild());
        _drawerAdapter.Rebuild(_showHidden);
        _alpha.SetLetters(VisibleApps().Select(a => a.SectionLetter));
    }

    private IEnumerable<AppEntry> VisibleApps()
    {
        var hidden = FlowApp.Instance.Settings.HiddenApps;
        return FlowApp.Instance.Apps.All.Where(a => _showHidden || !hidden.Contains(a.Key));
    }

    private void RefreshFavorites()
    {
        _favs.RemoveAllViews();
        var repo = FlowApp.Instance.Apps;
        var favs = FlowApp.Instance.Settings.Favorites;
        // Headset-aware: when headphones are connected, music apps float to the top (Niagara-style).
        var ordered = favs.ToList();
        if (_headphones && FlowApp.Instance.Settings.HeadsetMediaApps)
            ordered = ordered.OrderByDescending(f => f.AppKey is not null && repo.Find(f.AppKey)?.Category == "Music & Audio").ToList();
        foreach (var f in ordered)
        {
            var row = new AppRowView(this, large: true);
            if (f.IsFolder) row.BindFolder(f);
            else if (repo.Find(f.AppKey) is { } app) row.BindApp(app, showPreview: true);
            else continue;
            WireRow(row, f);
            _favs.AddView(row);
        }
        if (_favs.ChildCount == 0)
        {
            var hint = Ui.Text(this, "Swipe the letters on the right to find an app, then swipe it left to add it here.", 15, muted: true);
            hint.SetPadding(Ui.Dp(this, 20), Ui.Dp(this, 16), Ui.Dp(this, 20), 0);
            _favs.AddView(hint);
        }
    }

    private void WireRow(AppRowView row, FavoriteItem? fav)
    {
        row.Tapped += r =>
        {
            if (r.Folder is { } folder) ShowFolder(folder);
            else if (r.App is { } a) LaunchApp(a, r);
        };
        row.SwipedRight += r => { if (r.App is { } a) ShowAppPopup(a); else if (r.Folder is { } f) ShowFolder(f); };
        row.SwipedLeft += r => { if (r.App is { } a) ShowAppActions(a); else if (r.Folder is { } f) ShowFolderActions(f); };
        row.LongPressed += r => { if (r.App is { } a) ShowAppActions(a); else if (r.Folder is { } f) ShowFolderActions(f); };
    }

    private void RefreshSuggestions()
    {
        _suggest.RemoveAllViews();
        var s = FlowApp.Instance.Settings;
        if (!s.ShowSuggestions || !FlowApp.Instance.Apps.Loaded) { _suggest.Visibility = ViewStates.Gone; return; }
        var favKeys = s.Favorites.Where(f => f.AppKey is not null).Select(f => f.AppKey!).ToHashSet();
        var bm = (BatteryManager?)GetSystemService(BatteryService);
        var ctx = new UsageContext(DateTimeOffset.Now, _headphones, bm?.IsCharging ?? false);
        var cands = VisibleApps().Where(a => !favKeys.Contains(a.Key)).Select(a => a.Key);
        var keys = FlowApp.Instance.Model.Suggest(cands, ctx, 5);
        if (keys.Count == 0) { _suggest.Visibility = ViewStates.Gone; return; }
        _suggest.Visibility = ViewStates.Visible;
        var tag = Ui.Text(this, "✦", 14); tag.SetTextColor(Ui.C(Ui.P.Accent));
        _suggest.AddView(tag);
        int size = Ui.Dp(this, 34);
        foreach (var k in keys)
        {
            var app = FlowApp.Instance.Apps.Find(k);
            if (app is null) continue;
            var iv = new ImageView(this) { ContentDescription = app.Label };
            iv.SetPadding(Ui.Dp(this, 2), Ui.Dp(this, 2), Ui.Dp(this, 2), Ui.Dp(this, 2));
            Ui.Clickable(iv, () => LaunchApp(app, iv));
            iv.LongClick += (_, _) => ShowAppActions(app);
            Task.Run(() => IconCache.Instance.Get(app, size)).ContinueWith(r => { if (r.Result is { } b) iv.Post(() => iv.SetImageBitmap(b)); });
            _suggest.AddView(iv, new LinearLayout.LayoutParams(size + Ui.Dp(this, 4), size + Ui.Dp(this, 4)));
        }
    }

    private void RefreshMedia()
    {
        _media.RemoveAllViews();
        var sessions = FlowNotificationService.MediaSessions(this);
        var mc = sessions.FirstOrDefault(m => m.PlaybackState?.State == Android.Media.Session.PlaybackStateCode.Playing) ?? sessions.FirstOrDefault();
        if (mc?.Metadata is null) { _media.Visibility = ViewStates.Gone; return; }
        _media.Visibility = ViewStates.Visible;
        _media.Background = Ui.Rounded(Ui.P.Surface, Ui.Dp(this, 20), Ui.P.Border, Ui.Dp(this, 1));
        _media.SetPadding(Ui.Dp(this, 16), Ui.Dp(this, 12), Ui.Dp(this, 16), Ui.Dp(this, 12));
        var title = mc.Metadata.GetString(MediaMetadata.MetadataKeyTitle) ?? "";
        var artist = mc.Metadata.GetString(MediaMetadata.MetadataKeyArtist) ?? AppLabel(mc.PackageName);
        var row = Ui.Row(this, 6);
        var info = Ui.Column(this);
        var tt = Ui.Text(this, title, 16, medium: true); tt.SetSingleLine(true); tt.Ellipsize = TextUtils.TruncateAt.End;
        var at = Ui.Text(this, artist, 13, muted: true); at.SetSingleLine(true); at.Ellipsize = TextUtils.TruncateAt.End;
        info.AddView(tt); info.AddView(at);
        Ui.Clickable(info, () => { var li = PackageManager!.GetLaunchIntentForPackage(mc.PackageName ?? ""); if (li is not null) Start(li); });
        row.AddView(info, new LinearLayout.LayoutParams(0, -2, 1));
        bool playing = mc.PlaybackState?.State == Android.Media.Session.PlaybackStateCode.Playing;
        var tc = mc.GetTransportControls();
        row.AddView(MediaBtn("⏮", () => tc.SkipToPrevious()));
        row.AddView(MediaBtn(playing ? "⏸" : "▶", () => { if (playing) tc.Pause(); else tc.Play(); _ui.PostDelayed(RefreshMedia, 300); }));
        row.AddView(MediaBtn("⏭", () => tc.SkipToNext()));
        _media.AddView(row);
    }

    private TextView MediaBtn(string glyph, Action a)
    {
        var t = Ui.Text(this, glyph, 22); t.SetTextColor(Ui.C(Ui.P.Accent));
        t.SetPadding(Ui.Dp(this, 10), Ui.Dp(this, 6), Ui.Dp(this, 10), Ui.Dp(this, 6));
        return Ui.Clickable(t, a);
    }

    private string AppLabel(string? pkg)
    {
        try { return pkg is null ? "" : PackageManager!.GetApplicationLabel(PackageManager.GetApplicationInfo(pkg, 0)) ?? pkg; } catch { return pkg ?? ""; }
    }

    private void RegisterAudio()
    {
        try
        {
            var am = (AudioManager)GetSystemService(AudioService)!;
            _audioCb = new AudioCb(this);
            am.RegisterAudioDeviceCallback(_audioCb, _ui);
        }
        catch (Exception ex) { FlowApp.Log("Audio", ex); }
    }

    private void UpdateHeadphones()
    {
        var am = (AudioManager)GetSystemService(AudioService)!;
        bool hp = am.GetDevices(GetDevicesTargets.Outputs)?.Any(d => d.Type is AudioDeviceType.WiredHeadphones or AudioDeviceType.WiredHeadset
            or AudioDeviceType.BluetoothA2dp or AudioDeviceType.UsbHeadset || (int)d.Type == 26 /* BLE headset */) ?? false;
        if (hp != _headphones) { _headphones = hp; RefreshFavorites(); RefreshSuggestions(); }
    }

    private sealed class AudioCb(MainActivity a) : AudioDeviceCallback
    {
        public override void OnAudioDevicesAdded(AudioDeviceInfo[]? addedDevices) => Ui.Safe(a.UpdateHeadphones);
        public override void OnAudioDevicesRemoved(AudioDeviceInfo[]? removedDevices) => Ui.Safe(a.UpdateHeadphones);
    }

    // ===================================================================== Drawer
    private void ShowDrawer()
    {
        if (_drawer.Visibility == ViewStates.Visible) return;
        _drawerAdapter.Rebuild(_showHidden);
        _drawer.Visibility = ViewStates.Visible;
        _drawer.Alpha = 0; _drawer.Animate()!.Alpha(1).SetDuration(150).Start();
    }

    private void HideDrawer() => _drawer.Visibility = ViewStates.Gone;

    private sealed class DrawerAdapter(MainActivity a) : BaseAdapter
    {
        private List<object> _items = new(); // string = header, AppEntry = row
        private readonly Dictionary<string, int> _sections = new();

        public void Rebuild(bool showHidden)
        {
            var apps = a.VisibleApps().ToList();
            _items = new(); _sections.Clear();
            _items.Add("__top");
            if (FlowApp.Instance.Settings.GroupDrawerByCategory)
            {
                foreach (var g in apps.GroupBy(x => x.Category).OrderBy(g => g.Key))
                {
                    _items.Add(g.Key);
                    foreach (var app in g) { _sections.TryAdd(app.SectionLetter.ToString(), _items.Count); _items.Add(app); }
                }
            }
            else
            {
                foreach (var g in apps.GroupBy(x => x.SectionLetter))
                {
                    _sections[g.Key.ToString()] = _items.Count;
                    _items.Add(g.Key.ToString());
                    _items.AddRange(g);
                }
            }
            NotifyDataSetChanged();
        }

        public int PositionOf(string letter) => _sections.TryGetValue(letter, out var p) ? p : -1;
        public override int Count => _items.Count;
        public override Java.Lang.Object? GetItem(int position) => null;
        public override long GetItemId(int position) => position;
        public override int ViewTypeCount => 3;
        public override int GetItemViewType(int position) => _items[position] is AppEntry ? 0 : (_items[position] as string == "__top" ? 2 : 1);

        public override View GetView(int position, View? convertView, ViewGroup? parent)
        {
            var item = _items[position];
            if (item is AppEntry app)
            {
                var row = convertView as AppRowView;
                if (row is null) { row = new AppRowView(a, large: false); a.WireRow(row, null); }
                row.BindApp(app, showPreview: false);
                row.Alpha = FlowApp.Instance.Settings.HiddenApps.Contains(app.Key) ? 0.5f : 1f;
                return row;
            }
            if ((string)item == "__top")
            {
                var top = Ui.Row(a, 8);
                top.SetPadding(Ui.Dp(a, 16), Ui.Dp(a, 4), Ui.Dp(a, 16), Ui.Dp(a, 8));
                top.AddView(Ui.Chip(a, "‹ Back", false, a.HideDrawer));
                top.AddView(Ui.Chip(a, "⌂ Home", false, a.GoHome));
                top.AddView(Ui.Chip(a, a._showHidden ? "Hide hidden" : "Show hidden", a._showHidden, () =>
                {
                    if (a._showHidden) { a._showHidden = false; a.RefreshAll(); }
                    else Guards.RequireUnlock(a, a._root, "Show hidden apps", () => { a._showHidden = true; a.RefreshAll(); });
                }));
                top.AddView(Ui.Chip(a, FlowApp.Instance.Settings.GroupDrawerByCategory ? "A–Z" : "Categories", false,
                    () => FlowApp.Instance.UpdateSettings(s => s.GroupDrawerByCategory = !s.GroupDrawerByCategory)));
                var hs = new HorizontalScrollView(a) { HorizontalScrollBarEnabled = false };
                hs.AddView(top);
                return hs;
            }
            var tv = convertView as TextView ?? Ui.Text(a, "", 13, muted: true, medium: true);
            tv.Text = (string)item;
            tv.SetTextColor(Ui.C(Ui.P.Accent));
            tv.SetPadding(Ui.Dp(a, 22), Ui.Dp(a, 14), 0, Ui.Dp(a, 4));
            return tv;
        }
    }

    // ===================================================================== Search
    private void ShowSearch()
    {
        _search.Visibility = ViewStates.Visible;
        _searchBox.Text = "";
        RunSearch();
        _searchBox.RequestFocus();
        ((InputMethodManager)GetSystemService(InputMethodService)!).ShowSoftInput(_searchBox, ShowFlags.Implicit);
    }

    private void HideSearch()
    {
        if (_search.Visibility != ViewStates.Visible) return;
        ((InputMethodManager)GetSystemService(InputMethodService)!).HideSoftInputFromWindow(_searchBox.WindowToken, 0);
        _search.Visibility = ViewStates.Gone;
    }

    private Action? _firstResult;

    private void RunSearch()
    {
        _searchResults.RemoveAllViews();
        _firstResult = null;
        var q = _searchBox.Text?.Trim() ?? "";
        if (q.Length == 0)
        {
            Header("Suggested by Flow AI");
            var bm = (BatteryManager?)GetSystemService(BatteryService);
            foreach (var k in FlowApp.Instance.Model.Suggest(VisibleApps().Select(a => a.Key), new UsageContext(DateTimeOffset.Now, _headphones, bm?.IsCharging ?? false), 6))
                if (FlowApp.Instance.Apps.Find(k) is { } app) AddAppResult(app);
            return;
        }

        if (Calculator.TryEvaluate(q, out var v))
        {
            var ans = Calculator.Format(v);
            AddResult("= " + ans, "Calculator · tap to copy", () => Copy(ans));
        }
        if (UnitConverter.TryConvert(q, out var conv)) AddResult("= " + conv, "Unit converter · tap to copy", () => Copy(conv));

        var apps = FuzzyMatcher.Rank(VisibleApps(), a => FlowApp.Instance.Apps.DisplayLabel(a), q, 8).ToList();
        if (apps.Count > 0) { Header("Apps"); foreach (var a in apps) AddAppResult(a); }

        // Settings shortcuts
        var settingsHits = new[] { ("Wi-Fi", Settings.ActionWifiSettings), ("Bluetooth", Settings.ActionBluetoothSettings), ("Battery", Intent.ActionPowerUsageSummary),
            ("Display", Settings.ActionDisplaySettings), ("Sound", Settings.ActionSoundSettings), ("Flowline settings", "flowline") }
            .Where(x => FuzzyMatcher.Score(x.Item1, q) >= 600).ToList();
        if (settingsHits.Count > 0)
        {
            Header("Settings");
            foreach (var (name, action) in settingsHits)
                AddResult(name, "System setting", () => { if (action == "flowline") OpenSettings(); else Start(new Intent(action)); });
        }

        if (FlowApp.Instance.Settings.SearchContacts && CheckSelfPermission(Android.Manifest.Permission.ReadContacts) == Permission.Granted && q.Length >= 2)
        {
            var contacts = QueryContacts(q);
            if (contacts.Count > 0)
            {
                Header("Contacts");
                foreach (var (id, name, lookup) in contacts)
                    AddResult(name, "Contact", () => Start(new Intent(Intent.ActionView, ContactsContract.Contacts.GetLookupUri(id, lookup))));
            }
        }

        Header("Web");
        AddResult($"Search “{q}”", FlowApp.Instance.Settings.Engine.ToString(), () => Start(new Intent(Intent.ActionView, Android.Net.Uri.Parse(WebUrl(q)))));
    }

    private List<(long Id, string Name, string Lookup)> QueryContacts(string q)
    {
        var list = new List<(long, string, string)>();
        try
        {
            using var cur = ContentResolver!.Query(ContactsContract.Contacts.ContentUri!,
                new[] { "_id", "display_name", "lookup" }, "display_name LIKE ?", new[] { "%" + q + "%" }, "display_name LIMIT 6");
            while (cur is not null && cur.MoveToNext()) list.Add((cur.GetLong(0), cur.GetString(1) ?? "", cur.GetString(2) ?? ""));
        }
        catch (Exception ex) { FlowApp.Log("Contacts", ex); }
        return list;
    }

    private static string WebUrl(string q)
    {
        var e = Uri.EscapeDataString(q);
        return FlowApp.Instance.Settings.Engine switch
        {
            SearchEngine.Google => $"https://www.google.com/search?q={e}",
            SearchEngine.Bing => $"https://www.bing.com/search?q={e}",
            SearchEngine.Brave => $"https://search.brave.com/search?q={e}",
            SearchEngine.Startpage => $"https://www.startpage.com/do/search?q={e}",
            _ => $"https://duckduckgo.com/?q={e}",
        };
    }

    private void Copy(string text)
    {
        var cm = (Android.Content.ClipboardManager)GetSystemService(ClipboardService)!;
        cm.PrimaryClip = ClipData.NewPlainText("Flowline", text);
        Ui.Toast(this, "Copied " + text);
    }

    private void OpenFirstResult() => Ui.Safe(() => _firstResult?.Invoke());

    private void Header(string t)
    {
        var tv = Ui.Text(this, t.ToUpperInvariant(), 12, muted: true, medium: true);
        tv.LetterSpacing = 0.08f;
        tv.SetPadding(Ui.Dp(this, 6), Ui.Dp(this, 12), 0, Ui.Dp(this, 2));
        _searchResults.AddView(tv);
    }

    private void AddAppResult(AppEntry app)
    {
        var row = new AppRowView(this, large: false);
        row.BindApp(app, showPreview: true);
        WireRow(row, null);
        _searchResults.AddView(row);
        _firstResult ??= () => LaunchApp(app, row);
    }

    private void AddResult(string title, string sub, Action a)
    {
        var col = Ui.Column(this);
        col.SetPadding(Ui.Dp(this, 16), Ui.Dp(this, 10), Ui.Dp(this, 16), Ui.Dp(this, 10));
        col.Background = Ui.Ripple(Ui.Rounded(Ui.P.Surface, Ui.Dp(this, 16)), Ui.P.Accent);
        col.AddView(Ui.Text(this, title, 18, medium: true));
        col.AddView(Ui.Text(this, sub, 12, muted: true));
        Ui.Clickable(col, a);
        _searchResults.AddView(col);
        _firstResult ??= a;
    }

    // ===================================================================== Pop-ups
    private void ShowAppPopup(AppEntry app)
    {
        var s = Sheet.Show(_root, FlowApp.Instance.Apps.DisplayLabel(app), GoHome);
        var notifs = FlowNotificationService.For(app.Package);
        if (notifs.Count > 0)
        {
            s.Section("Notifications");
            foreach (var n in notifs.Take(5))
            {
                var card = Ui.Column(this, 6);
                card.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 10), Ui.Dp(this, 12), Ui.Dp(this, 10));
                card.Background = Ui.Rounded(Ui.P.Bg, Ui.Dp(this, 14));
                card.AddView(Ui.Text(this, n.Title, 15, medium: true));
                card.AddView(Ui.Text(this, n.Text, 14, muted: true));
                var actions = Ui.Row(this, 8);
                if (n.Content is not null) actions.AddView(Ui.Chip(this, "Open", false, () => { try { n.Content.Send(); } catch { } s.Close(); }));
                if (n.ReplyAction is not null)
                {
                    actions.AddView(Ui.Chip(this, "Reply", false, () =>
                    {
                        var input = Guards.Field(this, "Reply…", false, false);
                        input.InputType = InputTypes.ClassText | InputTypes.TextFlagCapSentences;
                        card.AddView(input);
                        card.AddView(Ui.Button(this, "Send", () =>
                        {
                            if (FlowNotificationService.Reply(this, n, input.Text ?? "")) { Ui.Toast(this, "Sent"); s.Close(); }
                            else Ui.Toast(this, "Couldn't send");
                        }, primary: true));
                        input.RequestFocus();
                    }));
                }
                if (n.Clearable) actions.AddView(Ui.Chip(this, "Dismiss", false, () => { FlowNotificationService.Dismiss(n); card.Visibility = ViewStates.Gone; }));
                card.AddView(actions);
                s.Body.AddView(card);
            }
        }
        else if (FlowNotificationService.Available && !FlowNotificationService.IsEnabled(this))
            s.Item("Show notifications here", () => { s.Close(); Start(new Intent(Settings.ActionNotificationListenerSettings)); }, "Allow notification access for previews and replies");

        var shortcuts = FlowApp.Instance.Apps.Shortcuts(app);
        if (shortcuts.Count > 0)
        {
            s.Section("Shortcuts");
            foreach (var sc in shortcuts) s.Item(sc.ShortLabel?.ToString() ?? "Shortcut", () => { s.Close(); FlowApp.Instance.Apps.StartShortcut(sc); });
        }
        s.Section("Quick");
        s.Item("Open " + app.Label, () => { s.Close(); LaunchApp(app); });
        s.Item("More actions", () => { s.Close(); ShowAppActions(app); });
    }

    private void ShowAppActions(AppEntry app)
    {
        var st = FlowApp.Instance.Settings;
        var s = Sheet.Show(_root, FlowApp.Instance.Apps.DisplayLabel(app), GoHome);
        bool isFav = st.Favorites.Any(f => f.AppKey == app.Key);
        s.Item(isFav ? "Remove from home" : "Add to home", () =>
        {
            s.Close();
            FlowApp.Instance.UpdateSettings(x =>
            {
                if (isFav) x.Favorites.RemoveAll(f => f.AppKey == app.Key);
                else x.Favorites.Add(new FavoriteItem { AppKey = app.Key });
            });
        });
        if (isFav)
        {
            s.Item("Move up", () => MoveFav(app.Key, -1));
            s.Item("Move down", () => MoveFav(app.Key, +1));
        }
        s.Item("Add to a pop-up folder", () => { s.Close(); PickFolder(app); });
        s.Item("Rename", () => { s.Close(); Rename(app); });
        bool hidden = st.HiddenApps.Contains(app.Key);
        s.Item(hidden ? "Unhide" : "Hide app", () => { s.Close(); FlowApp.Instance.UpdateSettings(x => { if (hidden) x.HiddenApps.Remove(app.Key); else x.HiddenApps.Add(app.Key); }); });
        bool locked = st.LockedApps.Contains(app.Key);
        s.Item(locked ? "Unlock app" : "Lock with PIN / fingerprint", () =>
        {
            s.Close();
            if (string.IsNullOrEmpty(st.PinHash)) { Ui.Toast(this, "Set a PIN in Settings › Security first"); return; }
            Guards.RequireUnlock(this, _root, locked ? "Remove lock" : "Add lock", () =>
                FlowApp.Instance.UpdateSettings(x => { if (locked) x.LockedApps.Remove(app.Key); else x.LockedApps.Add(app.Key); }));
        });
        s.Item("Usage Breaker", () => { s.Close(); UsageRuleSheet(app); }, "Breather pause and daily limit");
        s.Item("App info", () => { s.Close(); FlowApp.Instance.Apps.OpenAppInfo(app); });
        s.Item("Uninstall", () => { s.Close(); Start(new Intent(Intent.ActionDelete, Android.Net.Uri.Parse("package:" + app.Package))); });
    }

    private void MoveFav(string key, int dir) => FlowApp.Instance.UpdateSettings(x =>
    {
        int i = x.Favorites.FindIndex(f => f.AppKey == key), j = i + dir;
        if (i >= 0 && j >= 0 && j < x.Favorites.Count) (x.Favorites[i], x.Favorites[j]) = (x.Favorites[j], x.Favorites[i]);
    });

    private void Rename(AppEntry app)
    {
        var s = Sheet.Show(_root, "Rename", GoHome);
        var f = Guards.Field(this, app.Label, false, false);
        f.InputType = InputTypes.ClassText | InputTypes.TextFlagCapWords;
        f.Text = FlowApp.Instance.Apps.DisplayLabel(app);
        s.Body.AddView(f);
        s.Body.AddView(Ui.Button(this, "Save", () => { s.Close(); FlowApp.Instance.UpdateSettings(x => x.RenamedApps[app.Key] = f.Text?.Trim() ?? ""); }, primary: true));
        s.Body.AddView(Ui.Button(this, "Reset to original", () => { s.Close(); FlowApp.Instance.UpdateSettings(x => x.RenamedApps.Remove(app.Key)); }));
    }

    private void UsageRuleSheet(AppEntry app)
    {
        var s = Sheet.Show(_root, "Usage Breaker · " + app.Label, GoHome);
        if (!Guards.HasUsageAccess(this))
            s.Item("Allow usage access", () => { s.Close(); Start(new Intent(Settings.ActionUsageAccessSettings)); }, "Needed to count today's screen time");
        var rule = FlowApp.Instance.Settings.UsageRules.FirstOrDefault(r => r.Package == app.Package);
        s.Body.AddView(Ui.Text(this, $"Today: {UsageBreaker.Describe(Guards.UsedToday(this, app.Package))}", 15, muted: true));
        s.Section("Breather pause before opening");
        var strip = Ui.ChipStrip(this, out var row);
        foreach (var secs in new[] { 0, 3, 5, 10, 20 })
            row.AddView(Ui.Chip(this, secs == 0 ? "Off" : $"{secs}s", (rule?.Breather ?? false) ? rule!.BreatherSeconds == secs : secs == 0, () =>
            {
                Upsert(app.Package, r => { r.Breather = secs > 0; if (secs > 0) r.BreatherSeconds = secs; });
                s.Close(); UsageRuleSheet(app);
            }));
        s.Body.AddView(strip);
        s.Section("Daily limit");
        var strip2 = Ui.ChipStrip(this, out var row2);
        foreach (var mins in new[] { 0, 15, 30, 60, 120 })
            row2.AddView(Ui.Chip(this, mins == 0 ? "None" : $"{mins} min", (rule?.DailyLimitMinutes ?? 0) == mins, () =>
            {
                Upsert(app.Package, r => r.DailyLimitMinutes = mins);
                s.Close(); UsageRuleSheet(app);
            }));
        s.Body.AddView(strip2);
    }

    private static void Upsert(string pkg, Action<UsageRule> a) => FlowApp.Instance.UpdateSettings(x =>
    {
        var r = x.UsageRules.FirstOrDefault(u => u.Package == pkg);
        if (r is null) { r = new UsageRule { Package = pkg, Breather = false }; x.UsageRules.Add(r); }
        a(r);
        if (!r.Breather && r.DailyLimitMinutes == 0) x.UsageRules.Remove(r);
    });

    private void PickFolder(AppEntry app)
    {
        var s = Sheet.Show(_root, "Add to folder", GoHome);
        foreach (var f in FlowApp.Instance.Settings.Favorites.Where(f => f.IsFolder))
            s.Item(f.FolderName!, () => { s.Close(); FlowApp.Instance.UpdateSettings(x => { var t = x.Favorites.First(y => y.Id == f.Id); if (!t.FolderApps.Contains(app.Key)) t.FolderApps.Add(app.Key); }); });
        var name = Guards.Field(this, "New folder name", false, false);
        name.InputType = InputTypes.ClassText | InputTypes.TextFlagCapWords;
        s.Body.AddView(name);
        s.Body.AddView(Ui.Button(this, "Create folder", () =>
        {
            var n = string.IsNullOrWhiteSpace(name.Text) ? "Folder" : name.Text!.Trim();
            s.Close();
            FlowApp.Instance.UpdateSettings(x => x.Favorites.Add(new FavoriteItem { FolderName = n, FolderApps = { app.Key } }));
        }, primary: true));
    }

    private void ShowFolder(FavoriteItem folder)
    {
        var s = Sheet.Show(_root, folder.FolderName ?? "Folder", GoHome);
        foreach (var k in folder.FolderApps)
        {
            if (FlowApp.Instance.Apps.Find(k) is not { } app) continue;
            var row = new AppRowView(this, large: false);
            row.BindApp(app, showPreview: true);
            row.Tapped += r => { s.Close(); LaunchApp(app, r); };
            row.SwipedRight += _ => { s.Close(); ShowAppPopup(app); };
            row.SwipedLeft += _ => { s.Close(); ShowAppActions(app); };
            row.LongPressed += _ => { s.Close(); ShowAppActions(app); };
            s.Body.AddView(row);
        }
    }

    private void ShowFolderActions(FavoriteItem folder)
    {
        var s = Sheet.Show(_root, folder.FolderName ?? "Folder", GoHome);
        s.Item("Open", () => { s.Close(); ShowFolder(folder); });
        foreach (var k in folder.FolderApps.ToList())
            if (FlowApp.Instance.Apps.Find(k) is { } app)
                s.Item("Remove " + app.Label, () => { s.Close(); FlowApp.Instance.UpdateSettings(x => x.Favorites.First(f => f.Id == folder.Id).FolderApps.Remove(k)); });
        s.Item("Delete folder", () => { s.Close(); FlowApp.Instance.UpdateSettings(x => x.Favorites.RemoveAll(f => f.Id == folder.Id)); });
    }

    // ===================================================================== First run, loader, tamper
    private void SeedFavoritesIfEmpty()
    {
        var st = FlowApp.Instance.Settings;
        if (st.OnboardingDone || st.Favorites.Count > 0) return;
        string[] wanted = { "dialer", "messag", "whatsapp", "camera", "chrome", "browser", "maps", "youtube", "gmail", "photos" };
        var picks = new List<string>();
        foreach (var w in wanted)
        {
            var app = FlowApp.Instance.Apps.All.FirstOrDefault(a => (a.Package.Contains(w) || a.Label.Contains(w, StringComparison.OrdinalIgnoreCase)) && !picks.Contains(a.Key));
            if (app is not null) picks.Add(app.Key);
            if (picks.Count >= 6) break;
        }
        FlowApp.Instance.UpdateSettings(x => x.Favorites.AddRange(picks.Select(k => new FavoriteItem { AppKey = k })));
    }

    private void Onboarding()
    {
        var s = Sheet.Show(_root, "Welcome to Flowline");
        s.Body.AddView(Ui.Text(this, "A calm, one-handed home screen. Three quick steps:", 15, muted: true));
        s.Item("1 · Make Flowline your home screen", () => RequestHomeRole(), "So the Home button opens Flowline");
        if (FlowNotificationService.Available)
            s.Item("2 · Allow notification access", () => Start(new Intent(Settings.ActionNotificationListenerSettings)), "Previews, badges, replies and the music card");
        s.Item((FlowNotificationService.Available ? "3" : "2") + " · Allow usage access (optional)", () => Start(new Intent(Settings.ActionUsageAccessSettings)), "For Usage Breaker and screen time");
        s.Body.AddView(Ui.Button(this, "Done", () => { FlowApp.Instance.UpdateSettings(x => x.OnboardingDone = true); s.Close(); }, primary: true));
        s.Closed += () => FlowApp.Instance.UpdateSettings(x => x.OnboardingDone = true);
    }

    public void RequestHomeRole()
    {
        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                var rm = (Android.App.Roles.RoleManager)GetSystemService(RoleService)!;
                if (rm.IsRoleAvailable(Android.App.Roles.RoleManager.RoleHome) && !rm.IsRoleHeld(Android.App.Roles.RoleManager.RoleHome))
                { StartActivityForResult(rm.CreateRequestRoleIntent(Android.App.Roles.RoleManager.RoleHome), 7201); return; }
            }
            Start(new Intent(Settings.ActionHomeSettings));
        }
        catch (Exception ex) { FlowApp.Log("Role", ex); Start(new Intent(Settings.ActionHomeSettings)); }
    }

    private void ShowLoader(string msg)
    {
        ((TextView)((LinearLayout)_loader.GetChildAt(0)!).GetChildAt(1)!).Text = msg;
        _loader.Visibility = ViewStates.Visible;
    }

    private void HideLoader() => _loader.Visibility = ViewStates.Gone;

    /// <summary>Last-resort screen: plain text list of apps, so the phone is always usable.</summary>
    private void ShowMinimalHome()
    {
        var list = new ListView(this);
        var apps = FlowApp.Instance.Apps.All.ToList();
        if (apps.Count == 0) { try { FlowApp.Instance.Apps.Reload(); apps = FlowApp.Instance.Apps.All.ToList(); } catch { } }
        list.Adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleListItem1, apps.Select(a => a.Label).ToList());
        list.ItemClick += (_, e) => Ui.Safe(() => FlowApp.Instance.Apps.Launch(apps[e.Position]));
        SetContentView(list);
    }

    private void ShowTampered()
    {
        var s = Sheet.Show(_root, "This copy was modified");
        s.Body.AddView(Ui.Text(this, "Flowline's signature does not match the official build, so it will not run. Please install Flowline from the official source.", 15, muted: true));
        s.Body.AddView(Ui.Button(this, "Exit", () => { Start(new Intent(Settings.ActionHomeSettings)); FinishAndRemoveTask(); }, primary: true));
    }
}
