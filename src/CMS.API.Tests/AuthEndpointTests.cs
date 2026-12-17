using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for POST /api/auth/login. A fresh factory (and fakes) is created per test.</summary>
public sealed class AuthEndpointTests : IDisposable
{
    private const string LoginUrl = "/api/Auth/login";
    private const string Alice = "alice@example.com";
    private const string Bob = "bob@example.com";
    private const string Carol = "carol@example.com";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public AuthEndpointTests() => _client = _factory.CreateClient();

    private FakeSysConfigRepository SysConfig =>
        (FakeSysConfigRepository)_factory.Services.GetRequiredService<ISysConfigRepository>();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- Success ----------

    [Fact]
    public async Task Login_ValidActiveUser_Returns200WithProfileAndToken()
    {
        var response = await LoginAsync(Alice, FakeAuthRepository.AlicePassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.Equal(Alice, profile!.UserId);
        Assert.Equal("Alice Chen", profile.UserName);
        Assert.NotNull(profile.AccessToken);
        Assert.Equal(3, profile.AccessToken.Split('.').Length);
    }

    [Fact]
    public async Task Login_ResponseHasOnlyProfileFields_AndNoPasswordData()
    {
        var response = await LoginAsync(Alice, FakeAuthRepository.AlicePassword);
        var body = await response.Content.ReadAsStringAsync();

        using var json = System.Text.Json.JsonDocument.Parse(body);
        Assert.Equal(["userId", "userName", "accessToken", "mustChangePassword"], json.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.False(json.RootElement.GetProperty("mustChangePassword").GetBoolean());
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(FakeAuthRepository.AliceHash, body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(FakeAuthRepository.AlicePassword, body);

        // nor inside the token payload
        var payload = ReadToken(json.RootElement.GetProperty("accessToken").GetString()!).Payload.SerializeToJson();
        Assert.DoesNotContain("password", payload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(FakeAuthRepository.AliceHash, payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_StoredHashInLowerCaseHex_StillMatches()
    {
        var response = await LoginAsync(Bob, FakeAuthRepository.BobPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- Default password: must change it before signing in ----------

    [Fact]
    public async Task Login_DefaultPassword_Returns200MustChangePasswordWithoutToken()
    {
        UseDefaultPassword(Alice);

        var response = await LoginAsync(Alice, FakeSysConfigRepository.DefaultPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using var json = System.Text.Json.JsonDocument.Parse(body);
        Assert.Equal(["userId", "userName", "mustChangePassword"], json.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal(Alice, json.RootElement.GetProperty("userId").GetString());
        Assert.Equal("Alice Chen", json.RootElement.GetProperty("userName").GetString());
        Assert.True(json.RootElement.GetProperty("mustChangePassword").GetBoolean());
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(DefaultPasswordProvider.Sha256Hex(FakeSysConfigRepository.DefaultPassword), body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_DefaultPasswordStoredInLowerCaseHex_StillMustChangePassword()
    {
        UseDefaultPassword(Alice, lowerCase: true);

        var response = await LoginAsync(Alice, FakeSysConfigRepository.DefaultPassword);

        var profile = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.True(profile!.MustChangePassword);
        Assert.Null(profile.AccessToken);
    }

    [Fact]
    public async Task Login_AfterDefaultPasswordChanged_UserStillOnOldDefault_MustChangePassword()
    {
        // The stored hash is compared with the *current* default password, read at runtime.
        const string newDefault = "N3w-Default!";
        SysConfig.Values["appConfig"] =
            $$"""{"defaultPassword":"{{newDefault}}","symmetricSecurityKey":"{{FakeSysConfigRepository.SymmetricSecurityKey}}"}""";
        Auth.Users.Single(u => u.UserId == Alice).PasswordHash = DefaultPasswordProvider.Sha256Hex(newDefault);

        var response = await LoginAsync(Alice, newDefault);

        var profile = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.True(profile!.MustChangePassword);
        Assert.Null(profile.AccessToken);
    }

    [Fact]
    public async Task Login_DefaultPassword_WrongPassword_Returns401()
    {
        UseDefaultPassword(Alice);

        var response = await LoginAsync(Alice, "wrong-password");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("""{"message":"Invalid credentials."}""", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_DefaultPassword_InactiveUser_Returns401()
    {
        UseDefaultPassword(Carol);

        var response = await LoginAsync(Carol, FakeSysConfigRepository.DefaultPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("""{"message":"Invalid credentials."}""", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{"symmetricSecurityKey":"test-only-jwt-signing-key-0123456789-abcdef"}""")]
    [InlineData("""{"defaultPassword":"","symmetricSecurityKey":"test-only-jwt-signing-key-0123456789-abcdef"}""")]
    [InlineData("not json")]
    public async Task Login_DefaultPasswordNotConfigured_Returns500WithoutToken(string? appConfig)
    {
        if (appConfig is null)
        {
            SysConfig.Values.Remove("appConfig");
        }
        else
        {
            SysConfig.Values["appConfig"] = appConfig;
        }

        var response = await LoginAsync(Alice, FakeAuthRepository.AlicePassword);

        await ExceptionHandlingTests.AssertGenericErrorAsync(response);
    }

    // ---------- Token ----------

    [Fact]
    public async Task Login_Token_CarriesUserIdUserNameAndRoleClaims()
    {
        var token = ReadToken(await LoginTokenAsync(Alice, FakeAuthRepository.AlicePassword));

        Assert.Equal(Alice, token.Subject);
        Assert.Equal("Alice Chen", token.Claims.Single(c => c.Type == "name").Value);
        Assert.Equal(["Admin", "User"], token.Claims.Where(c => c.Type == "role").Select(c => c.Value).Order());
    }

    [Fact]
    public async Task Login_UserWithoutRoles_TokenHasNoRoleClaims()
    {
        var token = ReadToken(await LoginTokenAsync(Bob, FakeAuthRepository.BobPassword));

        Assert.DoesNotContain(token.Claims, c => c.Type == "role");
    }

    [Fact]
    public async Task Login_Token_ExpiresAbout24HoursAfterIssue()
    {
        var before = DateTime.UtcNow;
        var token = ReadToken(await LoginTokenAsync(Alice, FakeAuthRepository.AlicePassword));
        var after = DateTime.UtcNow;

        Assert.Equal(TimeSpan.FromHours(24), token.ValidTo - token.IssuedAt);
        Assert.InRange(token.ValidTo, before.AddHours(24).AddSeconds(-2), after.AddHours(24).AddSeconds(2));
    }

    [Fact]
    public async Task Login_Token_IsSignedWithSysConfigKey()
    {
        var accessToken = await LoginTokenAsync(Alice, FakeAuthRepository.AlicePassword);

        AssertSignedWith(accessToken, FakeSysConfigRepository.SymmetricSecurityKey);
        Assert.Throws<SecurityTokenSignatureKeyNotFoundException>(() =>
            AssertSignedWith(accessToken, "a-completely-different-key-of-sufficient-length!"));
    }

    [Fact]
    public async Task Login_SigningKeyIsReadAtRuntime()
    {
        const string rotatedKey = "rotated-signing-key-0123456789-abcdefghij";
        SysConfig.Values["appConfig"] =
            $$"""{"defaultPassword":"{{FakeSysConfigRepository.DefaultPassword}}","symmetricSecurityKey":"{{rotatedKey}}"}""";

        var accessToken = await LoginTokenAsync(Alice, FakeAuthRepository.AlicePassword);

        AssertSignedWith(accessToken, rotatedKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{"siteName":"CMS"}""")]
    [InlineData("""{"symmetricSecurityKey":"too-short"}""")]
    public async Task Login_SigningKeyNotConfigured_Returns500WithoutToken(string? appConfig)
    {
        if (appConfig is null)
        {
            SysConfig.Values.Remove("appConfig");
        }
        else
        {
            SysConfig.Values["appConfig"] = appConfig;
        }

        var response = await LoginAsync(Alice, FakeAuthRepository.AlicePassword);

        await ExceptionHandlingTests.AssertGenericErrorAsync(response);
    }

    // ---------- Failures: all give the same 401 ----------

    [Theory]
    [InlineData(Alice, "wrong-password")]                    // wrong password
    [InlineData(Alice, "")]                                  // empty password
    [InlineData("nobody@example.com", "Alice-Pa55!")]        // unknown UserId
    [InlineData("", "Alice-Pa55!")]                          // empty UserId
    [InlineData("ALICE@example.com", "Alice-Pa55!")]         // UserId must match exactly (case)
    [InlineData("alice@example.com ", "Alice-Pa55!")]        // UserId must match exactly (trailing space)
    [InlineData(Carol, FakeAuthRepository.CarolPassword)]    // IsActive = 0, correct password
    public async Task Login_InvalidCredentials_Returns401WithGenericMessage(string userId, string password)
    {
        var response = await LoginAsync(userId, password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal("""{"message":"Invalid credentials."}""", body);
    }

    [Fact]
    public async Task Login_PasswordHashSentAsPassword_Returns401()
    {
        var response = await LoginAsync(Alice, FakeAuthRepository.AliceHash);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- helpers ----------

    private FakeAuthRepository Auth =>
        (FakeAuthRepository)_factory.Services.GetRequiredService<IAuthRepository>();

    private void UseDefaultPassword(string userId, bool lowerCase = false)
    {
        var hash = DefaultPasswordProvider.Sha256Hex(FakeSysConfigRepository.DefaultPassword);
        Auth.Users.Single(u => u.UserId == userId).PasswordHash = lowerCase ? hash.ToLowerInvariant() : hash;
    }

    private Task<HttpResponseMessage> LoginAsync(string userId, string password) =>
        _client.PostAsJsonAsync(LoginUrl, new { userId, password });

    private async Task<string> LoginTokenAsync(string userId, string password)
    {
        var response = await LoginAsync(userId, password);
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        Assert.NotNull(login.AccessToken);
        return login.AccessToken;
    }

    private static JwtSecurityToken ReadToken(string accessToken) =>
        new JwtSecurityTokenHandler().ReadJwtToken(accessToken);

    private static void AssertSignedWith(string accessToken, string key)
    {
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
        };
        new JwtSecurityTokenHandler().ValidateToken(accessToken, parameters, out _);
    }
}
