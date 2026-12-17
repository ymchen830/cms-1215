using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>
/// Endpoint tests for GET / PUT /api/auth/profile: a user reads and renames only themselves,
/// identified by the JWT. A fresh factory (and fakes) is created per test.
/// </summary>
public sealed class ProfileEndpointTests : IDisposable
{
    private static readonly string[] AdminOnly = ["Admin"];

    private const string ProfileUrl = "/api/Auth/profile";
    private const string Alice = "alice@example.com";
    private const string Bob = "bob@example.com";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public ProfileEndpointTests() => _client = _factory.CreateAnonymousClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private FakeAuthRepository Users => (FakeAuthRepository)_factory.Services.GetRequiredService<IAuthRepository>();

    private string UserNameOf(string userId) => Users.Users.Single(u => u.UserId == userId).UserName;

    // ---------- GET ----------

    [Fact]
    public async Task GetProfile_ReturnsTheJwtUser_WithRolesFromTheDatabase()
    {
        var response = await SendAsync(HttpMethod.Get, TokenFor(Alice));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<UserProfile>();
        Assert.Equal(Alice, profile!.UserId);
        Assert.Equal("Alice Chen", profile.UserName);
        Assert.Equal(["Admin", "User"], profile.RoleIds);
    }

    [Fact]
    public async Task GetProfile_HasNoPasswordData()
    {
        var response = await SendAsync(HttpMethod.Get, TokenFor(Alice));
        var body = await response.Content.ReadAsStringAsync();

        using var json = System.Text.Json.JsonDocument.Parse(body);
        Assert.Equal(["userId", "userName", "roleIds"], json.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.DoesNotContain(FakeAuthRepository.AliceHash, body, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- PUT: success ----------

    [Fact]
    public async Task UpdateProfile_UpdatesUserNameOfTheJwtUser()
    {
        var response = await SendAsync(HttpMethod.Put, TokenFor(Alice), new { userName = "Alice Wu" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<UserProfile>();
        Assert.Equal(Alice, profile!.UserId);
        Assert.Equal("Alice Wu", profile.UserName);
        Assert.Equal("Alice Wu", UserNameOf(Alice));
        Assert.Equal("Bob Lin", UserNameOf(Bob));
    }

    [Fact]
    public async Task UpdateProfile_TrimsUserName()
    {
        var response = await SendAsync(HttpMethod.Put, TokenFor(Alice), new { userName = "  Alice Wu \t" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Alice Wu", UserNameOf(Alice));
    }

    [Fact]
    public async Task UpdateProfile_IgnoresUserIdInTheBody()
    {
        // Signed in as Alice, but the body names Bob: only Alice may change, and her UserId stays the same.
        var response = await SendAsync(HttpMethod.Put, TokenFor(Alice), new { userId = Bob, userName = "Hacked" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<UserProfile>();
        Assert.Equal(Alice, profile!.UserId);
        Assert.Equal("Hacked", UserNameOf(Alice));
        Assert.Equal("Bob Lin", UserNameOf(Bob));
        Assert.DoesNotContain(Users.Users, u => u.UserId == "Hacked");
        Assert.Equal(3, Users.Users.Count);
    }

    [Fact]
    public async Task UpdateProfile_IgnoresRolesAndIsActiveInTheBody()
    {
        var response = await SendAsync(HttpMethod.Put, TokenFor(Bob),
            new { userName = "Bob Lin 2", roleIds = AdminOnly, isActive = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<UserProfile>();
        Assert.Empty(profile!.RoleIds);
        Assert.False(Users.Roles.ContainsKey(Bob));
        Assert.True(Users.Users.Single(u => u.UserId == Bob).IsActive);
    }

    // ---------- PUT: rejected ----------

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" \t\n ")]
    public async Task UpdateProfile_EmptyOrWhitespaceUserName_Returns400AndChangesNothing(string userName)
    {
        var response = await SendAsync(HttpMethod.Put, TokenFor(Alice), new { userName });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("UserName", await response.Content.ReadAsStringAsync());
        Assert.Equal("Alice Chen", UserNameOf(Alice));
    }

    [Fact]
    public async Task UpdateProfile_MissingUserName_Returns400()
    {
        var response = await SendAsync(HttpMethod.Put, TokenFor(Alice), new { userId = Alice });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Alice Chen", UserNameOf(Alice));
    }

    [Fact]
    public async Task UpdateProfile_UserNameLongerThan200_Returns400()
    {
        var response = await SendAsync(HttpMethod.Put, TokenFor(Alice), new { userName = new string('x', 201) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Alice Chen", UserNameOf(Alice));
    }

    [Fact]
    public async Task UpdateProfile_WithoutToken_Returns401AndChangesNothing()
    {
        var response = await _client.PutAsJsonAsync(ProfileUrl, new { userId = Alice, userName = "Anonymous" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Alice Chen", UserNameOf(Alice));
    }

    [Fact]
    public async Task GetProfile_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync(ProfileUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Profile_JwtUserNotInDatabase_Returns404()
    {
        var token = TokenFor("ghost@example.com");

        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Put, token, new { userName = "Ghost" })).StatusCode);
    }

    // ---------- helpers ----------

    private string TokenFor(string userId) => _factory.CreateAccessToken(userId, "name-in-token");

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, ProfileUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request);
    }
}
