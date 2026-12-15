using System.Net;
using System.Net.Http.Json;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>
/// Endpoint tests for /api/appRoles. A fresh factory (and fake repository) is created per test,
/// so tests are independent of each other and of SQL Server.
/// </summary>
public sealed class AppRolesEndpointTests : IDisposable
{
    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public AppRolesEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- List ----------

    [Fact]
    public async Task GetAll_ReturnsAllRolesOrderedByRoleId()
    {
        var roles = await _client.GetFromJsonAsync<List<AppRole>>("/api/appRoles");

        Assert.NotNull(roles);
        Assert.Equal(["Admin", "Editor", "User"], roles.Select(r => r.RoleId));
        Assert.Equal(3, roles[0].UserCount);
    }

    [Fact]
    public async Task GetAll_UsesCamelCaseJson()
    {
        var json = await _client.GetStringAsync("/api/appRoles");

        Assert.Contains("\"roleId\":\"Admin\"", json);
        Assert.Contains("\"permissionLevel\":1", json);
        Assert.Contains("\"userCount\":3", json);
    }

    // ---------- Filter ----------

    [Fact]
    public async Task Query_EmptyFilter_ReturnsAllRoles()
    {
        var roles = await PostQueryAsync(new AppRoleQuery());

        Assert.Equal(3, roles.Count);
    }

    [Theory]
    [InlineData("admin", "Admin")]      // RoleId / RoleName, case-insensitive
    [InlineData("Content", "Editor")]   // RoleName
    [InlineData("一般", "User")]         // Description
    public async Task Query_Keyword_MatchesIdNameOrDescription(string keyword, string expectedRoleId)
    {
        var roles = await PostQueryAsync(new AppRoleQuery { Keyword = keyword });

        var role = Assert.Single(roles);
        Assert.Equal(expectedRoleId, role.RoleId);
    }

    [Fact]
    public async Task Query_PermissionLevelRange_FiltersInclusive()
    {
        var roles = await PostQueryAsync(new AppRoleQuery { PermissionLevelMin = 50, PermissionLevelMax = 100 });

        Assert.Equal(["Editor", "User"], roles.Select(r => r.RoleId));
    }

    [Fact]
    public async Task Query_NoMatch_ReturnsEmptyList()
    {
        var roles = await PostQueryAsync(new AppRoleQuery { Keyword = "no-such-role" });

        Assert.Empty(roles);
    }

    // ---------- View ----------

    [Fact]
    public async Task GetById_ExistingRole_ReturnsRole()
    {
        var role = await _client.GetFromJsonAsync<AppRole>("/api/appRoles/Admin");

        Assert.NotNull(role);
        Assert.Equal(1, role.Pkid);
        Assert.Equal("Administrator", role.RoleName);
        Assert.Equal(1, role.PermissionLevel);
        Assert.Equal("系統管理員", role.Description);
    }

    [Fact]
    public async Task GetById_UnknownRole_Returns404()
    {
        var response = await _client.GetAsync("/api/appRoles/Nobody");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Add ----------

    [Fact]
    public async Task Create_ValidRequest_Returns201AndPersists()
    {
        var request = new AppRoleRequest { RoleId = "Auditor", RoleName = "Auditor", PermissionLevel = 30, Description = "稽核" };

        var response = await _client.PostAsJsonAsync("/api/appRoles", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.EndsWith("/api/appRoles/Auditor", response.Headers.Location?.AbsolutePath, StringComparison.OrdinalIgnoreCase);

        var created = await response.Content.ReadFromJsonAsync<AppRole>();
        Assert.NotNull(created);
        Assert.True(created.Pkid > 0);
        Assert.Equal("Auditor", created.RoleId);

        var fetched = await _client.GetFromJsonAsync<AppRole>("/api/appRoles/Auditor");
        Assert.Equal(30, fetched!.PermissionLevel);
        Assert.Equal("稽核", fetched.Description);
    }

    [Fact]
    public async Task Create_DuplicateRoleId_Returns409()
    {
        var request = new AppRoleRequest { RoleId = "Admin", RoleName = "Another admin", PermissionLevel = 1 };

        var response = await _client.PostAsJsonAsync("/api/appRoles", request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("", "Name")]
    [InlineData("Id", "")]
    public async Task Create_MissingRequiredField_Returns400(string roleId, string roleName)
    {
        var request = new AppRoleRequest { RoleId = roleId, RoleName = roleName, PermissionLevel = 100 };

        var response = await _client.PostAsJsonAsync("/api/appRoles", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_RoleNameTooLong_Returns400()
    {
        var request = new AppRoleRequest { RoleId = "Long", RoleName = new string('x', 201), PermissionLevel = 100 };

        var response = await _client.PostAsJsonAsync("/api/appRoles", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Edit ----------

    [Fact]
    public async Task Update_ExistingRole_Returns200AndPersists()
    {
        var request = new AppRoleRequest { RoleId = "User", RoleName = "Member", PermissionLevel = 90, Description = null };

        var response = await _client.PutAsJsonAsync("/api/appRoles", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<AppRole>();
        Assert.Equal("Member", updated!.RoleName);

        var fetched = await _client.GetFromJsonAsync<AppRole>("/api/appRoles/User");
        Assert.Equal("Member", fetched!.RoleName);
        Assert.Equal(90, fetched.PermissionLevel);
        Assert.Null(fetched.Description);
        Assert.Equal(2, fetched.Pkid);
    }

    [Fact]
    public async Task Update_UnknownRole_Returns404()
    {
        var request = new AppRoleRequest { RoleId = "Nobody", RoleName = "Nobody", PermissionLevel = 100 };

        var response = await _client.PutAsJsonAsync("/api/appRoles", request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_MissingRoleName_Returns400()
    {
        var request = new AppRoleRequest { RoleId = "User", RoleName = "", PermissionLevel = 100 };

        var response = await _client.PutAsJsonAsync("/api/appRoles", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_RoleWithoutUsers_Returns204AndRemoves()
    {
        var response = await _client.DeleteAsync("/api/appRoles/Editor");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/appRoles/Editor")).StatusCode);
    }

    [Fact]
    public async Task Delete_RoleWithUsers_Returns409()
    {
        var response = await _client.DeleteAsync("/api/appRoles/Admin");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_UnknownRole_Returns404()
    {
        var response = await _client.DeleteAsync("/api/appRoles/Nobody");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Cross-cutting ----------

    [Fact]
    public async Task Cors_AllowsLocalhostOrigin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/appRoles");
        request.Headers.Add("Origin", "http://localhost:4200");

        var response = await _client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Equal("http://localhost:4200", Assert.Single(values));
    }

    [Fact]
    public async Task Cors_RejectsNonLocalOrigin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/appRoles");
        request.Headers.Add("Origin", "https://example.com");

        var response = await _client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Swagger_DocumentIsServed()
    {
        var json = await _client.GetStringAsync("/swagger/v1/swagger.json");

        Assert.Contains("/api/appRoles", json);
    }

    private async Task<List<AppRole>> PostQueryAsync(AppRoleQuery query)
    {
        var response = await _client.PostAsJsonAsync("/api/appRoles/query", query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<AppRole>>())!;
    }
}
