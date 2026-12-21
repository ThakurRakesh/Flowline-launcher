using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using Flowline.Core;
using Flowline.UI;

namespace Flowline.Home;

/// <summary>
/// Widget management: in-house picker with previews, bind/configure flow, swipeable widget stack
/// or column layout, reorder, resize and remove — all from the home screen.
/// </summary>
public sealed class WidgetController
{
    public const int RequestBind = 7101, RequestConfigure = 7102;
    private readonly Activity _act;
    private readonly FrameLayout _overlay;
    private readonly LinearLayout _container;
    private readonly AppWidgetHost _host;
    private readonly AppWidgetManager _mgr;
    private int _pendingId = -1;
    private AppWidgetProviderInfo? _pendingInfo;

    public WidgetController(Activity act, FrameLayout overlay, LinearLayout container)
    {
        _act = act; _overlay = overlay; _container = container;
        _host = new AppWidgetHost(act, 0x464C);
        _mgr = AppWidgetManager.GetInstance(act)!;
    }

    public void Start() { try { _host.StartListening(); } catch (Exception ex) { FlowApp.Log("WidgetStart", ex); } }
    public void Stop() { try { _host.StopListening(); } catch (Exception ex) { FlowApp.Log("WidgetStop", ex); } }

    private List<WidgetSlot> Slots => FlowApp.Instance.Settings.Widgets.OrderBy(w => w.Order).ToList();

