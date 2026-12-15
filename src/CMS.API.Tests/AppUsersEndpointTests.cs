using System.Net;
using System.Net.Http.Json;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>
/// Endpoint tests for /api/appUsers and /api/lookups/appRoles. A fresh factory (and fake repositories)
/// is created per test, so tests are independent of each other and of SQL Server.
/// </summary>
public sealed class AppUsersEndpointTests : IDisposable
{
    private const string Alice = "alice@example.com";
    private const string Bob = "bob@example.com";
    private const string Carol = "carol@example.com";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public AppUsersEndpointTests() => _client = _factory.CreateClient();

    private FakeAppUserRepository Repository =>
        (FakeAppUserRepository)_factory.Services.GetRequiredService<IAppUserRepository>();

    private IPasswordHasher Hasher => _factory.Services.GetRequiredService<IPasswordHasher>();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- List ----------

    [Fact]
    public async Task GetAll_ReturnsAllUsersOrderedByUserId_WithRoles()
    {
        var users = await _client.GetFromJsonAsync<List<AppUser>>("/api/appUsers");

        Assert.NotNull(users);
        Assert.Equal([Alice, Bob, Carol], users.Select(u => u.UserId));
        Assert.Equal(2, users[0].RoleCount);
        Assert.Equal(["Admin", "User"], users[0].Roles.Select(r => r.RoleId));
        Assert.Equal("Administrator", users[0].Roles[0].RoleName);
        Assert.Empty(users[2].Roles);
    }

    [Fact]
    public async Task GetAll_NeverExposesPasswordData()
    {
        var json = await _client.GetStringAsync("/api/appUsers");

        Assert.Contains("\"userId\":\"alice@example.com\"", json);
        Assert.Contains("\"isActive\":true", json);
        Assert.Contains("\"passwordUpdatedTime\"", json);
        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("seed-hash", json);
    }

    // ---------- Filter ----------

    [Fact]
    public async Task Query_EmptyFilter_ReturnsAllUsers()
    {
        var users = await PostQueryAsync(new AppUserQuery());

        Assert.Equal(3, users.Count);
    }

    [Theory]
    [InlineData("BOB@", Bob)]     // UserId, case-insensitive
    [InlineData("wang", Carol)]   // UserName
    public async Task Query_Keyword_MatchesIdOrName(string keyword, string expectedUserId)
    {
        var users = await PostQueryAsync(new AppUserQuery { Keyword = keyword });

        Assert.Equal(expectedUserId, Assert.Single(users).UserId);
    }

    [Theory]
    [InlineData(true, new[] { Alice, Bob })]
    [InlineData(false, new[] { Carol })]
    public async Task Query_IsActive_Filters(bool isActive, string[] expected)
    {
        var users = await PostQueryAsync(new AppUserQuery { IsActive = isActive });

        Assert.Equal(expected, users.Select(u => u.UserId));
    }

    [Fact]
    public async Task Query_RoleId_ReturnsUsersInRole()
    {
        var admins = await PostQueryAsync(new AppUserQuery { RoleId = "Admin" });
        var users = await PostQueryAsync(new AppUserQuery { RoleId = "User" });

        Assert.Equal([Alice], admins.Select(u => u.UserId));
        Assert.Equal([Alice, Bob], users.Select(u => u.UserId));
    }

    [Fact]
    public async Task Query_CombinedFilters_AreAnded()
    {
        var users = await PostQueryAsync(new AppUserQuery { Keyword = "example.com", IsActive = true, RoleId = "Admin" });

        Assert.Equal(Alice, Assert.Single(users).UserId);
    }

    [Fact]
    public async Task Query_NoMatch_ReturnsEmptyList()
    {
        var users = await PostQueryAsync(new AppUserQuery { Keyword = "nobody" });

        Assert.Empty(users);
    }

    // ---------- View ----------

