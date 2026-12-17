using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using CMS.API.Controllers;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace CMS.API.Tests;

/// <summary>
/// JWT authorization: every controller requires a valid Bearer token except AuthController.
/// A fresh factory (and fakes) is created per test.
/// </summary>
public sealed class AuthorizationTests : IDisposable
{
    private const string ProtectedUrl = "/api/partners";
    private const string LoginUrl = "/api/Auth/login";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _anonymous;

    public AuthorizationTests() => _anonymous = _factory.CreateAnonymousClient();

    public void Dispose()
    {
        _anonymous.Dispose();
        _factory.Dispose();
    }

    /// <summary>One GET endpoint from every protected controller.</summary>
    public static TheoryData<string> ProtectedGetUrls =>
    new()
    {
        "/api/appRoles",
        "/api/appUsers",
        "/api/publishStatuses",
        "/api/partners",
        "/api/courseGroups",
        "/api/courses",
        "/api/featuredPromoItems",
        "/api/lookups/appRoles",
        "/api/lookups/appUsers",
        "/api/rowaudit?tableName=Course&pkid=1",
        "/api/menus/mine",
    };

    // ---------- 401 without a valid token ----------

    [Theory]
    [MemberData(nameof(ProtectedGetUrls))]
    public async Task ProtectedEndpoint_WithoutToken_Returns401(string url)
    {
        var response = await _anonymous.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
    }

    [Fact]
    public async Task ProtectedWrite_WithoutToken_Returns401()
    {
        var response = await _anonymous.PostAsJsonAsync("/api/appRoles/query", new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("not-a-jwt")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.e30.c2lnbmF0dXJl")]
    public async Task ProtectedEndpoint_MalformedToken_Returns401(string token)
    {
        var response = await SendAsync(ProtectedUrl, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_TokenSignedWithAnotherKey_Returns401()
    {
        var token = BuildToken("a-completely-different-key-of-sufficient-length!", DateTime.UtcNow.AddHours(1));

        var response = await SendAsync(ProtectedUrl, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_ExpiredToken_Returns401()
    {
        var token = BuildToken(FakeSysConfigRepository.SymmetricSecurityKey, DateTime.UtcNow.AddMinutes(-10));

        var response = await SendAsync(ProtectedUrl, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_TokenWithoutBearerScheme_Returns401()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ProtectedUrl);
        request.Headers.TryAddWithoutValidation("Authorization", _factory.CreateAccessToken());

        var response = await _anonymous.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_AfterSigningKeyRotated_OldTokenReturns401()
    {
        var oldToken = _factory.CreateAccessToken();
        SysConfig.Values["appConfig"] = """{"symmetricSecurityKey":"rotated-signing-key-0123456789-abcdefghij"}""";

        var response = await SendAsync(ProtectedUrl, oldToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_SigningKeyMissingFromSysConfig_Returns401()
    {
        var token = _factory.CreateAccessToken();
        SysConfig.Values.Remove("appConfig");

        var response = await SendAsync(ProtectedUrl, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- 200 with a valid token ----------

    [Theory]
    [MemberData(nameof(ProtectedGetUrls))]
    public async Task ProtectedEndpoint_WithValidToken_Returns200(string url)
    {
        var response = await SendAsync(url, _factory.CreateAccessToken(roleIds: "Admin"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithTokenFromLogin_Returns200()
    {
        var login = await _anonymous.PostAsJsonAsync(LoginUrl,
            new { userId = "alice@example.com", password = FakeAuthRepository.AlicePassword });
        login.EnsureSuccessStatusCode();
        var profile = await login.Content.ReadFromJsonAsync<LoginResponse>();

        Assert.NotNull(profile);
        Assert.NotNull(profile.AccessToken);
        var response = await SendAsync(ProtectedUrl, profile.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_TokenSignedWithRotatedKey_Returns200()
    {
        SysConfig.Values["appConfig"] = """{"symmetricSecurityKey":"rotated-signing-key-0123456789-abcdefghij"}""";

        var response = await SendAsync(ProtectedUrl, _factory.CreateAccessToken());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- AuthController stays anonymous ----------

    [Fact]
    public async Task Login_WithoutToken_IsAllowed()
    {
        var response = await _anonymous.PostAsJsonAsync(LoginUrl,
            new { userId = "alice@example.com", password = FakeAuthRepository.AlicePassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithInvalidToken_IsStillAllowed()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, LoginUrl)
        {
            Content = JsonContent.Create(new { userId = "alice@example.com", password = FakeAuthRepository.AlicePassword }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "expired-or-garbage");

        var response = await _anonymous.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPasswordWithoutToken_Returns401FromController()
    {
        var response = await _anonymous.PostAsJsonAsync(LoginUrl, new { userId = "alice@example.com", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("""{"message":"Invalid credentials."}""", await response.Content.ReadAsStringAsync());
    }

    /// <summary>Without a JWT, only sign-in, and the agent token report, which needs the API key on the whole controller instead.</summary>
    [Fact]
    public void OnlyAuthController_AllowsAnonymous_ApartFromApiKeyControllers()
    {
        var anonymous = typeof(AuthController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .Where(t => t.GetCustomAttribute<AllowAnonymousAttribute>() is not null
                || t.GetMethods().Any(m => m.GetCustomAttribute<AllowAnonymousAttribute>() is not null))
            .ToList();

        Assert.Equal([nameof(AgentTokenSessionsController), nameof(AuthController)], anonymous.Select(t => t.Name).Order());
        Assert.All(anonymous.Where(t => t != typeof(AuthController)),
            t => Assert.NotNull(t.GetCustomAttribute<AgentReportApiKeyAttribute>()));
    }

    // ---------- helpers ----------

    private FakeSysConfigRepository SysConfig =>
        (FakeSysConfigRepository)_factory.Services.GetRequiredService<ISysConfigRepository>();

    private async Task<HttpResponseMessage> SendAsync(string url, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _anonymous.SendAsync(request);
    }

    private static string BuildToken(string key, DateTime expires)
    {
        var token = new JwtSecurityToken(
            claims: [new Claim("sub", "mallory@example.com"), new Claim("role", "Admin")],
            notBefore: expires.AddHours(-1),
            expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