    public void Rebuild()
    {
        _container.RemoveAllViews();
        var slots = Slots;
        if (slots.Count == 0) { _container.Visibility = ViewStates.Gone; return; }
        _container.Visibility = ViewStates.Visible;
        var views = new List<(View View, int H)>();
        foreach (var s in slots)
        {
            var info = _mgr.GetAppWidgetInfo(s.WidgetId);
            if (info is null) continue;
            try
            {
                var hv = _host.CreateView(_act, s.WidgetId, info)!;
                hv.SetAppWidget(s.WidgetId, info);
                views.Add((hv, Ui.Dp(_act, s.HeightDp)));
            }
            catch (Exception ex) { FlowApp.Log("CreateView", ex); }
        }
        if (views.Count == 0) { _container.Visibility = ViewStates.Gone; return; }

        if (FlowApp.Instance.Settings.WidgetsAsStack && views.Count > 1)
        {
            int h = views.Max(v => v.H);
            var pager = new HorizontalScrollView(_act) { HorizontalScrollBarEnabled = false };
            var row = new LinearLayout(_act) { Orientation = Android.Widget.Orientation.Horizontal };
            pager.AddView(row);
            int w = _act.Resources!.DisplayMetrics!.WidthPixels - Ui.Dp(_act, 32);
            foreach (var (v, _) in views) row.AddView(Wrap(v), new LinearLayout.LayoutParams(w, h) { RightMargin = Ui.Dp(_act, 8) });
            var dots = Ui.Text(_act, "", 12, muted: true);
            dots.Gravity = GravityFlags.Center;
            void UpdateDots(int i) => dots.Text = string.Join(" ", Enumerable.Range(0, views.Count).Select(k => k == i ? "●" : "○"));
            UpdateDots(0);
            pager.Touch += (_, e) =>
            {
                e.Handled = false;
                if (e.Event?.ActionMasked is MotionEventActions.Up or MotionEventActions.Cancel)
                {
                    pager.Post(() =>
                    {
                        int page = (int)Math.Round(pager.ScrollX / (double)(w + Ui.Dp(_act, 8)));
                        page = Math.Clamp(page, 0, views.Count - 1);
                        pager.SmoothScrollTo(page * (w + Ui.Dp(_act, 8)), 0);
                        UpdateDots(page);
                    });
                }
            };
            _container.AddView(pager, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, h));
            _container.AddView(dots);
        }
        else
        {
            foreach (var (v, h) in views)
                _container.AddView(Wrap(v), new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, h) { BottomMargin = Ui.Dp(_act, 8) });
        }
    }

    private View Wrap(View v)
    {
        var f = new FrameLayout(_act) { ClipToOutline = true };
        f.Background = Ui.Rounded(Ui.P.Surface, Ui.Dp(_act, 20), Ui.P.Border, 1);
        f.AddView(v, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        return f;
    }

    // ---------------- Manager ----------------
    public void ShowManager(Action goHome)
    {
        var s = Sheet.Show(_overlay, "Widgets", goHome);
        var mode = Ui.Row(_act, 8);
        mode.AddView(Ui.Chip(_act, "Swipe stack", FlowApp.Instance.Settings.WidgetsAsStack, () => { Set(x => x.WidgetsAsStack = true); s.Close(); ShowManager(goHome); }));
        mode.AddView(Ui.Chip(_act, "Column", !FlowApp.Instance.Settings.WidgetsAsStack, () => { Set(x => x.WidgetsAsStack = false); s.Close(); ShowManager(goHome); }));
        s.Body.AddView(mode);
        s.Body.AddView(Ui.Button(_act, "＋  Add widget", () => { s.Close(); ShowPicker(goHome); }, primary: true));

        var slots = Slots;
        if (slots.Count == 0) s.Body.AddView(Ui.Text(_act, "No widgets yet. Add a clock, calendar, weather or notes widget to the top of your home screen.", 14, muted: true));
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            var info = _mgr.GetAppWidgetInfo(slot.WidgetId);
            var name = info?.LoadLabel(_act.PackageManager) ?? "Widget";
            s.Section($"{i + 1}. {name} · {slot.HeightDp} dp");
            var r = Ui.Row(_act, 6);
            r.AddView(Ui.Chip(_act, "▲", false, () => { Move(slot, -1); s.Close(); ShowManager(goHome); }));
            r.AddView(Ui.Chip(_act, "▼", false, () => { Move(slot, +1); s.Close(); ShowManager(goHome); }));
            r.AddView(Ui.Chip(_act, "− Smaller", false, () => { Resize(slot, -40); s.Close(); ShowManager(goHome); }));
            r.AddView(Ui.Chip(_act, "＋ Taller", false, () => { Resize(slot, +40); s.Close(); ShowManager(goHome); }));
            r.AddView(Ui.Chip(_act, "Remove", false, () => { Remove(slot); s.Close(); ShowManager(goHome); }));
            var strip = new HorizontalScrollView(_act) { HorizontalScrollBarEnabled = false };
            strip.AddView(r);
            s.Body.AddView(strip);
        }
    }

    private void Set(Action<LauncherSettings> a) { FlowApp.Instance.UpdateSettings(a); Rebuild(); }

    private void Move(WidgetSlot slot, int dir)
    {
        Set(st =>
        {
            var list = st.Widgets.OrderBy(w => w.Order).ToList();
            int i = list.FindIndex(w => w.WidgetId == slot.WidgetId), j = i + dir;
            if (i < 0 || j < 0 || j >= list.Count) return;
            (list[i], list[j]) = (list[j], list[i]);
            for (int k = 0; k < list.Count; k++) list[k].Order = k;
        });
    }

    private void Resize(WidgetSlot slot, int delta) =>
        Set(st => { var w = st.Widgets.FirstOrDefault(x => x.WidgetId == slot.WidgetId); if (w is not null) w.HeightDp += delta; });

    private void Remove(WidgetSlot slot)
    {
        try { _host.DeleteAppWidgetId(slot.WidgetId); } catch { }
        Set(st => st.Widgets.RemoveAll(x => x.WidgetId == slot.WidgetId));
    }

    // ---------------- Picker ----------------
    public void ShowPicker(Action goHome)
    {
        var s = Sheet.Show(_overlay, "Add a widget", goHome);
        var providers = (_mgr.InstalledProviders ?? (IList<AppWidgetProviderInfo>)Array.Empty<AppWidgetProviderInfo>())
            .GroupBy(p => p.Provider?.PackageName ?? "")
            .OrderBy(g => AppLabel(g.Key));
        foreach (var g in providers)
        {
            s.Section(AppLabel(g.Key));
            foreach (var p in g)
            {
                var label = p.LoadLabel(_act.PackageManager) ?? "Widget";
                var size = $"{Math.Max(1, p.MinWidth / 70)}×{Math.Max(1, p.MinHeight / 70)}";
                s.Item(label, () => { s.Close(); Add(p); }, size);
            }
        }
    }

    private string AppLabel(string pkg)
    {
        try { return _act.PackageManager!.GetApplicationLabel(_act.PackageManager.GetApplicationInfo(pkg, 0)) ?? pkg; }
        catch { return pkg; }
    }

    private void Add(AppWidgetProviderInfo info)
    {
        int id = _host.AllocateAppWidgetId();
        _pendingId = id; _pendingInfo = info;
        bool allowed = false;
        try { allowed = _mgr.BindAppWidgetIdIfAllowed(id, info.Provider); } catch (Exception ex) { FlowApp.Log("Bind", ex); }
        if (allowed) Configure();
        else
        {
            var i = new Intent(AppWidgetManager.ActionAppwidgetBind);
            i.PutExtra(AppWidgetManager.ExtraAppwidgetId, id);
            i.PutExtra(AppWidgetManager.ExtraAppwidgetProvider, info.Provider);
            _act.StartActivityForResult(i, RequestBind);
        }
    }

    private void Configure()
    {
        if (_pendingInfo?.Configure is not null)
        {
            try { _host.StartAppWidgetConfigureActivityForResult(_act, _pendingId, 0, RequestConfigure, null); return; }
            catch (Exception ex) { FlowApp.Log("Configure", ex); }
        }
        Commit();
    }

    private void Commit()
    {
        if (_pendingId < 0) return;
        int id = _pendingId;
        int heightDp = _pendingInfo is null ? 180 : Math.Clamp((int)(_pendingInfo.MinHeight / _act.Resources!.DisplayMetrics!.Density) + 24, 80, 400);
        _pendingId = -1; _pendingInfo = null;
        Set(st => st.Widgets.Add(new WidgetSlot { WidgetId = id, HeightDp = heightDp, Order = st.Widgets.Count }));
    }

    public bool OnActivityResult(int requestCode, Result result)
    {
        if (requestCode == RequestBind)
        {
            if (result == Result.Ok) Configure(); else Cancel();
            return true;
        }
        if (requestCode == RequestConfigure)
        {
            if (result == Result.Ok) Commit(); else Cancel();
            return true;
        }
        return false;
    }

    private void Cancel()
    {
        if (_pendingId >= 0) try { _host.DeleteAppWidgetId(_pendingId); } catch { }
        _pendingId = -1; _pendingInfo = null;
    }
}
