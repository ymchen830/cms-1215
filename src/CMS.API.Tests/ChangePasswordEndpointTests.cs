using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CMS.API.Infrastructure;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>
/// Endpoint tests for POST /api/auth/change-password: the JWT user changes only their own password.
/// A fresh factory (and fakes) is created per test.
/// </summary>
public sealed class ChangePasswordEndpointTests : IDisposable
{
    private const string Url = "/api/Auth/change-password";
    private const string LoginUrl = "/api/Auth/login";
    private const string Alice = "alice@example.com";
    private const string Bob = "bob@example.com";
    private const string NewPassword = "N3w-Passw0rd";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public ChangePasswordEndpointTests() => _client = _factory.CreateAnonymousClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private FakeAuthRepository Repo => (FakeAuthRepository)_factory.Services.GetRequiredService<IAuthRepository>();

    private string HashOf(string userId) => Repo.Users.Single(u => u.UserId == userId).PasswordHash;

    // ---------- success ----------

    [Fact]
    public async Task ValidChange_SetsHashToSha256OfNewPassword_AndUpdatesPasswordUpdatedTime()
    {
        var before = DateTime.Now;

        var response = await ChangeAsync(Alice, FakeAuthRepository.AlicePassword, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(DefaultPasswordProvider.Sha256Hex(NewPassword), HashOf(Alice));
        Assert.InRange(Repo.PasswordUpdatedTimes[Alice], before.AddSeconds(-1), DateTime.Now.AddSeconds(1));
    }

    [Fact]
    public async Task ValidChange_LeavesTheAuditOperatorToTheJwtUser()
    {
        await ChangeAsync(Alice, FakeAuthRepository.AlicePassword, NewPassword, NewPassword);

        // No auditUserName override: the row audit names the signed-in user from the JWT, as before.
        Assert.Equal([null], Repo.PasswordAuditUserNames);
    }

    [Fact]
    public async Task ValidChange_ResponseCarriesNoPasswordData()
    {
        var response = await ChangeAsync(Alice, FakeAuthRepository.AlicePassword, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ValidChange_NewPasswordLogsIn_OldPasswordNoLonger()
    {
        await ChangeAsync(Alice, FakeAuthRepository.AlicePassword, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.OK,
            (await _client.PostAsJsonAsync(LoginUrl, new { userId = Alice, password = NewPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _client.PostAsJsonAsync(LoginUrl, new { userId = Alice, password = FakeAuthRepository.AlicePassword })).StatusCode);
    }

    [Fact]
    public async Task ValidChange_StoredHashInLowerCaseHex_StillVerifiesCurrentPassword()
    {
        var response = await ChangeAsync(Bob, FakeAuthRepository.BobPassword, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ValidChange_UsesTheJwtUser_IgnoringUserIdInTheBody()
    {
        var bobHash = HashOf(Bob);

        var response = await SendAsync(Alice, new
        {
            userId = Bob,
            currentPassword = FakeAuthRepository.AlicePassword,
            newPassword = NewPassword,
            confirmNewPassword = NewPassword,
        });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(DefaultPasswordProvider.Sha256Hex(NewPassword), HashOf(Alice));
        Assert.Equal(bobHash, HashOf(Bob));
        Assert.False(Repo.PasswordUpdatedTimes.ContainsKey(Bob));
    }

    // ---------- wrong current password ----------

    [Theory]
    [InlineData("wrong-password")]
    [InlineData("")]
    [InlineData("ALICE-PA55!")]
    public async Task WrongCurrentPassword_Returns400AndChangesNothing(string currentPassword)
    {
        var response = await ChangeAsync(Alice, currentPassword, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalidCurrentPassword", await CodeOf(response));
        AssertUnchanged(Alice, FakeAuthRepository.AliceHash);
    }

    [Fact]
    public async Task StoredHashSentAsCurrentPassword_Returns400()
    {
        var response = await ChangeAsync(Alice, FakeAuthRepository.AliceHash, NewPassword, NewPassword);

        Assert.Equal("invalidCurrentPassword", await CodeOf(response));
        AssertUnchanged(Alice, FakeAuthRepository.AliceHash);
    }

    // ---------- complexity ----------

    [Theory]
    [InlineData("Ab1!xyz")]       // 7 chars, 4 classes: too short
    [InlineData("Ab1!")]          // too short
    [InlineData("")]              // empty
    [InlineData("abcdefgh")]      // 1 class
    [InlineData("abcdefg1")]      // 2 classes: lower + digit
    [InlineData("ABCDEFGH1")]     // 2 classes: upper + digit
    [InlineData("abcd!@#$")]      // 2 classes: lower + symbol
    [InlineData("Abcdefgh")]      // 2 classes: upper + lower
    [InlineData("abc defg 1")]    // spaces are not symbols: still 2 classes
    public async Task NewPasswordNotComplexEnough_Returns400WithBilingualMessage(string newPassword)
    {
        var response = await ChangeAsync(Alice, FakeAuthRepository.AlicePassword, newPassword, newPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("passwordComplexity", json.RootElement.GetProperty("code").GetString());
        var message = json.RootElement.GetProperty("message").GetString();
        Assert.Contains("密碼長度至少需 8 碼，且內容須至少包含四種字元的其中三種：大寫英文／小寫英文／數字／符號", message);
        Assert.Contains("Password must be at least 8 characters", message);
        AssertUnchanged(Alice, FakeAuthRepository.AliceHash);
    }

    [Theory]
    [InlineData("abcdef1!")]      // exactly 8, lower + digit + symbol
    [InlineData("Abcdefg1")]      // upper + lower + digit
    [InlineData("ABCDEF1!")]      // upper + digit + symbol
    [InlineData("Abcdefg!")]      // upper + lower + symbol
    [InlineData("Abcdef1!")]      // all 4
    public async Task NewPasswordWith3Of4ClassesAndLength8_IsAccepted(string newPassword)
    {
        var response = await ChangeAsync(Alice, FakeAuthRepository.AlicePassword, newPassword, newPassword);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(DefaultPasswordProvider.Sha256Hex(newPassword), HashOf(Alice));
    }

    [Theory]
    [InlineData("abcdefg1", 2)]
    [InlineData("Abcdefg1", 3)]
    [InlineData("Ab1!", 4)]
    [InlineData("中文密碼abc", 1)]
    [InlineData("", 0)]
    public void PasswordPolicy_CountsCharacterClasses(string password, int expected) =>
        Assert.Equal(expected, PasswordPolicy.CountClasses(password));

    // ---------- confirm mismatch ----------

    [Theory]
    [InlineData("N3w-Passw0rd!")]
    [InlineData("n3w-passw0rd")]
    [InlineData("")]
    [InlineData(null)]
    public async Task NewAndConfirmMismatch_Returns400AndChangesNothing(string? confirm)
    {
        var response = await ChangeAsync(Alice, FakeAuthRepository.AlicePassword, NewPassword, confirm);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("passwordMismatch", await CodeOf(response));
        AssertUnchanged(Alice, FakeAuthRepository.AliceHash);
    }

    // ---------- auth ----------

    [Fact]
    public async Task WithoutToken_Returns401AndChangesNothing()
    {
        var response = await _client.PostAsJsonAsync(Url, new
        {
            currentPassword = FakeAuthRepository.AlicePassword,
            newPassword = NewPassword,
            confirmNewPassword = NewPassword,
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        AssertUnchanged(Alice, FakeAuthRepository.AliceHash);
    }

    [Fact]
    public async Task JwtUserNotInDatabase_Returns404()
    {
        var response = await ChangeAsync("ghost@example.com", "whatever", NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- helpers ----------

    private void AssertUnchanged(string userId, string expectedHash)
    {
        Assert.Equal(expectedHash, HashOf(userId));
        Assert.False(Repo.PasswordUpdatedTimes.ContainsKey(userId));
    }

    private Task<HttpResponseMessage> ChangeAsync(string userId, string currentPassword, string newPassword, string? confirmNewPassword) =>
        SendAsync(userId, new { currentPassword, newPassword, confirmNewPassword });

    private async Task<HttpResponseMessage> SendAsync(string userId, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _factory.CreateAccessToken(userId));
        return await _client.SendAsync(request);
    }

    private static async Task<string?> CodeOf(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("code").GetString();
    }
}
