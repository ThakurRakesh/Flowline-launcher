using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using Flowline.Core;
using Flowline.Data;
using Flowline.Services;

namespace Flowline.UI;

/// <summary>
/// One app row: icon + name + inline notification preview + badge.
/// Tap = open · swipe right = pop-up (notifications, reply, shortcuts) · swipe left / long-press = actions.
/// </summary>
public sealed class AppRowView : LinearLayout
{
    private readonly ImageView _icon;
    private readonly TextView _label, _preview, _badge;
    private float _downX, _downY;
    private bool _dragging;
    private readonly int _slop;
    private readonly GestureDetector _gd;
    public AppEntry? App { get; private set; }
    public FavoriteItem? Folder { get; private set; }
    public event Action<AppRowView>? Tapped, SwipedRight, SwipedLeft, LongPressed;

    public AppRowView(Context c, bool large) : base(c)
    {
        Orientation = Android.Widget.Orientation.Horizontal;
        SetGravity(GravityFlags.CenterVertical);
        int padV = Ui.Dp(c, large ? 10 : 7);
        SetPadding(Ui.Dp(c, 20), padV, Ui.Dp(c, 20), padV);
        _slop = ViewConfiguration.Get(c)!.ScaledTouchSlop;
        Background = Ui.Ripple(new Android.Graphics.Drawables.ColorDrawable(Color.Transparent), Ui.P.Accent);
        Ui.Hand(this);

        int size = Ui.Dp(c, FlowApp.Instance.Settings.Theme.IconSizeDp * (large ? 1f : 0.85f));
        _icon = new ImageView(c);
        AddView(_icon, new LayoutParams(size, size) { RightMargin = Ui.Dp(c, 16) });

        var col = Ui.Column(c);
        _label = Ui.Text(c, "", large ? 21 : 17, medium: large);
        _label.SetSingleLine(true); _label.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        _preview = Ui.Text(c, "", 13, muted: true);
        _preview.SetSingleLine(true); _preview.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        _preview.Visibility = ViewStates.Gone;
        col.AddView(_label); col.AddView(_preview);
        AddView(col, new LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));

        _badge = Ui.Text(c, "", 12, medium: true);
        _badge.SetTextColor(Ui.C(Ui.P.Dark ? Ui.P.Bg : 0xFFFFFFFF));
        _badge.Background = Ui.Rounded(Ui.P.Accent, Ui.Dp(c, 10));
        _badge.SetPadding(Ui.Dp(c, 7), Ui.Dp(c, 1), Ui.Dp(c, 7), Ui.Dp(c, 1));
        _badge.Visibility = ViewStates.Gone;
        AddView(_badge);

        _gd = new GestureDetector(c, new Listener(this));
    }

    public void BindApp(AppEntry app, bool showPreview)
    {
        App = app; Folder = null;
        var repo = FlowApp.Instance.Apps;
        _label.Text = repo.DisplayLabel(app);
        BindIcon(app);
        var notifs = FlowNotificationService.For(app.Package);
        if (showPreview && notifs.Count > 0 && FlowApp.Instance.Settings.ShowNotificationPreviews)
        {
            var n = notifs[0];
            _preview.Text = string.IsNullOrEmpty(n.Title) ? n.Text : $"{n.Title} · {n.Text}";
            _preview.Visibility = ViewStates.Visible;
        }
        else _preview.Visibility = ViewStates.Gone;
        _badge.Visibility = notifs.Count > 0 ? ViewStates.Visible : ViewStates.Gone;
        _badge.Text = notifs.Count > 9 ? "9+" : notifs.Count.ToString();
        ContentDescription = _label.Text;
    }

    public void BindFolder(FavoriteItem folder)
    {
        Folder = folder; App = null;
        _label.Text = folder.FolderName;
        _preview.Text = string.Join(" · ", folder.FolderApps.Select(k => FlowApp.Instance.Apps.Find(k)).Where(a => a is not null).Take(4).Select(a => a!.Label));
        _preview.Visibility = ViewStates.Visible;
        int count = folder.FolderApps.Sum(k => FlowApp.Instance.Apps.Find(k) is { } a ? FlowNotificationService.Count(a.Package) : 0);
        _badge.Visibility = count > 0 ? ViewStates.Visible : ViewStates.Gone;
        _badge.Text = count.ToString();
        var first = folder.FolderApps.Select(k => FlowApp.Instance.Apps.Find(k)).FirstOrDefault(a => a is not null);
        if (first is not null) BindIcon(first); else _icon.SetImageDrawable(null);
        _icon.Alpha = 0.85f;
    }

    private void BindIcon(AppEntry app)
    {
        _icon.Alpha = 1f;
        var t = FlowApp.Instance.Settings.Theme;
        if (t.Icons == IconStyle.TextOnly) { _icon.Visibility = ViewStates.Gone; return; }
        _icon.Visibility = ViewStates.Visible;
        int size = Math.Max(1, _icon.LayoutParameters?.Width ?? Ui.Dp(Context!, t.IconSizeDp));
        _icon.SetImageBitmap(null);
        var key = app.Key;
        _icon.Tag = key;
        Task.Run(() => IconCache.Instance.Get(app, size)).ContinueWith(r =>
        {
            if (r.Result is { } bmp && (_icon.Tag?.ToString() == key)) _icon.Post(() => { if (_icon.Tag?.ToString() == key) _icon.SetImageBitmap(bmp); });
        }, TaskScheduler.Default);
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e is null) return false;
        _gd.OnTouchEvent(e);
        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
                _downX = e.RawX; _downY = e.RawY; _dragging = false;
                base.OnTouchEvent(e);
                return true;
            case MotionEventActions.Move:
                float dx = e.RawX - _downX, dy = e.RawY - _downY;
                if (!_dragging && Math.Abs(dx) > _slop * 1.5f && Math.Abs(dx) > Math.Abs(dy) * 1.5f)
                {
                    _dragging = true;
                    Parent?.RequestDisallowInterceptTouchEvent(true);
                    Pressed = false;
                }
                if (_dragging) TranslationX = dx * 0.45f;
                return true;
            case MotionEventActions.Up:
            case MotionEventActions.Cancel:
                if (_dragging)
                {
                    float d = e.RawX - _downX;
                    Animate()!.TranslationX(0).SetDuration(220).Start();
                    if (e.ActionMasked == MotionEventActions.Up && Math.Abs(d) > Ui.Dp(Context!, 72))
                    {
                        PerformHapticFeedback(FeedbackConstants.VirtualKey);
                        if (d > 0) SwipedRight?.Invoke(this); else SwipedLeft?.Invoke(this);
                    }
                    _dragging = false;
                    var c = MotionEvent.Obtain(e); c!.Action = MotionEventActions.Cancel; base.OnTouchEvent(c); c.Recycle();
                    return true;
                }
                return base.OnTouchEvent(e);
        }
        return base.OnTouchEvent(e);
    }

    private sealed class Listener(AppRowView v) : GestureDetector.SimpleOnGestureListener
    {
        public override bool OnSingleTapUp(MotionEvent e) { if (!v._dragging) { v.PerformClick(); Ui.Safe(() => v.Tapped?.Invoke(v)); } return true; }
        public override void OnLongPress(MotionEvent e) { if (!v._dragging) { v.PerformHapticFeedback(FeedbackConstants.LongPress); Ui.Safe(() => v.LongPressed?.Invoke(v)); } }
    }

    public override bool PerformClick() => base.PerformClick();
}
