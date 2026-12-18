using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using CMS.API.Controllers;
using CMS.API.Infrastructure;
using Microsoft.AspNetCore.Authorization;

namespace CMS.API.Tests;

/// <summary>
/// Role-based authorization: the 系統管理 Admin features (AppRole, AppUser, PublishStatus, menu maintenance, the agent token
/// report and the AppRole lookup)
/// need the "Admin" role claim; other signed-in users get 403. The other features stay open to every signed-in user.
/// </summary>
public sealed class AdminAuthorizationTests : IDisposable
{
    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public AdminAuthorizationTests() => _client = _factory.CreateAnonymousClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    /// <summary>Every Admin-only endpoint: method, url, body (null = none).</summary>
    public static TheoryData<string, string, string?> AdminEndpoints => new()
    {
        { "GET", "/api/appRoles", null },
        { "POST", "/api/appRoles/query", "{}" },
        { "GET", "/api/appRoles/Admin", null },
        { "POST", "/api/appRoles", """{"roleId":"Hacker","roleName":"Hacker","permissionLevel":1}""" },
        { "PUT", "/api/appRoles", """{"roleId":"Admin","roleName":"Hacked","permissionLevel":1}""" },
        { "DELETE", "/api/appRoles/Admin", null },
        { "GET", "/api/appUsers", null },
        { "POST", "/api/appUsers/query", "{}" },
        { "GET", "/api/appUsers/alice@example.com", null },
        { "POST", "/api/appUsers", """{"userId":"mallory@example.com","userName":"Mallory","isActive":true,"roleIds":["Admin"]}""" },
        { "PUT", "/api/appUsers", """{"userId":"tester@example.com","userName":"Tester","isActive":true,"roleIds":["Admin"]}""" },
        { "POST", "/api/appUsers/alice@example.com/reset-password", null },
        { "DELETE", "/api/appUsers/alice@example.com", null },
        { "GET", "/api/publishStatuses", null },
        { "POST", "/api/publishStatuses/query", "{}" },
        { "GET", "/api/publishStatuses/1", null },
        { "DELETE", "/api/publishStatuses/1", null },
        { "GET", "/api/menuGroups", null },
        { "GET", "/api/menuGroups/1", null },
        { "POST", "/api/menuGroups", """{"labelEn":"Hacked","labelZh":"Hacked","icon":"pi pi-home","isActive":true}""" },
        { "PUT", "/api/menuGroups", """{"pkid":1,"labelEn":"Hacked","labelZh":"Hacked","icon":"pi pi-home","isActive":true}""" },
        { "DELETE", "/api/menuGroups/1", null },
        { "PUT", "/api/menuGroups/order", """{"pkids":[4,3,2,1]}""" },
        { "GET", "/api/menuItems", null },
        { "GET", "/api/menuItems/1", null },
        { "POST", "/api/menuItems", """{"menuGroupPkid":1,"labelEn":"Hacked","labelZh":"Hacked","route":"/hacked","icon":"pi pi-home","isActive":true}""" },
        { "PUT", "/api/menuItems", """{"pkid":1,"menuGroupPkid":1,"labelEn":"Hacked","labelZh":"Hacked","route":"/hacked","icon":"pi pi-home","isActive":true}""" },
        { "DELETE", "/api/menuItems/1", null },
        { "PUT", "/api/menuItems/order", """{"menuGroupPkid":3,"pkids":[6,5,7]}""" },
        { "GET", "/api/menuAuthorizations/User", null },
        { "PUT", "/api/menuAuthorizations", """{"roleId":"User","menuItemPkids":[2]}""" },
        { "GET", "/api/lookups/appRoles", null },
        { "GET", "/api/lookups/appUsers", null },
        { "POST", "/api/agent-token-daily/query", "{}" },
        { "POST", "/api/agent-token-daily/summary", """{"usageDateFrom":"2026-12-01","usageDateTo":"2026-12-07"}""" },
    };

    /// <summary>Endpoints every signed-in user may use, whatever their roles.</summary>
    public static TheoryData<string> OpenGetUrls =>
    new()
    {
        "/api/partners",
        "/api/courseGroups",
        "/api/courses",
        "/api/featuredPromoItems",
        "/api/lookups/publishStatuses",
        "/api/lookups/partners",
        "/api/lookups/courseGroups",
        "/api/menus/mine",
    };

