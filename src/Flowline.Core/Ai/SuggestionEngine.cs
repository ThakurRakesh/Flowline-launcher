namespace Flowline.Core.Ai;

/// <summary>Context the on-device model conditions on.</summary>
public readonly record struct UsageContext(DateTimeOffset Time, bool Headphones, bool Charging)
{
    public int HourBucket => Time.Hour / 3;                 // 8 buckets of 3h
    public bool Weekend => Time.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
}

/// <summary>
/// "Flow AI": a small offline, in-house learner. Counts launches per context feature with
/// exponential decay and ranks apps with a naive-Bayes-style score. No network, no LLM, no data leaves the phone.
/// </summary>
public sealed class SuggestionEngine
{
    public const double HalfLifeDays = 14;
    public Dictionary<string, AppStats> Stats { get; set; } = new();

    public sealed class AppStats
    {
        public double Total { get; set; }
        public double[] Hour { get; set; } = new double[8];
        public double Weekend { get; set; }
        public double Weekday { get; set; }
        public double Headphones { get; set; }
        public double Charging { get; set; }
        public long LastLaunchUnix { get; set; }
        public long LastDecayUnix { get; set; }
    }

    public void RecordLaunch(string appKey, UsageContext ctx)
    {
        if (string.IsNullOrEmpty(appKey)) return;
        if (!Stats.TryGetValue(appKey, out var s)) Stats[appKey] = s = new AppStats();
        Decay(s, ctx.Time);
        s.Total += 1;
        s.Hour[ctx.HourBucket] += 1;
        if (ctx.Weekend) s.Weekend += 1; else s.Weekday += 1;
        if (ctx.Headphones) s.Headphones += 1;
        if (ctx.Charging) s.Charging += 1;
        s.LastLaunchUnix = ctx.Time.ToUnixTimeSeconds();
        if (Stats.Count > 600) Prune();
    }

    public double Score(string appKey, UsageContext ctx)
    {
        if (!Stats.TryGetValue(appKey, out var s) || s.Total <= 0) return 0;
        double factor = Math.Pow(0.5, (ctx.Time.ToUnixTimeSeconds() - s.LastDecayUnix) / 86400.0 / HalfLifeDays);
        double total = s.Total * factor;
        const double a = 0.5; // Laplace smoothing
        double pHour = (s.Hour[ctx.HourBucket] * factor + a) / (total + 8 * a);
        double pDay = ((ctx.Weekend ? s.Weekend : s.Weekday) * factor + a) / (total + 2 * a);
        double pHead = ctx.Headphones ? (s.Headphones * factor + a) / (total + 2 * a) : 1;
        double pChg = ctx.Charging ? (s.Charging * factor + a) / (total + 2 * a) : 1;
        double hoursSince = (ctx.Time.ToUnixTimeSeconds() - s.LastLaunchUnix) / 3600.0;
        double recency = 1 + 1.0 / (1 + Math.Max(0, hoursSince));
        return Math.Log(1 + total) * pHour * 8 * pDay * 2 * pHead * pChg * recency;
    }

    public IReadOnlyList<string> Suggest(IEnumerable<string> candidates, UsageContext ctx, int count = 5) =>
        candidates.Select(k => (k, s: Score(k, ctx))).Where(x => x.s > 0.05)
                  .OrderByDescending(x => x.s).Take(count).Select(x => x.k).ToList();

    public void Forget(string appKey) => Stats.Remove(appKey);

    private static void Decay(AppStats s, DateTimeOffset now)
    {
        var nowU = now.ToUnixTimeSeconds();
        if (s.LastDecayUnix == 0) { s.LastDecayUnix = nowU; return; }
        double f = Math.Pow(0.5, (nowU - s.LastDecayUnix) / 86400.0 / HalfLifeDays);
        if (f >= 1) return;
        s.Total *= f; s.Weekend *= f; s.Weekday *= f; s.Headphones *= f; s.Charging *= f;
        for (int i = 0; i < 8; i++) s.Hour[i] *= f;
        s.LastDecayUnix = nowU;
    }

    private void Prune()
    {
        foreach (var k in Stats.OrderBy(kv => kv.Value.Total).Take(Stats.Count - 500).Select(kv => kv.Key).ToList())
            Stats.Remove(k);
    }
}
