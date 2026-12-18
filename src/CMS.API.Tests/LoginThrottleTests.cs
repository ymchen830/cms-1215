using CMS.API.Infrastructure;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CMS.API.Tests;

/// <summary>Unit tests for <see cref="LoginThrottle"/> with a hand-moved clock.</summary>
public class LoginThrottleTests
{
    private const string Ip = "203.0.113.7";

    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));
    private readonly LoginThrottle _throttle;

    public LoginThrottleTests() => _throttle = new LoginThrottle(
        Options.Create(new LoginThrottleOptions
        {
            MaxFailuresPerUser = 3,
            MaxFailuresPerClient = 5,
            Window = TimeSpan.FromMinutes(10),
            Lockout = TimeSpan.FromMinutes(15),
        }),
        _clock,
        NullLogger<LoginThrottle>.Instance);

    private void Fail(string userId, int times, string ip = Ip)
    {
        for (var i = 0; i < times; i++) _throttle.RecordFailure(userId, ip);
    }

    [Fact]
    public void BelowTheLimit_IsNotLocked()
    {
        Fail("alice", 2);

        Assert.Null(_throttle.RetryAfter("alice", Ip));
    }

    [Fact]
    public void AtTheLimit_LocksTheUser_ForTheLockout()
    {
        Fail("alice", 3);

        Assert.Equal(TimeSpan.FromMinutes(15), _throttle.RetryAfter("alice", "198.51.100.1"));
        _clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(TimeSpan.FromMinutes(5), _throttle.RetryAfter("alice", "198.51.100.1"));
        _clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Null(_throttle.RetryAfter("alice", "198.51.100.1"));
    }

    [Fact]
    public void UserId_IsCountedIgnoringCaseAndTrailingSpaces()
    {
        _throttle.RecordFailure("alice@example.com", Ip);
        _throttle.RecordFailure("ALICE@example.com", Ip);
        _throttle.RecordFailure("alice@example.com ", Ip);

        Assert.NotNull(_throttle.RetryAfter("Alice@Example.com", Ip));
        Assert.Null(_throttle.RetryAfter("bob@example.com", "198.51.100.1"));
    }

    [Fact]
    public void FailuresOlderThanTheWindow_AreForgotten()
    {
        Fail("alice", 2);
        _clock.Advance(TimeSpan.FromMinutes(10));
        Fail("alice", 2);

        Assert.Null(_throttle.RetryAfter("alice", Ip));
    }

    [Fact]
    public void Success_ForgetsTheUsersFailures()
    {
        Fail("alice", 2);
        _throttle.RecordSuccess("ALICE");
        Fail("alice", 2);

        Assert.Null(_throttle.RetryAfter("alice", "198.51.100.1"));
    }

    [Fact]
    public void ManyUsersFromOneClient_LockTheClient_NotTheUsers()
    {
        for (var i = 0; i < 5; i++) _throttle.RecordFailure($"user{i}", Ip);

        Assert.Equal(TimeSpan.FromMinutes(15), _throttle.RetryAfter("someone-else", Ip));
        Assert.Null(_throttle.RetryAfter("someone-else", "198.51.100.1"));
    }

    [Fact]
    public void Success_DoesNotUnlockTheClient()
    {
        for (var i = 0; i < 5; i++) _throttle.RecordFailure($"user{i}", Ip);
        _throttle.RecordSuccess("user0");

        Assert.NotNull(_throttle.RetryAfter("user0", Ip));
    }
}
