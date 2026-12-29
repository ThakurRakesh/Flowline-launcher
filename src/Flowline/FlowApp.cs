using Android.App;
using Android.Runtime;
using Flowline.Core;
using Flowline.Core.Ai;
using Flowline.Core.Settings;
using Flowline.Data;
using Flowline.Security;

namespace Flowline;

/// <summary>Process-wide state + crash shield. A launcher must never crash: every unhandled
/// exception is logged and swallowed so the home screen stays alive.</summary>
[Application]
public sealed class FlowApp : Application
{
    public static FlowApp Instance { get; private set; } = null!;
    public LauncherSettings Settings { get; private set; } = SettingsStore.Defaults();
    public SuggestionEngine Model { get; private set; } = new();
    public AppRepository Apps { get; private set; } = null!;
    public event Action? SettingsChanged;
    private readonly object _saveLock = new();
    private CancellationTokenSource? _pendingSave;

    public FlowApp(IntPtr handle, JniHandleOwnership t) : base(handle, t) { }

    public override void OnCreate()
    {
        base.OnCreate();
        Instance = this;
        AndroidEnvironment.UnhandledExceptionRaiser += (_, e) => { Log("Unhandled", e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log("Domain", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Log("Task", e.Exception); e.SetObserved(); };

        Settings = SettingsStore.Load(SecureStore.ReadText(this, "settings.bin"));
        Model = SettingsStore.LoadModel(SecureStore.ReadText(this, "model.bin"));
        Apps = new AppRepository(this);
    }

    public void UpdateSettings(Action<LauncherSettings> change)
    {
        try { change(Settings); } catch (Exception ex) { Log("UpdateSettings", ex); }
        SettingsStore.Sanitize(Settings);
        SettingsChanged?.Invoke();
        ScheduleSave();
    }

    public void ReplaceSettings(LauncherSettings s, SuggestionEngine? m)
    {
        Settings = SettingsStore.Sanitize(s);
        if (m is not null) Model = m;
        SettingsChanged?.Invoke();
        ScheduleSave();
    }

    /// <summary>Debounced, encrypted save (AES-256-GCM, key in Android Keystore).</summary>
    public void ScheduleSave()
    {
        lock (_saveLock)
        {
            _pendingSave?.Cancel();
            var cts = _pendingSave = new CancellationTokenSource();
            _ = Task.Delay(600, cts.Token).ContinueWith(t =>
            {
                if (t.IsCanceled) return;
                try
                {
                    SecureStore.WriteText(this, "settings.bin", SettingsStore.Save(Settings));
                    SecureStore.WriteText(this, "model.bin", SettingsStore.SaveModel(Model));
                }
                catch (Exception ex) { Log("Save", ex); }
            }, TaskScheduler.Default);
        }
    }

    /// <summary>
    /// Summary: Saves the settings and model now instead of after the debounce.
    /// Working: Cancels any pending debounced save and writes both encrypted files on a background task; errors are logged.
    /// Purpose: Lets a screen show a loader until an important change (such as accepting the copyright notice) is on disk.
    /// </summary>
    public Task SaveNowAsync()
    {
        lock (_saveLock) { _pendingSave?.Cancel(); _pendingSave = null; }
        return Task.Run(() =>
        {
            try
            {
                SecureStore.WriteText(this, "settings.bin", SettingsStore.Save(Settings));
                SecureStore.WriteText(this, "model.bin", SettingsStore.SaveModel(Model));
            }
            catch (Exception ex) { Log("SaveNow", ex); }
        });
    }

    public static void Log(string where, Exception? ex) =>
        Android.Util.Log.Error("Flowline", $"{where}: {ex}");
}
