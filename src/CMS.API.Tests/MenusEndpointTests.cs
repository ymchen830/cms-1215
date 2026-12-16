using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>
/// Endpoint tests for GET /api/menus/mine: which groups and items each signed-in user gets in their sidebar.
/// The menu tree and role grants are in Fakes/FakeMenu*Repository and FakeAppRoleMenuItemRepository.
/// </summary>
public sealed class MenusEndpointTests : IDisposable
{
    private const string Url = "/api/menus/mine";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public MenusEndpointTests() => _client = _factory.CreateAnonymousClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Mine_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Mine_ReturnsGroupAndItemDetails()
    {
        var home = (await GetMenuAsync("Admin"))[0];

        Assert.Equal((1, "Home", "首頁", "pi pi-home"), (home.Pkid, home.LabelEn, home.LabelZh, home.Icon));
        var item = Assert.Single(home.Items);
        Assert.Equal(
            (1, "FeaturedPromoItem", "上稿作業", "pi pi-megaphone", "/featured-promo-items"),
            (item.Pkid, item.LabelEn, item.LabelZh, item.Icon, item.Route));
    }

    [Fact]
    public async Task Mine_Admin_SeesEveryActiveItemInDisplayOrder()
    {
        // Not PublishStatus (inactive) nor Seminar (its group is inactive). Admin has no grants of its own.
        Assert.Equal(
            [
                "Home: /featured-promo-items",
                "Course: /courses, /partners, /course-groups",
                "Admin: /app-roles, /app-users",
            ],
            await GetSidebarAsync("Admin"));
    }

    [Fact]
    public async Task Mine_User_SeesOnlyGrantedActiveItems_WithoutEmptyGroups()
    {
        // User is also granted PublishStatus and Seminar, but those are switched off.
        Assert.Equal(["Home: /featured-promo-items", "Course: /partners"], await GetSidebarAsync("User"));
    }

    [Fact]
    public async Task Mine_SeveralRoles_SeesTheUnionOnce()
    {
        // Partner is granted to both roles, Course only to Editor.
        Assert.Equal(
            ["Home: /featured-promo-items", "Course: /courses, /partners"],
            await GetSidebarAsync("User", "Editor"));
    }

    [Theory]
    [InlineData]
    [InlineData("Nobody")]
    [InlineData("admin")] // the Admin role is matched exactly, as everywhere else
    public async Task Mine_NoGrants_ReturnsAnEmptyMenu(params string[] roleIds)
    {
        Assert.Empty(await GetMenuAsync(roleIds));
    }

    [Fact]
    public async Task Mine_RoleIdCase_DoesNotMatterForGrants()
    {
        // SQL Server treats "user" and "User" as the same RoleId, so AppUserRole may hold either.
        Assert.Equal(["Home: /featured-promo-items", "Course: /partners"], await GetSidebarAsync("user"));
    }

    // ---------- helpers ----------

    /// <summary>The sidebar of a user with these roles, one line per group: "Home: /a, /b".</summary>
    private async Task<string[]> GetSidebarAsync(params string[] roleIds) =>
        (await GetMenuAsync(roleIds)).Select(g => $"{g.LabelEn}: {string.Join(", ", g.Items.Select(i => i.Route))}").ToArray();

    private async Task<List<MyMenuGroup>> GetMenuAsync(params string[] roleIds)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _factory.CreateAccessToken(roleIds: roleIds));
        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<MyMenuGroup>>())!;
    }
}
