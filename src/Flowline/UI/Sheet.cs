using Android.Content;
using Android.Views;
using Android.Widget;

namespace Flowline.UI;

/// <summary>
/// Bottom sheet overlay with a dimmed backdrop. Every sheet has a Back button (and the phone's
/// Back key closes the top sheet). Sheets never close by themselves — only on user action.
/// </summary>
public sealed class Sheet : FrameLayout
{
    private static readonly Stack<Sheet> Open = new();
    public LinearLayout Body { get; }
    public event Action? Closed;
    private readonly FrameLayout _host;

    private Sheet(FrameLayout host, string title, Action? onHome) : base(host.Context!)
    {
        _host = host;
        var c = host.Context!;
        SetBackgroundColor(Ui.C(0xFF000000, 110));
        Clickable = true;
        Click += (_, _) => Close();

        var card = Ui.Column(c);
        card.Background = Ui.Rounded(Ui.P.Surface, Ui.Dp(c, 26), Ui.P.Border, Ui.Dp(c, 1));
        card.SetPadding(Ui.Dp(c, 18), Ui.Dp(c, 10), Ui.Dp(c, 18), Ui.Dp(c, 18));
        card.Clickable = true; // swallow taps inside the card
        card.Elevation = Ui.Dp(c, 12);

        var header = Ui.Row(c, 4);
        var back = Ui.Text(c, "‹  Back", 15, medium: true);
        back.SetTextColor(Ui.C(Ui.P.Accent));
        back.SetPadding(Ui.Dp(c, 4), Ui.Dp(c, 10), Ui.Dp(c, 12), Ui.Dp(c, 10));
        Ui.Clickable(back, Close);
        var t = Ui.Text(c, title, 20, heading: true);
        t.SetSingleLine(true); t.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        header.AddView(back);
        header.AddView(t, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        if (onHome is not null)
        {
            var home = Ui.Text(c, "⌂ Home", 15, medium: true);
            home.SetTextColor(Ui.C(Ui.P.Accent));
            home.SetPadding(Ui.Dp(c, 12), Ui.Dp(c, 10), Ui.Dp(c, 4), Ui.Dp(c, 10));
            Ui.Clickable(home, () => { CloseAll(); onHome(); });
            header.AddView(home);
        }
        card.AddView(header);

        var scroll = new ScrollView(c) { FillViewport = false };
        Body = Ui.Column(c, 10);
        Body.SetPadding(0, Ui.Dp(c, 6), 0, 0);
        scroll.AddView(Body);
        card.AddView(scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        // Responsive: full width on phones, centred 560dp card on tablets / desktop windows.
        int maxW = Ui.Dp(c, 560);
        int screenW = c.Resources!.DisplayMetrics!.WidthPixels;
        var lp = new LayoutParams(Math.Min(screenW - Ui.Dp(c, 16), maxW), ViewGroup.LayoutParams.WrapContent,
            GravityFlags.Bottom | GravityFlags.CenterHorizontal) { BottomMargin = Ui.Dp(c, 8) + NavInset(host) };
        AddView(card, lp);
        scroll.LayoutParameters!.Height = ViewGroup.LayoutParams.WrapContent;
        card.SetMinimumHeight(Ui.Dp(c, 120));
        scroll.ViewTreeObserver!.GlobalLayout += (_, _) =>
        {
            int max = (int)(c.Resources!.DisplayMetrics!.HeightPixels * 0.72);
            if (scroll.Height > max) { scroll.LayoutParameters!.Height = max; scroll.RequestLayout(); }
        };
    }

    /// <summary>Keeps the card above the gesture / 3-button navigation bar and the keyboard.</summary>
    private static int NavInset(View host)
    {
        int fromHost = 0;
        try { if (host.RootWindowInsets is { } i) fromHost = WindowCompat.Bars(i).B; } catch { }
        if (fromHost == 0) fromHost = WindowCompat.LastBottom;
        if (fromHost == 0) // insets not dispatched yet: fall back to the platform navigation bar height
        {
            var res = host.Context!.Resources!;
            int id = res.GetIdentifier("navigation_bar_height", "dimen", "android");
            if (id > 0) fromHost = res.GetDimensionPixelSize(id);
        }
        return fromHost;
    }

    public static Sheet Show(FrameLayout host, string title, Action? onHome = null)
    {
        var s = new Sheet(host, title, onHome);
        host.AddView(s, new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        Open.Push(s);
        if (!FlowApp.Instance.Settings.Theme.ReduceMotion)
        {
            var card = s.GetChildAt(0)!;
            card.TranslationY = Ui.Dp(host.Context!, 60); card.Alpha = 0;
            card.Animate()!.TranslationY(0).Alpha(1).SetDuration(220).SetInterpolator(new Android.Views.Animations.DecelerateInterpolator(2f)).Start();
        }
        return s;
    }

    public void Close()
    {
        if (Parent is null) return;
        _host.RemoveView(this);
        var list = Open.ToList(); list.Remove(this);
        Open.Clear(); foreach (var x in Enumerable.Reverse(list)) Open.Push(x);
        Ui.Safe(() => Closed?.Invoke());
    }

    /// <summary>Back key: closes the top sheet. Returns false if none was open.</summary>
    public static bool CloseTop()
    {
        if (Open.Count == 0) return false;
        Open.Peek().Close();
        return true;
    }

    public static void CloseAll() { while (Open.Count > 0) Open.Peek().Close(); }
    public static bool AnyOpen => Open.Count > 0;

    public TextView Item(string text, Action onClick, string? sub = null)
    {
        var c = Context!;
        var col = Ui.Column(c);
        col.SetPadding(Ui.Dp(c, 12), Ui.Dp(c, 12), Ui.Dp(c, 12), Ui.Dp(c, 12));
        col.Background = Ui.Ripple(Ui.Rounded(Ui.P.Bg, Ui.Dp(c, 14)), Ui.P.Accent);
        var t = Ui.Text(c, text, 16, medium: true);
        col.AddView(t);
        if (sub is not null) col.AddView(Ui.Text(c, sub, 13, muted: true));
        Ui.Clickable(col, onClick);
        Body.AddView(col);
        return t;
    }

    public void Section(string title)
    {
        var t = Ui.Text(Context!, title.ToUpperInvariant(), 12, muted: true, medium: true);
        t.LetterSpacing = 0.08f;
        t.SetPadding(Ui.Dp(Context!, 4), Ui.Dp(Context!, 8), 0, 0);
        Body.AddView(t);
    }
}
