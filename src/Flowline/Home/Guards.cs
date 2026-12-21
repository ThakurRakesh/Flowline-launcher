using Android.App;
using Android.App.Usage;
using Android.Content;
using Android.Hardware.Biometrics;
using Android.OS;
using Android.Text;
using Android.Views;
using Android.Widget;
using Flowline.Core;
using Flowline.Core.Security;
using Flowline.Core.Usage;
using Flowline.UI;

namespace Flowline.Home;

/// <summary>PIN / biometric / superadmin unlock, plus the Usage Breaker "breather" screen.</summary>
public static class Guards
{
    private static readonly RateLimiter PinLimiter = new();

    public static void RequireUnlock(Activity act, FrameLayout overlay, string reason, Action onOk)
    {
        var s = FlowApp.Instance.Settings;
        if (string.IsNullOrEmpty(s.PinHash)) { Ui.Toast(act, "Set a PIN in Settings › Security first"); return; }
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            try
            {
                var prompt = new BiometricPrompt.Builder(act).SetTitle("Unlock")!.SetSubtitle(reason)!
                    .SetNegativeButton("Use PIN", act.MainExecutor!, new DialogListener(() => PinSheet(act, overlay, reason, onOk)))!.Build();
                prompt.Authenticate(new CancellationSignal(), act.MainExecutor!, new BioCallback(onOk));
                return;
            }
            catch (Exception ex) { FlowApp.Log("Biometric", ex); }
        }
        PinSheet(act, overlay, reason, onOk);
    }

    public static void PinSheet(Activity act, FrameLayout overlay, string reason, Action onOk)
    {
        var sheet = Sheet.Show(overlay, "Enter PIN");
        sheet.Body.AddView(Ui.Text(act, reason, 14, muted: true));
        var pin = Field(act, "PIN", numeric: true, password: true);
        sheet.Body.AddView(pin);
        var msg = Ui.Text(act, "", 13, muted: true);
        sheet.Body.AddView(msg);
        sheet.Body.AddView(Ui.Button(act, "Unlock", () =>
        {
            if (PinLimiter.IsLocked) { msg.Text = $"Too many tries. Wait {Math.Ceiling(PinLimiter.Remaining.TotalSeconds)} s."; return; }
            if (CryptoBox.VerifySecret(pin.Text ?? "", FlowApp.Instance.Settings.PinHash))
            { PinLimiter.RecordSuccess(); sheet.Close(); onOk(); }
            else { PinLimiter.RecordFailure(); msg.Text = "Wrong PIN"; pin.Text = ""; }
        }, primary: true));
        sheet.Body.AddView(Ui.Button(act, "Forgot PIN? Owner sign-in", () => { sheet.Close(); SuperAdminSheet(act, overlay, onOk); }));
    }

    public static void SuperAdminSheet(Activity act, FrameLayout overlay, Action onOk)
    {
        var sheet = Sheet.Show(overlay, "Owner sign-in");
        if (!SuperAdmin.IsConfigured) sheet.Body.AddView(Ui.Text(act, "Owner account is not set up in this build.", 14, muted: true));
        var email = Field(act, "E-mail", numeric: false, password: false);
        var pass = Field(act, "Password", numeric: false, password: true);
        var msg = Ui.Text(act, "", 13, muted: true);
        sheet.Body.AddView(email); sheet.Body.AddView(pass); sheet.Body.AddView(msg);
        var loader = new ProgressBar(act) { Visibility = ViewStates.Gone, Indeterminate = true };
        sheet.Body.AddView(loader);
        sheet.Body.AddView(Ui.Button(act, "Sign in", () =>
        {
            if (PinLimiter.IsLocked) { msg.Text = $"Locked. Wait {Math.Ceiling(PinLimiter.Remaining.TotalSeconds)} s."; return; }
            string e = email.Text ?? "", p = pass.Text ?? "";
            loader.Visibility = ViewStates.Visible;
            Task.Run(() => SuperAdmin.Verify(e, p)).ContinueWith(t => act.RunOnUiThread(() =>
            {
                loader.Visibility = ViewStates.Gone;
                if (t.Result) { PinLimiter.RecordSuccess(); sheet.Close(); onOk(); }
                else { PinLimiter.RecordFailure(); msg.Text = "Not recognised"; }
            }));
        }, primary: true));
    }

    public static EditText Field(Context c, string hint, bool numeric, bool password)
    {
        var e = new EditText(c) { Hint = hint };
        e.SetTextColor(Ui.C(Ui.P.Text)); e.SetHintTextColor(Ui.C(Ui.P.Muted));
        e.Typeface = Ui.Font(c);
        e.Background = Ui.Rounded(Ui.P.Bg, Ui.Dp(c, 14), Ui.P.Border, Ui.Dp(c, 1));
        e.SetPadding(Ui.Dp(c, 14), Ui.Dp(c, 12), Ui.Dp(c, 14), Ui.Dp(c, 12));
        e.InputType = numeric ? (InputTypes.ClassNumber | (password ? InputTypes.NumberVariationPassword : 0))
                              : (InputTypes.ClassText | (password ? InputTypes.TextVariationPassword : InputTypes.TextVariationEmailAddress));
        return e;
    }

    // ---------------- Usage Breaker ----------------
    public static bool HasUsageAccess(Context c)
    {
        try
        {
            var ops = (AppOpsManager)c.GetSystemService(Context.AppOpsService)!;
            var mode = OperatingSystem.IsAndroidVersionAtLeast(29)
                ? ops.UnsafeCheckOpNoThrow("android:get_usage_stats", Process.MyUid(), c.PackageName!)
                : ops.CheckOpNoThrow("android:get_usage_stats", Process.MyUid(), c.PackageName!);
            return mode == AppOpsManagerMode.Allowed;
        }
        catch { return false; }
    }

    public static TimeSpan UsedToday(Context c, string package)
    {
        try
        {
            if (!HasUsageAccess(c)) return TimeSpan.Zero;
            var usm = (UsageStatsManager)c.GetSystemService(Context.UsageStatsService)!;
            var start = new DateTimeOffset(DateTime.Today).ToUnixTimeMilliseconds();
            var map = usm.QueryAndAggregateUsageStats(start, Java.Lang.JavaSystem.CurrentTimeMillis());
            return map is not null && map.TryGetValue(package, out var st) && st is not null ? TimeSpan.FromMilliseconds(st.TotalTimeInForeground) : TimeSpan.Zero;
        }
        catch (Exception ex) { FlowApp.Log("Usage", ex); return TimeSpan.Zero; }
    }

    /// <summary>Breather screen: a calm pause before opening a distracting app.</summary>
    public static void Breather(Activity act, FrameLayout overlay, AppEntry app, LaunchVerdict verdict, TimeSpan used, Action open)
    {
        var rule = FlowApp.Instance.Settings.UsageRules.FirstOrDefault(r => r.Package == app.Package);
        var title = verdict switch
        {
            LaunchVerdict.BlockedByFocus => "Focus mode is on",
            LaunchVerdict.LimitReached => "Daily limit reached",
            _ => "Take a breath",
        };
        var s = Sheet.Show(overlay, title);
        s.Body.AddView(Ui.Text(act, FlowApp.Instance.Apps.DisplayLabel(app), 26, heading: true));
        s.Body.AddView(Ui.Text(act, $"Used today: {UsageBreaker.Describe(used)}" + (rule?.DailyLimitMinutes > 0 ? $" of {rule.DailyLimitMinutes} min" : ""), 15, muted: true));
        if (verdict == LaunchVerdict.Breather)
        {
            int secs = rule?.BreatherSeconds ?? 5;
            var count = Ui.Text(act, $"Breathe in… {secs}", 18);
            var go = Ui.Button(act, "Open anyway", () => { s.Close(); open(); }, primary: true);
            go.Enabled = false; go.Alpha = 0.4f;
            s.Body.AddView(count); s.Body.AddView(go);
            var h = new Handler(Looper.MainLooper!);
            int left = secs;
            void Tick()
            {
                if (s.Parent is null) return;
                left--;
                if (left <= 0) { count.Text = "Still want to open it?"; go.Enabled = true; go.Alpha = 1; return; }
                count.Text = (left % 2 == 0 ? "Breathe in… " : "Breathe out… ") + left;
                h.PostDelayed(Tick, 1000);
            }
            h.PostDelayed(Tick, 1000);
        }
        else
        {
            s.Body.AddView(Ui.Text(act, verdict == LaunchVerdict.BlockedByFocus
                ? $"Blocked until {FlowApp.Instance.Settings.Focus?.EndsAt.ToLocalTime():HH:mm}."
                : "Come back tomorrow, or unlock with your PIN for 5 minutes.", 14, muted: true));
            s.Body.AddView(Ui.Button(act, "Unlock with PIN", () => { s.Close(); RequireUnlock(act, overlay, "Override the limit", open); }));
        }
        s.Body.AddView(Ui.Button(act, "Not now", s.Close));
    }

    private sealed class DialogListener(Action a) : Java.Lang.Object, IDialogInterfaceOnClickListener
    {
        public void OnClick(IDialogInterface? dialog, int which) => Ui.Safe(a);
    }

    private sealed class BioCallback(Action ok) : BiometricPrompt.AuthenticationCallback
    {
        public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult? result) => Ui.Safe(ok);
    }
}
