using Android.Content;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;
using Flowline.Core;
using Flowline.Core.Themes;

namespace Flowline.UI;

/// <summary>Small code-first UI kit: theme colors, fonts, spacing, hand cursor on every clickable.</summary>
public static class Ui
{
    public static Palette P { get; private set; } = Palettes.WarmLinenDay;
    private static readonly Dictionary<string, Typeface> Fonts = new();

    public static readonly (string Id, string Name, string? File)[] FontChoices =
    {
        ("dm-sans", "DM Sans", "fonts/DMSans.ttf"),
        ("cormorant", "Cormorant", "fonts/Cormorant.ttf"),
        ("poppins", "Poppins", "fonts/Poppins.ttf"),
        ("space-grotesk", "Space Grotesk", "fonts/SpaceGrotesk.ttf"),
        ("lexend", "Lexend", "fonts/Lexend.ttf"),
        ("system", "System", null),
    };

    public static void Refresh(Context ctx)
    {
        bool night = (ctx.Resources!.Configuration!.UiMode & UiMode.NightMask) == UiMode.NightYes;
        P = Palettes.Resolve(FlowApp.Instance.Settings.Theme, night);
    }

    public static Color C(uint argb) => new(unchecked((int)argb));
    public static Color C(uint argb, int alpha) => new(unchecked((int)((argb & 0x00FFFFFF) | ((uint)Math.Clamp(alpha, 0, 255) << 24))));
    public static int Dp(Context c, float dp) => (int)Math.Round(dp * c.Resources!.DisplayMetrics!.Density);
    public static float Scale => FlowApp.Instance.Settings.Theme.TextScale;

    public static Typeface Font(Context c, bool heading = false, bool medium = false)
    {
        var t = FlowApp.Instance.Settings.Theme;
        var id = heading ? t.HeadingFontId : t.FontId;
        if (medium && id == "dm-sans") id = "dm-sans-medium";
        if (Fonts.TryGetValue(id, out var tf)) return tf;
        var file = id == "dm-sans-medium" ? "fonts/DMSansMedium.ttf" : FontChoices.FirstOrDefault(f => f.Id == id).File;
        try { tf = file is null ? Typeface.Default! : Typeface.CreateFromAsset(c.Assets, file)!; }
        catch { tf = Typeface.Default!; }
        Fonts[id] = tf;
        return tf;
    }

    public static TextView Text(Context c, string text, float sp = 16, bool muted = false, bool heading = false, bool medium = false)
    {
        var tv = new TextView(c) { Text = text };
        tv.SetTextSize(Android.Util.ComplexUnitType.Sp, sp * Scale);
        tv.SetTextColor(C(muted ? P.Muted : P.Text));
        tv.Typeface = Font(c, heading, medium);
        return tv;
    }

    /// <summary>Marks a view clickable with ripple and the hand (pointer) cursor on mouse hover.</summary>
    public static T Clickable<T>(T v, Action onClick) where T : View
    {
        v.Clickable = true; v.Focusable = true;
        v.Click += (_, _) => Safe(onClick);
        Hand(v);
        return v;
    }

    public static void Hand(View v)
    {
        try { v.PointerIcon = PointerIcon.GetSystemIcon(v.Context!, PointerIconType.Hand); } catch { }
    }

    public static Drawable Rounded(uint fill, float radiusPx, uint? stroke = null, int strokePx = 0)
    {
        var g = new GradientDrawable();
        g.SetColor(C(fill));
        g.SetCornerRadius(radiusPx);
        if (stroke is { } s) g.SetStroke(strokePx, C(s));
        return g;
    }

    public static Drawable Ripple(Drawable content, uint color) =>
        new RippleDrawable(ColorStateList.ValueOf(C(color, 50)), content, null);

    public static Button Button(Context c, string text, Action onClick, bool primary = false)
    {
        var b = new Button(c) { Text = text, Typeface = Font(c, medium: true), Background = null };
        b.SetAllCaps(false);
        b.SetTextSize(Android.Util.ComplexUnitType.Sp, 15 * Scale);
        b.SetTextColor(C(primary ? (P.Dark ? P.Bg : 0xFFFFFFFF) : P.Text));
        b.Background = Ripple(Rounded(primary ? P.Accent : P.Surface, Dp(c, 14), P.Border, primary ? 0 : Dp(c, 1)), P.Accent);
        b.SetPadding(Dp(c, 18), Dp(c, 10), Dp(c, 18), Dp(c, 10));
        b.StateListAnimator = null;
        return Clickable(b, onClick);
    }

    public static TextView Chip(Context c, string text, bool selected, Action onClick)
    {
        var t = Text(c, text, 14, medium: true);
        t.SetTextColor(C(selected ? (P.Dark ? P.Bg : 0xFFFFFFFF) : P.Text));
        t.Background = Ripple(Rounded(selected ? P.Accent : P.Surface, Dp(c, 20), P.Border, selected ? 0 : Dp(c, 1)), P.Accent);
        t.SetPadding(Dp(c, 14), Dp(c, 8), Dp(c, 14), Dp(c, 8));
        return Clickable(t, onClick);
    }

    public static LinearLayout Row(Context c, int gapDp = 8)
    {
        var l = new LinearLayout(c) { Orientation = Android.Widget.Orientation.Horizontal };
        l.SetGravity(GravityFlags.CenterVertical);
        l.ShowDividers = ShowDividers.Middle;
        l.SetDividerDrawable(new SpaceDrawable(Dp(c, gapDp)));
        return l;
    }

    public static LinearLayout Column(Context c, int gapDp = 0)
    {
        var l = new LinearLayout(c) { Orientation = Android.Widget.Orientation.Vertical };
        if (gapDp > 0) { l.ShowDividers = ShowDividers.Middle; l.SetDividerDrawable(new SpaceDrawable(Dp(c, gapDp))); }
        return l;
    }

    /// <summary>Horizontally scrolling chip strip that wraps nothing and never clips on small screens.</summary>
    public static HorizontalScrollView ChipStrip(Context c, out LinearLayout inner)
    {
        var sv = new HorizontalScrollView(c) { HorizontalScrollBarEnabled = false };
        inner = Row(c, 8);
        sv.AddView(inner);
        return sv;
    }

    public static void Safe(Action a)
    {
        try { a(); } catch (Exception ex) { FlowApp.Log("UI", ex); }
    }

    public static void Toast(Context c, string msg) => Android.Widget.Toast.MakeText(c, msg, ToastLength.Short)?.Show();

    private sealed class SpaceDrawable(int px) : ColorDrawable(Color.Transparent)
    {
        public override int IntrinsicWidth => px;
        public override int IntrinsicHeight => px;
    }
}
