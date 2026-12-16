using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for /api/menuAuthorizations. The roles are in FakeAppRoleRepository, the menu and grants in FakeMenuStore.</summary>
public sealed class MenuAuthorizationsEndpointTests : IDisposable
{
    private const string Url = "/api/menuAuthorizations";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public MenuAuthorizationsEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- Read ----------

    [Fact]
    public async Task Get_ReturnsTheRolesPkidAndItems_InactiveIncluded()
    {
        var json = await _client.GetFromJsonAsync<JsonElement>($"{Url}/User");

        Assert.Equal(2, json.GetProperty("pkid").GetInt32());
        Assert.Equal("User", json.GetProperty("roleId").GetString());
        Assert.False(json.GetProperty("seesAllItems").GetBoolean());
        Assert.Equal([1, 4, 5, 8], ItemsOf(json));
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("ADMIN")] // the same role to SQL Server
    public async Task Get_Admin_SeesAllItems(string roleId)
    {
        var json = await _client.GetFromJsonAsync<JsonElement>($"{Url}/{roleId}");

        Assert.Equal(1, json.GetProperty("pkid").GetInt32());
        Assert.True(json.GetProperty("seesAllItems").GetBoolean());
    }

    [Fact]
    public async Task Get_RoleIdCase_DoesNotMatter_AndTheStoredRoleIdIsReturned()
    {
        var json = await _client.GetFromJsonAsync<JsonElement>($"{Url}/user");

        Assert.Equal("User", json.GetProperty("roleId").GetString());
        Assert.Equal([1, 4, 5, 8], ItemsOf(json));
    }

    [Theory]
    [InlineData("R&D 100%")]
    [InlineData("A/B")]
    [InlineData("a+b?c#d")]
    [InlineData("編輯 群組")]
    public async Task Get_RoleIdNeedingUrlEncoding_IsFound(string roleId)
    {
        await CreateRoleAsync(roleId);

        var json = await _client.GetFromJsonAsync<JsonElement>($"{Url}/{Uri.EscapeDataString(roleId)}");

        Assert.Equal(roleId, json.GetProperty("roleId").GetString());
        Assert.Empty(ItemsOf(json));
    }

    [Fact]
    public async Task Get_UnknownRole_Returns404()
    {
        var response = await _client.GetAsync($"{Url}/Nobody");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Replace ----------

    [Fact]
    public async Task Put_ReplacesAllItemsOfTheRole_AndLeavesOtherRolesAlone()
    {
        var response = await PutAsync("User", 7, 1);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, saved.GetProperty("pkid").GetInt32());
        Assert.Equal([1, 7], ItemsOf(saved));
        Assert.Equal([1, 7], await GetItemsAsync("User"));
        Assert.Equal([5, 7], await GetItemsAsync("Editor"));
    }

    [Fact]
    public async Task Put_InactiveItems_AreAllowed()
    {
        var response = await PutAsync("Editor", 4, 8); // inactive item, item in an inactive group

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([4, 8], await GetItemsAsync("Editor"));
    }

    [Fact]
    public async Task Put_DuplicateItems_CountAsOne()
    {
        var response = await PutAsync("Editor", 5, 1, 5, 1);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([1, 5], await GetItemsAsync("Editor"));
    }

    [Fact]
    public async Task Put_NoItems_ClearsTheRole()
    {
        var response = await PutAsync("Editor");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await GetItemsAsync("Editor"));
    }

    [Fact]
    public async Task Put_ChangesTheSidebarOfTheRolesUsers()
    {
        await PutAsync("Editor", 1);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/menus/mine");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _factory.CreateAccessToken(roleIds: "Editor"));
        var response = await _client.SendAsync(request);

        var group = Assert.Single((await response.Content.ReadFromJsonAsync<List<MyMenuGroup>>())!);
        Assert.Equal("/featured-promo-items", Assert.Single(group.Items).Route);
    }

    [Fact]
    public async Task Put_RoleIdInAnotherCase_UpdatesTheStoredRole()
    {
        var response = await PutAsync("eDITOR", 1);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Editor", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roleId").GetString());
        Assert.Equal([1], await GetItemsAsync("Editor"));
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("admin")]
    public async Task Put_Admin_Returns409(string roleId)
    {
        var response = await PutAsync(roleId, 1);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(await GetItemsAsync("Admin"));
    }

    [Fact]
    public async Task Put_UnknownRole_Returns404()
    {
        var response = await PutAsync("Nobody", 1);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_UnknownItem_Returns400_AndChangesNothing()
    {
        var response = await PutAsync("Editor", 1, 99);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([5, 7], await GetItemsAsync("Editor"));
    }

    [Fact]
    public async Task Put_ItemDeletedAfterTheCheck_Returns400LikeAnUnknownItem_AndChangesNothing()
    {
        var store = _factory.Services.GetRequiredService<FakeMenuStore>();
        store.BeforeWrite = () => store.Items.RemoveAll(i => i.Pkid == 1);

        var response = await PutAsync("Editor", 1, 5);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal("Unknown menu item(s): 1", errors.GetProperty("MenuItemPkids")[0].GetString());
        Assert.Equal([5, 7], await GetItemsAsync("Editor"));
    }

    [Fact]
    public async Task Put_RoleDeletedAfterTheCheck_Returns404()
    {
        var roles = _factory.Services.GetRequiredService<IAppRoleRepository>();
        _factory.Services.GetRequiredService<FakeMenuStore>().BeforeWrite = () => roles.DeleteAsync("Editor").GetAwaiter().GetResult();

        var response = await PutAsync("Editor", 1);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("""{"menuItemPkids":[1]}""")]
    [InlineData("""{"roleId":"","menuItemPkids":[1]}""")]
    [InlineData("""{"roleId":"Editor"}""")] // must not be taken as "no items"
    [InlineData("""{"roleId":"Editor","menuItemPkids":null}""")]
    public async Task Put_MissingField_Returns400_AndChangesNothing(string body)
    {
        var response = await _client.PutAsync(Url, new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([5, 7], await GetItemsAsync("Editor"));
    }

    // ---------- helpers ----------

    private static List<int> ItemsOf(JsonElement authorization) =>
        authorization.GetProperty("menuItemPkids").EnumerateArray().Select(i => i.GetInt32()).ToList();

    private async Task<List<int>> GetItemsAsync(string roleId) =>
        ItemsOf(await _client.GetFromJsonAsync<JsonElement>($"{Url}/{roleId}"));

    private Task<HttpResponseMessage> PutAsync(string roleId, params int[] menuItemPkids) =>
        _client.PutAsJsonAsync(Url, new { roleId, menuItemPkids });

    private async Task CreateRoleAsync(string roleId)
    {
        var response = await _client.PostAsJsonAsync("/api/appRoles", new AppRoleRequest { RoleId = roleId, RoleName = "Test", PermissionLevel = 50 });
        response.EnsureSuccessStatusCode();
    }
}
