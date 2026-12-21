namespace Flowline.Core.Security;

/// <summary>
/// Brute-force / bot protection for PIN and superadmin sign-in: after 5 failures the lockout
/// doubles each time (30s, 60s, 120s … capped at 1h). Also used to debounce heavy actions.
/// </summary>
public sealed class RateLimiter(Func<DateTimeOffset>? clock = null)
{
    private readonly Func<DateTimeOffset> _now = clock ?? (() => DateTimeOffset.UtcNow);
    public int Failures { get; private set; }
    public DateTimeOffset LockedUntil { get; private set; }

    public bool IsLocked => _now() < LockedUntil;
    public TimeSpan Remaining => IsLocked ? LockedUntil - _now() : TimeSpan.Zero;

    public void RecordFailure()
    {
        Failures++;
        if (Failures >= 5)
        {
            var secs = Math.Min(3600, 30 * Math.Pow(2, Failures - 5));
            LockedUntil = _now().AddSeconds(secs);
        }
    }

    public void RecordSuccess() { Failures = 0; LockedUntil = DateTimeOffset.MinValue; }
}

/// <summary>Simple token bucket for throttling (e.g. widget refresh, search queries).</summary>
public sealed class TokenBucket(int capacity, double refillPerSecond, Func<DateTimeOffset>? clock = null)
{
    private readonly Func<DateTimeOffset> _now = clock ?? (() => DateTimeOffset.UtcNow);
    private double _tokens = capacity;
    private DateTimeOffset _last = (clock ?? (() => DateTimeOffset.UtcNow))();

    public bool TryTake()
    {
        var n = _now();
        _tokens = Math.Min(capacity, _tokens + (n - _last).TotalSeconds * refillPerSecond);
        _last = n;
        if (_tokens < 1) return false;
        _tokens -= 1;
        return true;
    }
}
