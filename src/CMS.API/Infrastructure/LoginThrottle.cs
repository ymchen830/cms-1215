using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace CMS.API.Infrastructure;

/// <summary>Limits for <see cref="LoginThrottle"/>; bound from the "LoginThrottle" configuration section.</summary>
public sealed class LoginThrottleOptions
{
    public const string SectionName = "LoginThrottle";

    /// <summary>Failed attempts for one UserId within <see cref="Window"/> before that UserId is locked.</summary>
    public int MaxFailuresPerUser { get; set; } = 5;

    /// <summary>
    /// Failed attempts from one client IP within <see cref="Window"/> before that IP is locked; stops one
    /// client from trying a common password against every UserId (password spraying).
    /// </summary>
    public int MaxFailuresPerClient { get; set; } = 20;

    /// <summary>How long failures are counted for.</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>How long a locked UserId or IP is refused, without its password even being checked.</summary>
    public TimeSpan Lockout { get; set; } = TimeSpan.FromMinutes(15);
}

/// <summary>
/// Stops unlimited online password guessing on the anonymous sign-in endpoints (login and
/// change-default-password): failed attempts are counted per UserId and per client IP, and once either
/// reaches its limit, attempts are refused (429) until the lockout ends, even with the right password,
/// so the answer tells an attacker nothing.
/// </summary>
public interface ILoginThrottle
{
    /// <summary>How long until the UserId or the client may try again; null when neither is locked.</summary>
    TimeSpan? RetryAfter(string? userId, string? clientIp);

    /// <summary>Counts a failed attempt against the UserId and the client.</summary>
    void RecordFailure(string? userId, string? clientIp);

    /// <summary>The right password was given: forgets the UserId's failures (not the client's).</summary>
    void RecordSuccess(string? userId);
}

/// <summary>
/// In-memory <see cref="ILoginThrottle"/> (singleton). Counters live in this process only: they reset when the
/// API restarts and are not shared between several API instances.
/// </summary>
public sealed class LoginThrottle(IOptions<LoginThrottleOptions> options, TimeProvider time, ILogger<LoginThrottle> logger)
    : ILoginThrottle
{
    /// <summary>Above this many tracked keys, finished entries are swept so random UserIds cannot fill memory.</summary>
    private const int SweepThreshold = 10_000;

    private readonly LoginThrottleOptions _options = options.Value;
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public TimeSpan? RetryAfter(string? userId, string? clientIp)
    {
        var now = time.GetUtcNow();
        var lockedUntil = Max(LockedUntil(UserKey(userId), now), LockedUntil(ClientKey(clientIp), now));
        return lockedUntil is { } until ? until - now : null;
    }

    public void RecordFailure(string? userId, string? clientIp)
    {
        var now = time.GetUtcNow();
        Fail(UserKey(userId), _options.MaxFailuresPerUser, now);
        Fail(ClientKey(clientIp), _options.MaxFailuresPerClient, now);

        if (_entries.Count > SweepThreshold)
        {
            Sweep(now);
        }
    }

    public void RecordSuccess(string? userId) => _entries.TryRemove(UserKey(userId), out _);

    /// <summary>
    /// SQL Server finds a UserId case-insensitively and ignoring trailing spaces, so "ALICE " is counted as
    /// "alice": changing the case must not give an attacker a fresh set of attempts.
    /// </summary>
    private static string UserKey(string? userId) => "user:" + (userId ?? string.Empty).Trim().ToLowerInvariant();

    private static string ClientKey(string? clientIp) => "ip:" + (clientIp ?? "unknown");

    private DateTimeOffset? LockedUntil(string key, DateTimeOffset now)
    {
        if (!_entries.TryGetValue(key, out var entry))
        {
            return null;
        }

        lock (entry)
        {
            return entry.LockedUntil > now ? entry.LockedUntil : null;
        }
    }

    private void Fail(string key, int maxFailures, DateTimeOffset now)
    {
        var entry = _entries.GetOrAdd(key, _ => new Entry { WindowStart = now });
        lock (entry)
        {
            if (now - entry.WindowStart >= _options.Window)
            {
                entry.WindowStart = now;
                entry.Failures = 0;
            }

            entry.Failures++;
            if (entry.Failures >= maxFailures)
            {
                entry.LockedUntil = now + _options.Lockout;
                entry.WindowStart = now;
                entry.Failures = 0;
                logger.LogWarning("Sign-in locked for {Key} until {LockedUntil:O} after {MaxFailures} failed attempts.",
                    key, entry.LockedUntil, maxFailures);
            }
        }
    }

    private void Sweep(DateTimeOffset now)
    {
        foreach (var (key, entry) in _entries)
        {
            lock (entry)
            {
                if (entry.LockedUntil <= now && now - entry.WindowStart >= _options.Window)
                {
                    _entries.TryRemove(key, out _);
                }
            }
        }
    }

    private static DateTimeOffset? Max(DateTimeOffset? a, DateTimeOffset? b) => a > b || b is null ? a : b;

    private sealed class Entry
    {
        public DateTimeOffset WindowStart;
        public int Failures;
        public DateTimeOffset LockedUntil = DateTimeOffset.MinValue;
    }
}
