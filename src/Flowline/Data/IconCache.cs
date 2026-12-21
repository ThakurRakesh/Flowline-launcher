using System.Xml;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Flowline.Core;
using Flowline.UI;

namespace Flowline.Data;

/// <summary>
/// Icon pipeline with an LRU bitmap cache: icon pack → themed (monochrome, Material You style) →
/// circle / squircle mask → original. Supports ADW/Nova-format icon packs (appfilter.xml).
/// </summary>
public sealed class IconCache
{
    private const int Capacity = 400;
    private readonly Context _ctx;
    private readonly Dictionary<string, LinkedListNode<(string Key, Bitmap Bmp)>> _map = new();
    private readonly LinkedList<(string Key, Bitmap Bmp)> _lru = new();
    private readonly object _lock = new();
    private string? _packPkg;
    private Dictionary<string, string> _packMap = new();
    private Resources? _packRes;

    public static IconCache Instance { get; private set; } = null!;
    public IconCache(Context ctx) { _ctx = ctx; Instance = this; }

    public void Clear() { lock (_lock) { _map.Clear(); _lru.Clear(); } }

    public Bitmap? Get(AppEntry app, int sizePx)
    {
        var t = FlowApp.Instance.Settings.Theme;
        if (t.Icons == IconStyle.TextOnly) return null;
        var key = $"{app.Key}|{sizePx}|{t.Icons}|{t.IconPackPackage}|{Ui.P.Accent}";
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var node)) { _lru.Remove(node); _lru.AddFirst(node); return node.Value.Bmp; }
        }
        Bitmap? bmp = null;
        try { bmp = Render(app, sizePx, t); } catch (Exception ex) { FlowApp.Log("Icon", ex); }
        if (bmp is null) return null;
        lock (_lock)
        {
            if (_map.ContainsKey(key)) return bmp;
            _map[key] = _lru.AddFirst((key, bmp));
            while (_lru.Count > Capacity) { var last = _lru.Last!; _lru.RemoveLast(); _map.Remove(last.Value.Key); }
        }
        return bmp;
    }

    private Bitmap? Render(AppEntry app, int size, ThemeSettings t)
    {
        var fromPack = PackIcon(app, t.IconPackPackage);
        if (fromPack is not null) return ToBitmap(fromPack, size, null);

        var info = FlowApp.Instance.Apps.Info(app.Key);
        Drawable? d = null;
        try { d = info?.GetBadgedIcon(0); } catch { }
        d ??= _ctx.PackageManager!.DefaultActivityIcon;
        if (d is null) return null;

        if (t.Icons == IconStyle.Themed && OperatingSystem.IsAndroidVersionAtLeast(33)
            && d is AdaptiveIconDrawable ad && ad.Monochrome is { } mono)
            return Themed(mono, size);
        Android.Graphics.Path? mask = t.Icons switch
        {
            IconStyle.Circle or IconStyle.Themed => CirclePath(size),
            IconStyle.Squircle => SquirclePath(size),
            _ => null
        };
        return ToBitmap(d, size, mask);
    }

    private static Bitmap Themed(Drawable mono, int size)
    {
        var bmp = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!;
        using var c = new Canvas(bmp);
        using var bg = new Paint(PaintFlags.AntiAlias) { Color = Ui.C(Ui.P.Dark ? Mix(Ui.P.Surface, Ui.P.Accent, 0.22) : Mix(Ui.P.Surface, Ui.P.Accent, 0.16)) };
        c.DrawCircle(size / 2f, size / 2f, size / 2f, bg);
        var m = mono.Mutate()!;
        int inset = -size / 6; // adaptive layers have 1/6 padding each side
        m.SetBounds(inset, inset, size - inset, size - inset);
        m.SetTint(Ui.C(Ui.P.Accent));
        m.Draw(c);
        return bmp;
    }

    private static Bitmap ToBitmap(Drawable d, int size, Android.Graphics.Path? mask)
    {
        var bmp = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!;
        using var c = new Canvas(bmp);
        if (mask is not null) c.ClipPath(mask);
        if (d is AdaptiveIconDrawable ad && mask is not null)
        {
            int inset = -size / 6;
            ad.Background?.SetBounds(inset, inset, size - inset, size - inset); ad.Background?.Draw(c);
            ad.Foreground?.SetBounds(inset, inset, size - inset, size - inset); ad.Foreground?.Draw(c);
        }
        else { d.SetBounds(0, 0, size, size); d.Draw(c); }
        return bmp;
    }

    private static Android.Graphics.Path CirclePath(int s)
    {
        var p = new Android.Graphics.Path();
        p.AddCircle(s / 2f, s / 2f, s / 2f, Android.Graphics.Path.Direction.Cw!);
        return p;
    }

    private static Android.Graphics.Path SquirclePath(int s)
    {
        var p = new Android.Graphics.Path();
        float r = s / 2f; const int n = 72;
        for (int i = 0; i <= n; i++)
        {
            double a = 2 * Math.PI * i / n, ca = Math.Cos(a), sa = Math.Sin(a);
            float x = r + r * (float)(Math.Sign(ca) * Math.Pow(Math.Abs(ca), 0.5));
            float y = r + r * (float)(Math.Sign(sa) * Math.Pow(Math.Abs(sa), 0.5));
            if (i == 0) p.MoveTo(x, y); else p.LineTo(x, y);
        }
        p.Close();
        return p;
    }

    private static uint Mix(uint a, uint b, double t)
    {
        uint Ch(int sh) => (uint)Math.Round(((a >> sh) & 0xFF) * (1 - t) + ((b >> sh) & 0xFF) * t) << sh;
        return 0xFF000000 | Ch(16) | Ch(8) | Ch(0);
    }

    // ---------- Icon packs (ADW / Nova appfilter.xml format) ----------
    public static IList<(string Package, string Label)> InstalledIconPacks(Context ctx)
    {
        var pm = ctx.PackageManager!;
        var result = new Dictionary<string, string>();
        foreach (var action in new[] { "org.adw.launcher.THEMES", "com.novalauncher.THEME", "com.gau.go.launcherex.theme" })
        {
            try
            {
                foreach (var r in pm.QueryIntentActivities(new Intent(action), PackageInfoFlags.MatchAll) ?? Array.Empty<ResolveInfo>())
                {
                    var p = r.ActivityInfo?.PackageName;
                    if (p is not null) result[p] = r.LoadLabel(pm)?.ToString() ?? p;
                }
            }
            catch { }
        }
        return result.Select(kv => (kv.Key, kv.Value)).OrderBy(x => x.Value).ToList();
    }

    private Drawable? PackIcon(AppEntry app, string? pkg)
    {
        if (string.IsNullOrEmpty(pkg)) return null;
        if (_packPkg != pkg) LoadPack(pkg);
        if (_packRes is null) return null;
        if (!_packMap.TryGetValue($"{app.Package}/{app.Activity}", out var name)) return null;
        int id = _packRes.GetIdentifier(name, "drawable", pkg);
        if (id == 0) return null;
        try { return _packRes.GetDrawable(id, null); } catch { return null; }
    }

    private void LoadPack(string pkg)
    {
        _packPkg = pkg; _packMap = new(); _packRes = null;
        try
        {
            var pctx = _ctx.CreatePackageContext(pkg, PackageContextFlags.IgnoreSecurity)!;
            _packRes = pctx.Resources!;
            int xmlId = _packRes.GetIdentifier("appfilter", "xml", pkg);
            if (xmlId != 0)
            {
                using var p = _packRes.GetXml(xmlId)!;
                while (p.Read())
                    if (p.NodeType == XmlNodeType.Element && p.Name == "item") Add(p.GetAttribute("component"), p.GetAttribute("drawable"));
            }
            else
            {
                using var s = pctx.Assets!.Open("appfilter.xml");
                using var x = XmlReader.Create(s);
                while (x.ReadToFollowing("item")) Add(x.GetAttribute("component"), x.GetAttribute("drawable"));
            }
        }
        catch (Exception ex) { FlowApp.Log("IconPack", ex); }

        void Add(string? comp, string? drawable)
        {
            if (comp is null || drawable is null) return;
            var i = comp.IndexOf('{'); var j = comp.IndexOf('}');
            if (i < 0 || j <= i) return;
            var cn = comp[(i + 1)..j];
            var slash = cn.IndexOf('/');
            if (slash > 0 && cn[(slash + 1)..].StartsWith('.')) cn = cn[..slash] + "/" + cn[..slash] + cn[(slash + 1)..];
            _packMap[cn] = drawable;
        }
    }
}
