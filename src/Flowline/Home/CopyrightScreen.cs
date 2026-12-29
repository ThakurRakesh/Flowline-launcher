using Android.Content;
using Android.Views;
using Android.Widget;
using Flowline.Core.Legal;
using Flowline.UI;

namespace Flowline.Home;

/// <summary>The launcher's copyright screen: an overlay on the home screen, shown once per notice version.</summary>
public sealed partial class MainActivity
{
    /// <summary>
    /// Summary: The copyright overlay while it is up, otherwise null.
    /// Working: Set by <see cref="ShowCopyright"/>, cleared after Accept.
    /// Purpose: Back and onboarding check it, so nothing skips the notice.
    /// </summary>
    private FrameLayout? _copyright;

    /// <summary>
    /// Summary: Work that waits until the notice is accepted (onboarding).
    /// Working: Run once after Accept, then cleared.
    /// Purpose: Keeps the first-launch order: copyright, then onboarding.
    /// </summary>
    private Action? _afterCopyright;

    /// <summary>
    /// Summary: Shows the copyright notice over the home screen.
    /// Working: A full-screen overlay that swallows touches, with the notice in a scrolling column (max 560 dp wide, so it fits
    /// phones, tablets and desktop windows), and Accept and Exit buttons (hand pointer on mouse hover). Accept stores the version
    /// and saves the encrypted settings while a spinner shows, then removes the overlay. Exit opens the system's home app
    /// settings (or a home chooser) so the user can switch to another launcher; the phone is never left without a home screen.
    /// Purpose: The launcher's copyright gate, shown once on first launch and again only when the notice version is raised.
    /// </summary>
    private void ShowCopyright()
    {
        if (_copyright is not null) return;
        var overlay = new FrameLayout(this) { Clickable = true, Focusable = true };
        overlay.SetBackgroundColor(Ui.C(Ui.P.Bg));

        var col = Ui.Column(this, 12);
        col.SetPadding(Ui.Dp(this, 22), Ui.Dp(this, 44), Ui.Dp(this, 22), Ui.Dp(this, 28) + WindowCompat.LastBottom);

        var title = Ui.Text(this, "Copyright", 26, heading: true);
        col.AddView(title);
        col.AddView(Ui.Text(this, "Flowline launcher", 15, muted: true));

        var scroll = new ScrollView(this) { FillViewport = false };
        var body = Ui.Column(this, 12);
        for (int i = 0; i < CopyrightNotice.Paragraphs.Length; i++)
            body.AddView(Ui.Text(this, CopyrightNotice.Paragraphs[i], i == 0 ? 16 : 15, muted: i != 0, medium: i == 0));
        scroll.AddView(body);
        col.AddView(scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1));

        var spinner = new ProgressBar(this) { Indeterminate = true, Visibility = ViewStates.Gone };
        col.AddView(spinner, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { Gravity = GravityFlags.CenterHorizontal });

        var row = Ui.Row(this, 12);
        Button? accept = null, exit = null;
        accept = Ui.Button(this, "Accept", () => AcceptCopyright(spinner, accept!, exit!), primary: true);
        exit = Ui.Button(this, "Exit", ExitToHomeChooser);
        row.AddView(accept, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        row.AddView(exit, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1));
        col.AddView(row, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        int maxW = Ui.Dp(this, 560);
        int screenW = Resources!.DisplayMetrics!.WidthPixels;
        overlay.AddView(col, new FrameLayout.LayoutParams(Math.Min(screenW, maxW), ViewGroup.LayoutParams.MatchParent, GravityFlags.CenterHorizontal));
        _root.AddView(overlay, new FrameLayout.LayoutParams(-1, -1));
        overlay.Elevation = Ui.Dp(this, 24); // above the loader and sheets
        _copyright = overlay;
        accept.RequestFocus();
    }

    /// <summary>
    /// Summary: Accept: records the notice version and saves it.
    /// Working: Disables both buttons, shows the spinner, sets <c>AcceptedCopyrightVersion</c>, awaits <see cref="FlowApp.SaveNowAsync"/>,
    /// then removes the overlay and runs any waiting onboarding. Errors are logged; the overlay always goes away.
    /// Purpose: Accept must never crash the launcher or leave the user stuck.
    /// </summary>
    private async void AcceptCopyright(ProgressBar spinner, Button accept, Button exit)
    {
        try
        {
            accept.Enabled = exit.Enabled = false;
            spinner.Visibility = ViewStates.Visible;
            FlowApp.Instance.UpdateSettings(s => s.AcceptedCopyrightVersion = CopyrightNotice.Version);
            await FlowApp.Instance.SaveNowAsync();
        }
        catch (Exception ex) { FlowApp.Log("Copyright accept", ex); }
        finally
        {
            Ui.Safe(() =>
            {
                if (_copyright is not null) _root.RemoveView(_copyright);
                _copyright = null;
                var next = _afterCopyright; _afterCopyright = null;
                next?.Invoke();
            });
        }
    }

    /// <summary>
    /// Summary: Exit: lets the user leave Flowline without leaving the phone without a home screen.
    /// Working: Opens the system "Default home app" settings; if the phone has none, shows a chooser of home apps.
    /// The notice stays up, so Flowline still cannot be used until Accept.
    /// Purpose: A launcher cannot simply close (the system would reopen it), so Exit hands the choice to the system.
    /// </summary>
    private void ExitToHomeChooser()
    {
        try { StartActivity(new Intent(Android.Provider.Settings.ActionHomeSettings)); return; }
        catch (Exception ex) { FlowApp.Log("Copyright exit (home settings)", ex); }
        try
        {
            var home = new Intent(Intent.ActionMain).AddCategory(Intent.CategoryHome);
            StartActivity(Intent.CreateChooser(home, "Choose a home app"));
        }
        catch (Exception ex) { FlowApp.Log("Copyright exit (chooser)", ex); Ui.Toast(this, "Open Settings > Apps > Default apps > Home app"); }
    }
}