    [Fact]
    public async Task GetById_ExistingUser_ReturnsUserWithRoles()
    {
        var user = await _client.GetFromJsonAsync<AppUser>($"/api/appUsers/{Uri.EscapeDataString(Alice)}");

        Assert.NotNull(user);
        Assert.Equal(1, user.Pkid);
        Assert.Equal("Alice Chen", user.UserName);
        Assert.True(user.IsActive);
        Assert.Equal(new DateTime(2026, 1, 2, 3, 4, 5), user.PasswordUpdatedTime);
        Assert.Equal(["Admin", "User"], user.Roles.Select(r => r.RoleId));
    }

    [Fact]
    public async Task GetById_UnknownUser_Returns404()
    {
        var response = await _client.GetAsync("/api/appUsers/nobody");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Add ----------

    [Fact]
    public async Task Create_ValidRequest_Returns201_PersistsRoles_AndHashesPassword()
    {
        var request = new AppUserRequest
        {
            UserId = "dave@example.com",
            UserName = "Dave Wu",
            IsActive = true,
            Password = "S3cret-pass",
            RoleIds = ["editor", "User", "USER"],
        };

        var response = await _client.PostAsJsonAsync("/api/appUsers", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.EndsWith("/api/appUsers/dave@example.com", Uri.UnescapeDataString(response.Headers.Location!.AbsolutePath), StringComparison.OrdinalIgnoreCase);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("S3cret-pass", body);
        Assert.DoesNotContain("password\":\"", body, StringComparison.OrdinalIgnoreCase);

        var fetched = await _client.GetFromJsonAsync<AppUser>("/api/appUsers/dave@example.com");
        Assert.Equal("Dave Wu", fetched!.UserName);
        // role ids are de-duplicated and rewritten to their stored casing
        Assert.Equal(["Editor", "User"], fetched.Roles.Select(r => r.RoleId));
        Assert.NotNull(fetched.PasswordUpdatedTime);

        var storedHash = Repository.PasswordHashes["dave@example.com"];
        Assert.NotEqual("S3cret-pass", storedHash);
        Assert.True(Hasher.Verify(storedHash, "S3cret-pass"));
        Assert.False(Hasher.Verify(storedHash, "wrong-password"));
    }

    [Fact]
    public async Task Create_WithoutRoles_IsAllowed()
    {
        var request = new AppUserRequest { UserId = "erin", UserName = "Erin", Password = "S3cret-pass" };

        var response = await _client.PostAsJsonAsync("/api/appUsers", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<AppUser>();
        Assert.Empty(created!.Roles);
    }

    [Fact]
    public async Task Create_DuplicateUserId_Returns409()
    {
        var request = new AppUserRequest { UserId = Alice, UserName = "Another Alice", Password = "S3cret-pass" };

        var response = await _client.PostAsJsonAsync("/api/appUsers", request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("seed-hash-alice", Repository.PasswordHashes[Alice]);
    }

    [Theory]
    [InlineData("", "Name", "S3cret-pass")]   // missing UserId
    [InlineData("id", "", "S3cret-pass")]     // missing UserName
    [InlineData("id", "Name", null)]          // password required on create
    [InlineData("id", "Name", "")]            // password required on create
    [InlineData("id", "Name", "short")]       // password too short
    public async Task Create_InvalidRequest_Returns400(string userId, string userName, string? password)
    {
        var request = new AppUserRequest { UserId = userId, UserName = userName, Password = password };

        var response = await _client.PostAsJsonAsync("/api/appUsers", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_UnknownRole_Returns400AndCreatesNothing()
    {
        var request = new AppUserRequest { UserId = "frank", UserName = "Frank", Password = "S3cret-pass", RoleIds = ["Admin", "Ghost"] };

        var response = await _client.PostAsJsonAsync("/api/appUsers", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Ghost", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/appUsers/frank")).StatusCode);
    }

    // ---------- Edit ----------

    [Fact]
    public async Task Update_WithoutPassword_UpdatesFieldsAndRoles_KeepsPassword()
    {
        var request = new AppUserRequest { UserId = Bob, UserName = "Robert Lin", IsActive = false, Password = null, RoleIds = ["Admin", "Editor"] };

        var response = await _client.PutAsJsonAsync("/api/appUsers", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<AppUser>();
        Assert.Equal("Robert Lin", updated!.UserName);
        Assert.False(updated.IsActive);
        Assert.Equal(2, updated.Pkid);
        // roles are replaced, not merged
        Assert.Equal(["Admin", "Editor"], updated.Roles.Select(r => r.RoleId));
        Assert.Equal(2, updated.RoleCount);

        Assert.Equal("seed-hash-bob", Repository.PasswordHashes[Bob]);
        Assert.Null(updated.PasswordUpdatedTime);
    }

    [Fact]
    public async Task Update_WithPassword_ChangesHashAndTimestamp()
    {
        var request = new AppUserRequest { UserId = Bob, UserName = "Bob Lin", IsActive = true, Password = "N3w-password", RoleIds = ["User"] };

        var response = await _client.PutAsJsonAsync("/api/appUsers", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<AppUser>();
        Assert.NotNull(updated!.PasswordUpdatedTime);
        Assert.True(Hasher.Verify(Repository.PasswordHashes[Bob], "N3w-password"));
    }

    [Fact]
    public async Task Update_EmptyRoleList_RemovesAllRoles()
    {
        var request = new AppUserRequest { UserId = Alice, UserName = "Alice Chen", IsActive = true, RoleIds = [] };

        var response = await _client.PutAsJsonAsync("/api/appUsers", request);

        var updated = await response.Content.ReadFromJsonAsync<AppUser>();
        Assert.Empty(updated!.Roles);
    }

    [Fact]
    public async Task Update_UnknownUser_Returns404()
    {
        var request = new AppUserRequest { UserId = "nobody", UserName = "Nobody" };

        var response = await _client.PutAsJsonAsync("/api/appUsers", request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("", null, null)]          // missing UserName
    [InlineData("Bob", "short", null)]    // password too short
    [InlineData("Bob", null, "Ghost")]    // unknown role
    public async Task Update_InvalidRequest_Returns400AndChangesNothing(string userName, string? password, string? roleId)
    {
        var request = new AppUserRequest { UserId = Bob, UserName = userName, Password = password, RoleIds = roleId is null ? [] : [roleId] };

        var response = await _client.PutAsJsonAsync("/api/appUsers", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var bob = await _client.GetFromJsonAsync<AppUser>($"/api/appUsers/{Bob}");
        Assert.Equal("Bob Lin", bob!.UserName);
        Assert.Equal(["User"], bob.Roles.Select(r => r.RoleId));
        Assert.Equal("seed-hash-bob", Repository.PasswordHashes[Bob]);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_ExistingUser_Returns204AndRemoves()
    {
        var response = await _client.DeleteAsync($"/api/appUsers/{Alice}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/appUsers/{Alice}")).StatusCode);
    }

    [Fact]
    public async Task Delete_UnknownUser_Returns404()
    {
        var response = await _client.DeleteAsync("/api/appUsers/nobody");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Lookup ----------

    [Fact]
    public async Task Lookup_AppRoles_ReturnsSlimListOrderedByRoleId()
    {
        var json = await _client.GetStringAsync("/api/lookups/appRoles");
        var roles = await _client.GetFromJsonAsync<List<AppRoleLookup>>("/api/lookups/appRoles");

        Assert.NotNull(roles);
        Assert.Equal(["Admin", "Editor", "User"], roles.Select(r => r.RoleId));
        Assert.Equal("Content Editor", roles[1].RoleName);
        Assert.DoesNotContain("permissionLevel", json);
    }

    private async Task<List<AppUser>> PostQueryAsync(AppUserQuery query)
    {
        var response = await _client.PostAsJsonAsync("/api/appUsers/query", query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<AppUser>>())!;
    }
}
