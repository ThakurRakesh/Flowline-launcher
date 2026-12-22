using Android.App;
using Android.App.Admin;
using Android.Content;

namespace Flowline.Services;

/// <summary>
/// Device-admin receiver with a single policy: lock the screen (force-lock). Used for double-tap to lock.
/// Unlike an accessibility service, it is not one of the permissions Play Protect blocks for sideloaded apps.
/// It cannot wipe, reset passwords or read anything.
/// </summary>
[BroadcastReceiver(Label = "Flowline screen lock", Permission = "android.permission.BIND_DEVICE_ADMIN", Exported = true)]
[MetaData("android.app.device_admin", Resource = "@xml/device_admin")]
[IntentFilter(new[] { "android.app.action.DEVICE_ADMIN_ENABLED" })]
public sealed class FlowLockAdmin : DeviceAdminReceiver
{
    public static ComponentName Component(Context c) => new(c, Java.Lang.Class.FromType(typeof(FlowLockAdmin)));

    public static bool IsActive(Context c) =>
        ((DevicePolicyManager)c.GetSystemService(Context.DevicePolicyService)!).IsAdminActive(Component(c));

    public static bool LockNow(Context c)
    {
        try
        {
            if (!IsActive(c)) return false;
            ((DevicePolicyManager)c.GetSystemService(Context.DevicePolicyService)!).LockNow();
            return true;
        }
        catch (Exception ex) { FlowApp.Log("LockNow", ex); return false; }
    }

    public static Intent EnableIntent(Context c)
    {
        var i = new Intent(DevicePolicyManager.ActionAddDeviceAdmin);
        i.PutExtra(DevicePolicyManager.ExtraDeviceAdmin, Component(c));
        i.PutExtra(DevicePolicyManager.ExtraAddExplanation, "Lets Flowline lock the screen when you double-tap the home screen. Nothing else.");
        return i;
    }
}
