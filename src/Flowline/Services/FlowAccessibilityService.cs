using Android.AccessibilityServices;
using Android.App;
using Android.Content;
using Android.Views.Accessibility;

namespace Flowline.Services;

/// <summary>Only used to lock the screen on double-tap (GLOBAL_ACTION_LOCK_SCREEN). Reads no content.</summary>
#if !FLOWLINE_SIDELOAD
[Service(Label = "Flowline double-tap to lock", Permission = "android.permission.BIND_ACCESSIBILITY_SERVICE", Exported = true)]
[IntentFilter(new[] { "android.accessibilityservice.AccessibilityService" })]
[MetaData("android.accessibilityservice", Resource = "@xml/accessibility_config")]
#endif
public sealed class FlowAccessibilityService : AccessibilityService
{
    public static FlowAccessibilityService? Current { get; private set; }
    protected override void OnServiceConnected() { base.OnServiceConnected(); Current = this; }
    public override bool OnUnbind(Intent? intent) { Current = null; return base.OnUnbind(intent); }
    public override void OnAccessibilityEvent(AccessibilityEvent? e) { }
    public override void OnInterrupt() { }

    public static bool LockScreen()
    {
        if (Current is null || !OperatingSystem.IsAndroidVersionAtLeast(28)) return false;
        return Current.PerformGlobalAction(GlobalAction.LockScreen);
    }
}
