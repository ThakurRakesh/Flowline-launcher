namespace Flowline.Core.Usage;

public enum LaunchVerdict { Allow, Breather, LimitReached, BlockedByFocus }

/// <summary>Decides what happens when the user taps an app (Usage Breaker + Focus mode).</summary>
public static class UsageBreaker
{
    public static LaunchVerdict Check(LauncherSettings s, string package, TimeSpan usedToday, DateTimeOffset now)
    {
        if (s.Focus is { } f && now < f.EndsAt && f.BlockedPackages.Contains(package))
            return LaunchVerdict.BlockedByFocus;
        var rule = s.UsageRules.FirstOrDefault(r => r.Package == package);
        if (rule is null) return LaunchVerdict.Allow;
        if (rule.DailyLimitMinutes > 0 && usedToday.TotalMinutes >= rule.DailyLimitMinutes)
            return LaunchVerdict.LimitReached;
        return rule.Breather ? LaunchVerdict.Breather : LaunchVerdict.Allow;
    }

    public static string Describe(TimeSpan used) =>
        used.TotalHours >= 1 ? $"{(int)used.TotalHours} h {used.Minutes} min" : $"{Math.Max(0, used.Minutes)} min";
}
