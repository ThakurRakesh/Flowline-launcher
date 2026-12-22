using Android.App;
using Android.Content;
using Android.Media.Session;
using MediaController = Android.Media.Session.MediaController;
using Android.OS;
using Android.Service.Notification;

namespace Flowline.Services;

public sealed record NotifItem(string Key, string Package, string Title, string Text, long When, Notification.Action? ReplyAction, PendingIntent? Content, bool Clearable);

/// <summary>
/// Notification access powers inline previews, badges, direct reply on the home screen and the media card.
/// Everything stays on the phone; nothing is logged or sent anywhere.
/// </summary>
#if !FLOWLINE_SIDELOAD
[Service(Label = "Flowline notifications", Permission = "android.permission.BIND_NOTIFICATION_LISTENER_SERVICE", Exported = true)]
[IntentFilter(new[] { "android.service.notification.NotificationListenerService" })]
#endif
public sealed class FlowNotificationService : NotificationListenerService
{
    public static FlowNotificationService? Current { get; private set; }
    private static readonly object Lock = new();
    private static Dictionary<string, List<NotifItem>> _byPackage = new();
    public static event Action? Changed;

    /// <summary>False in the sideload build, which ships without the notification listener.</summary>
#if FLOWLINE_SIDELOAD
    public const bool Available = false;
#else
    public const bool Available = true;
#endif

    public static bool IsEnabled(Context c)
    {
        if (!Available) return false;
        var flat = Android.Provider.Settings.Secure.GetString(c.ContentResolver, "enabled_notification_listeners") ?? "";
        return flat.Contains(c.PackageName!);
    }

    public static IReadOnlyList<NotifItem> For(string package)
    {
        lock (Lock) return _byPackage.TryGetValue(package, out var l) ? l : Array.Empty<NotifItem>();
    }

    public static int Count(string package) { lock (Lock) return _byPackage.TryGetValue(package, out var l) ? l.Count : 0; }

    public override void OnListenerConnected() { Current = this; Rebuild(); }
    public override void OnListenerDisconnected() { Current = null; }
    public override void OnNotificationPosted(StatusBarNotification? sbn) => Rebuild();
    public override void OnNotificationRemoved(StatusBarNotification? sbn) => Rebuild();

    private void Rebuild()
    {
        try
        {
            var map = new Dictionary<string, List<NotifItem>>();
            foreach (var s in GetActiveNotifications() ?? Array.Empty<StatusBarNotification>())
            {
                var n = s.Notification;
                if (n is null || (n.Flags & NotificationFlags.GroupSummary) != 0) continue;
                var ex = n.Extras;
                var title = ex?.GetCharSequence(Notification.ExtraTitle)?.ToString() ?? "";
                var text = ex?.GetCharSequence(Notification.ExtraText)?.ToString() ?? "";
                if (title.Length == 0 && text.Length == 0) continue;
                var reply = n.Actions?.FirstOrDefault(a => a.GetRemoteInputs()?.Length > 0);
                var item = new NotifItem(s.Key!, s.PackageName!, title, text, s.PostTime, reply, n.ContentIntent, s.IsClearable);
                if (!map.TryGetValue(item.Package, out var list)) map[item.Package] = list = new();
                list.Add(item);
            }
            foreach (var l in map.Values) l.Sort((a, b) => b.When.CompareTo(a.When));
            lock (Lock) _byPackage = map;
            Changed?.Invoke();
        }
        catch (Exception ex) { FlowApp.Log("Notif", ex); }
    }

    public static void Dismiss(NotifItem n)
    {
        try { Current?.CancelNotification(n.Key); } catch (Exception ex) { FlowApp.Log("Dismiss", ex); }
    }

    public static bool Reply(Context c, NotifItem n, string message)
    {
        try
        {
            var action = n.ReplyAction;
            var inputs = action?.GetRemoteInputs();
            if (action?.ActionIntent is null || inputs is null || inputs.Length == 0) return false;
            var intent = new Intent();
            var bundle = new Bundle();
            foreach (var ri in inputs) bundle.PutCharSequence(ri.ResultKey, message);
            RemoteInput.AddResultsToIntent(inputs, intent, bundle);
            action.ActionIntent.Send(c, Result.Ok, intent);
            return true;
        }
        catch (Exception ex) { FlowApp.Log("Reply", ex); return false; }
    }

    public static IList<MediaController> MediaSessions(Context c)
    {
        try
        {
            if (!Available || !IsEnabled(c)) return Array.Empty<MediaController>();
            var msm = (MediaSessionManager)c.GetSystemService(Context.MediaSessionService)!;
            return msm.GetActiveSessions(new ComponentName(c, Java.Lang.Class.FromType(typeof(FlowNotificationService)))) ?? (IList<MediaController>)Array.Empty<MediaController>();
        }
        catch (Exception ex) { FlowApp.Log("Media", ex); return Array.Empty<MediaController>(); }
    }
}
