using Android.Content;
using Android.Content.PM;
using Android.OS;
using Flowline.Core;

namespace Flowline.Data;

/// <summary>Installed apps across the personal and work profiles via LauncherApps, kept fresh by package callbacks.</summary>
public sealed class AppRepository
{
    private readonly Context _ctx;
    private readonly LauncherApps _la;
    private readonly UserManager _um;
    private readonly Dictionary<string, (LauncherActivityInfo Info, UserHandle User)> _infos = new();
    private List<AppEntry> _apps = new();
    private readonly object _lock = new();
    public event Action? Changed;
    public bool Loaded { get; private set; }

    public AppRepository(Context ctx)
    {
        _ctx = ctx;
        _la = (LauncherApps)ctx.GetSystemService(Context.LauncherAppsService)!;
        _um = (UserManager)ctx.GetSystemService(Context.UserService)!;
        _la.RegisterCallback(new Callback(this));
    }

    public IReadOnlyList<AppEntry> All { get { lock (_lock) return _apps; } }

    public void Reload()
    {
        var list = new List<AppEntry>();
        var infos = new Dictionary<string, (LauncherActivityInfo, UserHandle)>();
        foreach (var user in _um.UserProfiles ?? (IList<UserHandle>)Array.Empty<UserHandle>())
        {
            long serial = _um.GetSerialNumberForUser(user);
            IList<LauncherActivityInfo>? acts = null;
            try { acts = _la.GetActivityList(null, user); } catch (Exception ex) { FlowApp.Log("GetActivityList", ex); }
            foreach (var a in acts ?? Array.Empty<LauncherActivityInfo>())
            {
                var cn = a.ComponentName!;
                if (cn.PackageName == _ctx.PackageName) continue;
                var key = AppEntry.MakeKey(cn.PackageName!, cn.ClassName!, serial);
                var label = a.Label?.ToString() ?? cn.PackageName!;
                if (serial != 0) label += " ·W";
                list.Add(new AppEntry(key, label, cn.PackageName!, cn.ClassName!, serial, CategoryOf(a.ApplicationInfo)));
                infos[key] = (a, user);
            }
        }
        list.Sort((x, y) => string.Compare(x.Label, y.Label, StringComparison.CurrentCultureIgnoreCase));
        lock (_lock) { _apps = list; _infos.Clear(); foreach (var kv in infos) _infos[kv.Key] = kv.Value; }
        Loaded = true;
        Changed?.Invoke();
    }

    public AppEntry? Find(string? key) { if (key is null) return null; lock (_lock) return _apps.FirstOrDefault(a => a.Key == key); }

    public string DisplayLabel(AppEntry a) =>
        FlowApp.Instance.Settings.RenamedApps.TryGetValue(a.Key, out var n) && !string.IsNullOrWhiteSpace(n) ? n : a.Label;

    public LauncherActivityInfo? Info(string key) { lock (_lock) return _infos.TryGetValue(key, out var v) ? v.Info : null; }
    public UserHandle? User(string key) { lock (_lock) return _infos.TryGetValue(key, out var v) ? v.User : null; }

    public bool Launch(AppEntry a, Android.Graphics.Rect? bounds = null)
    {
        try
        {
            var user = User(a.Key) ?? Process.MyUserHandle();
            _la.StartMainActivity(new ComponentName(a.Package, a.Activity), user, bounds, null);
            return true;
        }
        catch (Exception ex) { FlowApp.Log("Launch", ex); return false; }
    }

    public IList<ShortcutInfo> Shortcuts(AppEntry a)
    {
        try
        {
            if (!_la.HasShortcutHostPermission) return Array.Empty<ShortcutInfo>();
            var q = new LauncherApps.ShortcutQuery();
            q.SetPackage(a.Package);
            q.SetQueryFlags(LauncherAppsShortcutQueryFlags.MatchDynamic | LauncherAppsShortcutQueryFlags.MatchManifest | LauncherAppsShortcutQueryFlags.MatchPinned);
            var res = _la.GetShortcuts(q, User(a.Key) ?? Process.MyUserHandle());
            return res?.Take(5).ToList() ?? (IList<ShortcutInfo>)Array.Empty<ShortcutInfo>();
        }
        catch (Exception ex) { FlowApp.Log("Shortcuts", ex); return Array.Empty<ShortcutInfo>(); }
    }

    public void StartShortcut(ShortcutInfo s)
    {
        try { _la.StartShortcut(s, null, null); } catch (Exception ex) { FlowApp.Log("StartShortcut", ex); }
    }

    public Android.Graphics.Drawables.Drawable? ShortcutIcon(ShortcutInfo s)
    {
        try { return _la.GetShortcutIconDrawable(s, (int)_ctx.Resources!.DisplayMetrics!.DensityDpi); } catch { return null; }
    }

    public void OpenAppInfo(AppEntry a)
    {
        try { _la.StartAppDetailsActivity(new ComponentName(a.Package, a.Activity), User(a.Key) ?? Process.MyUserHandle(), null, null); }
        catch (Exception ex) { FlowApp.Log("AppInfo", ex); }
    }

    private static string CategoryOf(ApplicationInfo? ai)
    {
        if (ai is null) return "Other";
        return ai.Category switch
        {
            ApplicationCategories.Game => "Games",
            ApplicationCategories.Audio => "Music & Audio",
            ApplicationCategories.Video => "Video",
            ApplicationCategories.Image => "Photos",
            ApplicationCategories.Social => "Social",
            ApplicationCategories.News => "News",
            ApplicationCategories.Maps => "Travel & Maps",
            ApplicationCategories.Productivity => "Productivity",
            _ => (ai.Flags & ApplicationInfoFlags.System) != 0 ? "System" : "Other",
        };
    }

    private sealed class Callback(AppRepository repo) : LauncherApps.Callback
    {
        private void Refresh() => Task.Run(() => { try { repo.Reload(); } catch (Exception ex) { FlowApp.Log("Reload", ex); } });
        public override void OnPackageAdded(string? packageName, UserHandle? user) => Refresh();
        public override void OnPackageChanged(string? packageName, UserHandle? user) => Refresh();
        public override void OnPackageRemoved(string? packageName, UserHandle? user) => Refresh();
        public override void OnPackagesAvailable(string[]? packageNames, UserHandle? user, bool replacing) => Refresh();
        public override void OnPackagesUnavailable(string[]? packageNames, UserHandle? user, bool replacing) => Refresh();
    }
}
