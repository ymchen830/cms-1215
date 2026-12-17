using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>
/// Endpoint tests for POST /api/auth/change-default-password: a user who still has the system default
/// password sets a new one without a token and is signed in. A fresh factory (and fakes) is created per test.
/// </summary>
public sealed class ChangeDefaultPasswordEndpointTests : IDisposable
{
    private const string Url = "/api/auth/change-default-password";
    private const string LoginUrl = "/api/auth/login";
    private const string Alice = "alice@example.com";
    private const string Carol = "carol@example.com";
    private const string NewPassword = "N3w-Passw0rd";
    private const string DefaultPassword = FakeSysConfigRepository.DefaultPassword;

    private static readonly string DefaultHash = DefaultPasswordProvider.Sha256Hex(DefaultPassword);

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public ChangeDefaultPasswordEndpointTests()
    {
        _client = _factory.CreateAnonymousClient();
        UseDefaultPassword(Alice);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private FakeAuthRepository Repo => (FakeAuthRepository)_factory.Services.GetRequiredService<IAuthRepository>();

    private string HashOf(string userId) => Repo.Users.Single(u => u.UserId == userId).PasswordHash;

    private void UseDefaultPassword(string userId) =>
        Repo.Users.Single(u => u.UserId == userId).PasswordHash = DefaultHash;

    private Task<HttpResponseMessage> ChangeAsync(string userId, string currentPassword, string newPassword, string confirm) =>
        _client.PostAsJsonAsync(Url, new { userId, currentPassword, newPassword, confirmNewPassword = confirm });

    // ---------- success ----------

    [Fact]
    public async Task ValidChange_Returns200WithAUsableToken_AndStoresTheNewPassword()
    {
        var before = DateTime.Now;

        var response = await ChangeAsync(Alice, DefaultPassword, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(DefaultHash, body, StringComparison.OrdinalIgnoreCase);
        var login = JsonSerializer.Deserialize<LoginResponse>(body, JsonSerializerOptions.Web)!;
        Assert.Equal(Alice, login.UserId);
        Assert.Equal("Alice Chen", login.UserName);
        Assert.False(login.MustChangePassword);
        Assert.False(string.IsNullOrEmpty(login.AccessToken));

        Assert.Equal(DefaultPasswordProvider.Sha256Hex(NewPassword), HashOf(Alice));
        Assert.InRange(Repo.PasswordUpdatedTimes[Alice], before.AddSeconds(-1), DateTime.Now.AddSeconds(1));

        // the token signs the user in: a protected endpoint now answers
        using var profileRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/profile");
        profileRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(profileRequest)).StatusCode);
    }

    [Fact]
    public async Task ValidChange_RecordsTheUserThemselvesAsTheAuditOperator()
    {
        await ChangeAsync(Alice, DefaultPassword, NewPassword, NewPassword);

        Assert.Equal(["Alice Chen"], Repo.PasswordAuditUserNames);
    }

    [Fact]
    public async Task AfterTheChange_LoginWithTheNewPasswordNoLongerAsksForAChange()
    {
        await ChangeAsync(Alice, DefaultPassword, NewPassword, NewPassword);

        var response = await _client.PostAsJsonAsync(LoginUrl, new { userId = Alice, password = NewPassword });

        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.False(login!.MustChangePassword);
        Assert.False(string.IsNullOrEmpty(login.AccessToken));
    }

    // ---------- 401: same answer as a failed login, nothing changes ----------

    [Fact]
    public async Task WrongCurrentPassword_Returns401()
    {
        await AssertRejectedAsync(Alice, "Wr0ng-Password", Alice, DefaultHash);
    }

    [Fact]
    public async Task EmptyCurrentPassword_Returns401()
    {
        await AssertRejectedAsync(Alice, "", Alice, DefaultHash);
    }

    [Fact]
    public async Task UnknownUser_Returns401()
    {
        await AssertRejectedAsync("nobody@example.com", DefaultPassword, Alice, DefaultHash);
    }

    [Fact]
    public async Task UserIdInADifferentCase_Returns401()
    {
        await AssertRejectedAsync("ALICE@example.com", DefaultPassword, Alice, DefaultHash);
    }

    [Fact]
    public async Task InactiveUser_Returns401()
    {
        UseDefaultPassword(Carol);

        await AssertRejectedAsync(Carol, DefaultPassword, Carol, DefaultHash);
    }

    [Fact]
    public async Task UserNoLongerOnTheDefaultPassword_Returns401_EvenWithTheRightPassword()
    {
        const string bob = "bob@example.com";
        var bobHash = HashOf(bob);

        await AssertRejectedAsync(bob, FakeAuthRepository.BobPassword, bob, bobHash);
    }

    // ---------- 400: the new password is not acceptable, nothing changes ----------

    [Theory]
    [InlineData("short1A")]       // too short
    [InlineData("alllowercase")]  // one class only
    public async Task WeakNewPassword_Returns400PasswordComplexity(string newPassword)
    {
        var response = await ChangeAsync(Alice, DefaultPassword, newPassword, newPassword);

        await AssertBadRequestAsync(response, "passwordComplexity", "密碼長度至少需 8 碼");
    }

    [Fact]
    public async Task NewPasswordSameAsTheDefault_Returns400SameAsDefaultPassword()
    {
        var response = await ChangeAsync(Alice, DefaultPassword, DefaultPassword, DefaultPassword);

        await AssertBadRequestAsync(response, "sameAsDefaultPassword", "新密碼不可與預設密碼相同");
    }

    [Fact]
    public async Task ConfirmationDiffers_Returns400PasswordMismatch()
    {
        var response = await ChangeAsync(Alice, DefaultPassword, NewPassword, NewPassword + "x");

        await AssertBadRequestAsync(response, "passwordMismatch", "新密碼與確認新密碼不一致");
    }

    private async Task AssertBadRequestAsync(HttpResponseMessage response, string code, string messageStart)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.StartsWith(messageStart, json.RootElement.GetProperty("message").GetString());
        Assert.Equal(DefaultHash, HashOf(Alice));
        Assert.Empty(Repo.PasswordUpdatedTimes);
        Assert.Empty(Repo.PasswordAuditUserNames);
    }

    private async Task AssertRejectedAsync(string userId, string currentPassword, string checkedUser, string expectedHash)
    {
        var response = await ChangeAsync(userId, currentPassword, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Invalid credentials.", json.RootElement.GetProperty("message").GetString());
        Assert.Equal(expectedHash, HashOf(checkedUser));
        Assert.Empty(Repo.PasswordUpdatedTimes);
        Assert.Empty(Repo.PasswordAuditUserNames);
    }
}
