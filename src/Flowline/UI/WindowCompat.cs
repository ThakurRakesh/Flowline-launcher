using Android.Views;

namespace Flowline.UI;

/// <summary>Edge-to-edge + insets that work on Android 8.0 (API 26) through the latest release.</summary>
public static class WindowCompat
{
    public static void EdgeToEdge(Window w, bool darkTheme)
    {
        _ = w.DecorView; // forces the decor view to exist; on API 30 InsetsController is null before this
        w.SetStatusBarColor(Android.Graphics.Color.Transparent);
        w.SetNavigationBarColor(Android.Graphics.Color.Transparent);
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            w.SetDecorFitsSystemWindows(false);
            const int light = (int)(WindowInsetsControllerAppearance.LightStatusBars | WindowInsetsControllerAppearance.LightNavigationBars);
            try { w.InsetsController?.SetSystemBarsAppearance(darkTheme ? 0 : light, light); }
            catch (Java.Lang.NullPointerException) { /* decor not ready on some OEM builds: bars keep default colours */ }
        }
        else
        {
#pragma warning disable CA1422
            var flags = SystemUiFlags.LayoutStable | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation;
            if (!darkTheme) flags |= SystemUiFlags.LightStatusBar | SystemUiFlags.LightNavigationBar;
            w.DecorView.SystemUiVisibility = (StatusBarVisibility)flags;
#pragma warning restore CA1422
        }
    }

    /// <summary>Last bottom inset (nav bar / keyboard) seen by any window; used by sheets opened before insets arrive.</summary>
    public static int LastBottom { get; private set; }

    /// <summary>System bars + keyboard insets in px: (left, top, right, bottom).</summary>
    public static (int L, int T, int R, int B) Bars(WindowInsets i)
    {
        var r = Raw(i);
        LastBottom = r.B;
        return r;
    }

    private static (int L, int T, int R, int B) Raw(WindowInsets i)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            var b = i.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.Ime());
            return (b.Left, b.Top, b.Right, b.Bottom);
        }
#pragma warning disable CA1422
        return (i.SystemWindowInsetLeft, i.SystemWindowInsetTop, i.SystemWindowInsetRight, i.SystemWindowInsetBottom);
#pragma warning restore CA1422
    }
}
