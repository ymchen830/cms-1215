using System.Net;
using System.Net.Http.Json;
using CMS.API.Infrastructure;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>
/// Failed-attempt limits on the anonymous sign-in endpoints (login, change-default-password), with the default
/// limits: 5 failures per UserId, 20 per client. A fresh factory (and counters) is created per test.
/// </summary>
public sealed class LoginThrottleEndpointTests : IDisposable
{
    private const string LoginUrl = "/api/auth/login";
    private const string ChangeDefaultUrl = "/api/auth/change-default-password";
    private const string Alice = "alice@example.com";
    private const string Bob = "bob@example.com";
    private const string TooMany = """{"message":"Too many failed attempts. Try again later."}""";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public LoginThrottleEndpointTests() => _client = _factory.CreateAnonymousClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private Task<HttpResponseMessage> LoginAsync(string userId, string password) =>
        _client.PostAsJsonAsync(LoginUrl, new { userId, password });

    private Task<HttpResponseMessage> ChangeDefaultAsync(string userId, string currentPassword) =>
        _client.PostAsJsonAsync(ChangeDefaultUrl, new { userId, currentPassword, newPassword = "N3w-Passw0rd", confirmNewPassword = "N3w-Passw0rd" });

    private async Task FailLoginAsync(string userId, int times)
    {
        for (var i = 0; i < times; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(userId, "wrong-password")).StatusCode);
        }
    }

    private static async Task AssertTooManyAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(TooMany, await response.Content.ReadAsStringAsync());
        var retryAfter = response.Headers.RetryAfter?.Delta;
        Assert.NotNull(retryAfter);
        Assert.InRange(retryAfter.Value, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task FourFailures_TheRightPasswordStillSignsIn()
    {
        await FailLoginAsync(Alice, 4);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Alice, FakeAuthRepository.AlicePassword)).StatusCode);
    }

    [Fact]
    public async Task FiveFailures_LockTheUser_EvenForTheRightPassword()
    {
        await FailLoginAsync(Alice, 5);

        await AssertTooManyAsync(await LoginAsync(Alice, FakeAuthRepository.AlicePassword));
        await AssertTooManyAsync(await LoginAsync("ALICE@example.com", "wrong-password"));
        // Other users are not affected.
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Bob, FakeAuthRepository.BobPassword)).StatusCode);
    }

    [Fact]
    public async Task UnknownUserId_IsLockedTheSameWay_SoTheAnswerDoesNotRevealWhichUsersExist()
    {
        await FailLoginAsync("nobody@example.com", 5);

        await AssertTooManyAsync(await LoginAsync("nobody@example.com", "wrong-password"));
    }

    [Fact]
    public async Task SuccessfulSignIn_ResetsTheUsersCount()
    {
        await FailLoginAsync(Alice, 4);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Alice, FakeAuthRepository.AlicePassword)).StatusCode);
        await FailLoginAsync(Alice, 4);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Alice, FakeAuthRepository.AlicePassword)).StatusCode);
    }

    [Fact]
    public async Task OneClientTryingManyUsers_IsLocked()
    {
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync($"user{i}@example.com", "Spr4y-Pa55!")).StatusCode);
        }

        await AssertTooManyAsync(await LoginAsync(Bob, FakeAuthRepository.BobPassword));
    }

    [Fact]
    public async Task ChangeDefaultPassword_IsRefusedWhileTheUserIsLocked()
    {
        var repo = (FakeAuthRepository)_factory.Services.GetRequiredService<IAuthRepository>();
        var alice = repo.Users.Single(u => u.UserId == Alice);
        alice.PasswordHash = DefaultPasswordProvider.Sha256Hex(FakeSysConfigRepository.DefaultPassword);

        await FailLoginAsync(Alice, 5);

        await AssertTooManyAsync(await ChangeDefaultAsync(Alice, FakeSysConfigRepository.DefaultPassword));
        Assert.Equal(DefaultPasswordProvider.Sha256Hex(FakeSysConfigRepository.DefaultPassword), alice.PasswordHash);
    }

    [Fact]
    public async Task ChangeDefaultPasswordFailures_CountTowardsTheLock()
    {
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await ChangeDefaultAsync(Alice, $"guess-{i}")).StatusCode);
        }

        await AssertTooManyAsync(await LoginAsync(Alice, FakeAuthRepository.AlicePassword));
    }
}