    // ---------- Admin-only: 403 for non-Admin ----------

    [Theory]
    [MemberData(nameof(AdminEndpoints))]
    public async Task AdminEndpoint_UserWithoutRoles_Returns403(string method, string url, string? body)
    {
        var response = await SendAsync(method, url, body, _factory.CreateAccessToken());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(AdminEndpoints))]
    public async Task AdminEndpoint_NonAdminRoles_Returns403(string method, string url, string? body)
    {
        var response = await SendAsync(method, url, body, _factory.CreateAccessToken(roleIds: ["User", "Editor"]));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData("Administrators")]
    [InlineData("Admin ")]
    public async Task AdminEndpoint_RoleMustMatchExactly(string role)
    {
        var response = await SendAsync("GET", "/api/appUsers", null, _factory.CreateAccessToken(roleIds: role));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(AdminEndpoints))]
    public async Task AdminEndpoint_WithoutToken_Returns401(string method, string url, string? body)
    {
        var response = await SendAsync(method, url, body, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task NonAdmin_CannotResetAnotherUsersPassword_OrGrantThemselvesAdmin()
    {
        var token = _factory.CreateAccessToken("bob@example.com", "Bob Lin", "User");

        var reset = await SendAsync("POST", "/api/appUsers/alice@example.com/reset-password", null, token);
        var grant = await SendAsync("PUT", "/api/appUsers",
            """{"userId":"bob@example.com","userName":"Bob Lin","isActive":true,"roleIds":["Admin"]}""", token);

        Assert.Equal(HttpStatusCode.Forbidden, reset.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, grant.StatusCode);
    }

    // ---------- Admin-only: allowed for Admin ----------

    [Theory]
    [InlineData("/api/appRoles")]
    [InlineData("/api/appUsers")]
    [InlineData("/api/publishStatuses")]
    [InlineData("/api/menuGroups")]
    [InlineData("/api/menuItems")]
    [InlineData("/api/menuAuthorizations/User")]
    [InlineData("/api/lookups/appRoles")]
    [InlineData("/api/lookups/appUsers")]
    public async Task AdminEndpoint_AdminRole_Returns200(string url)
    {
        var response = await SendAsync("GET", url, null, _factory.CreateAccessToken(roleIds: ["User", AuthRoles.Admin]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- Everything else: any signed-in user ----------

    [Theory]
    [MemberData(nameof(OpenGetUrls))]
    public async Task OpenEndpoint_UserWithoutRoles_Returns200(string url)
    {
        var response = await SendAsync("GET", url, null, _factory.CreateAccessToken());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OwnProfile_UserWithoutAdmin_Returns200()
    {
        var response = await SendAsync("GET", "/api/Auth/profile", null, _factory.CreateAccessToken("bob@example.com", "Bob Lin"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- Declarations ----------

    [Fact]
    public void AdminControllers_RequireTheAdminRole()
    {
        var adminOnly = typeof(AuthController).Assembly.GetTypes()
            .Where(t => t.GetCustomAttributes<AuthorizeAttribute>().Any(a => a.Roles == AuthRoles.Admin))
            .Select(t => t.Name)
            .Order();

        Assert.Equal(
            [
                nameof(AgentTokenDailyController),
                nameof(AppRolesController),
                nameof(AppUsersController),
                nameof(MenuAuthorizationsController),
                nameof(MenuGroupsController),
                nameof(MenuItemsController),
                nameof(PublishStatusesController),
            ],
            adminOnly);
    }

    [Fact]
    public void Lookups_OnlyAppRolesAndAppUsersRequireAdmin()
    {
        var adminOnly = typeof(LookupsController).GetMethods()
            .Where(m => m.GetCustomAttributes<AuthorizeAttribute>().Any(a => a.Roles == AuthRoles.Admin))
            .Select(m => m.Name)
            .Order();

        Assert.Equal([nameof(LookupsController.GetAppRoles), nameof(LookupsController.GetAppUsers)], adminOnly);
    }

    // ---------- helpers ----------

    private async Task<HttpResponseMessage> SendAsync(string method, string url, string? body, string? token)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (body is not null)
        {
            request.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        }
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await _client.SendAsync(request);
    }
}
