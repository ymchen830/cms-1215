using System.Net;
using System.Net.Http.Json;
using CMS.API.Models;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for PUT /api/menuGroups/order and /api/menuItems/order. The menu is in Fakes/FakeMenuStore.</summary>
public sealed class MenuOrderEndpointTests : IDisposable
{
    private static readonly int[] GroupsReordered = [2, 4, 1, 3];
    private static readonly int[] AdminItemsReversed = [7, 6, 5];
    private static readonly int[] MenuEditorFirst = [9, 2, 3, 4];
    private static readonly int[] AdminItemsWithMovedOne = [6, 7, 5];

    private const string GroupsUrl = "/api/menuGroups";
    private const string ItemsUrl = "/api/menuItems";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public MenuOrderEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private FakeMenuStore Store => _factory.Services.GetRequiredService<FakeMenuStore>();

    private async Task<List<(int Pkid, int SortOrder)>> GroupsAsync() =>
        (await _client.GetFromJsonAsync<List<MenuGroup>>(GroupsUrl))!.Select(g => (g.Pkid, g.SortOrder)).ToList();

    private async Task<List<(int Pkid, int SortOrder)>> ItemsAsync(int groupPkid) =>
        (await _client.GetFromJsonAsync<List<MenuItem>>(ItemsUrl))!
            .Where(i => i.MenuGroupPkid == groupPkid).Select(i => (i.Pkid, i.SortOrder)).ToList();

    // ---------- Groups: Home 1, Course 3, Admin 2 (holds the Menu Editor), Archive 4 (inactive) ----------

    [Fact]
    public async Task Groups_AreSavedInTheOrderSent_TheProtectedAndInactiveOnesIncluded()
    {
        var response = await _client.PutAsJsonAsync($"{GroupsUrl}/order", new { pkids = GroupsReordered });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([(2, 1), (4, 2), (1, 3), (3, 4)], await GroupsAsync());
    }

    [Theory]
    [InlineData("""{"pkids":[2,1,3]}""")]        // one missing
    [InlineData("""{"pkids":[2,1,3,4,4]}""")]    // one repeated
    [InlineData("""{"pkids":[2,1,3,3]}""")]      // one repeated instead of another
    [InlineData("""{"pkids":[2,1,3,4,99]}""")]   // one too many
    [InlineData("""{"pkids":[]}""")]
    [InlineData("""{"pkids":null}""")]
    [InlineData("{}")]
    public async Task Groups_ListIsNotExactlyTheCurrentSet_Returns400_AndChangesNothing(string body)
    {
        var before = await GroupsAsync();

        var response = await _client.PutAsync($"{GroupsUrl}/order", Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before, await GroupsAsync());
    }

    [Fact]
    public async Task Groups_OneDeletedMeanwhile_Returns400()
    {
        Store.BeforeWrite = () => Store.Groups.RemoveAll(g => g.Pkid == 4);

        var response = await _client.PutAsJsonAsync($"{GroupsUrl}/order", new { pkids = GroupsReordered });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Items: the Course group holds 7, 5, 6 (5 and 6 share a SortOrder); Admin holds 2, 3, 4, 9 ----------

    [Fact]
    public async Task Items_AreSavedInTheOrderSent_WithinTheirGroupOnly()
    {
        var admin = await ItemsAsync(2);

        var response = await _client.PutAsJsonAsync($"{ItemsUrl}/order", new { menuGroupPkid = 3, pkids = AdminItemsReversed });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([(7, 1), (6, 2), (5, 3)], await ItemsAsync(3));
        Assert.Equal(admin, await ItemsAsync(2));
    }

    [Fact]
    public async Task Items_TheMenuEditorCanBeMoved()
    {
        var response = await _client.PutAsJsonAsync($"{ItemsUrl}/order", new { menuGroupPkid = 2, pkids = MenuEditorFirst });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([(9, 1), (2, 2), (3, 3), (4, 4)], await ItemsAsync(2));
    }

    [Theory]
    [InlineData("""{"menuGroupPkid":3,"pkids":[6,7]}""")]        // one missing
    [InlineData("""{"menuGroupPkid":3,"pkids":[6,7,5,5]}""")]    // one repeated
    [InlineData("""{"menuGroupPkid":3,"pkids":[6,7,7]}""")]      // one repeated instead of another
    [InlineData("""{"menuGroupPkid":3,"pkids":[6,7,5,2]}""")]    // one from another group
    [InlineData("""{"menuGroupPkid":2,"pkids":[6,7,5]}""")]      // another group's items
    [InlineData("""{"menuGroupPkid":99,"pkids":[6,7,5]}""")]     // unknown group
    [InlineData("""{"pkids":[6,7,5]}""")]
    [InlineData("""{"menuGroupPkid":3}""")]
    public async Task Items_ListIsNotExactlyTheCurrentSet_Returns400_AndChangesNothing(string body)
    {
        var before = await ItemsAsync(3);

        var response = await _client.PutAsync($"{ItemsUrl}/order", Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before, await ItemsAsync(3));
    }

    [Fact]
    public async Task Items_OneMovedAwayMeanwhile_Returns400()
    {
        Store.BeforeWrite = () => Store.Items.Single(i => i.Pkid == 5).MenuGroupPkid = 1;

        var response = await _client.PutAsJsonAsync($"{ItemsUrl}/order", new { menuGroupPkid = 3, pkids = AdminItemsWithMovedOne });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static StringContent Json(string body) => new(body, System.Text.Encoding.UTF8, "application/json");
}
