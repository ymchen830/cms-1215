using System.Net;
using System.Net.Http.Json;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for /api/menuItems. The menu and role grants are in Fakes/FakeMenuStore.</summary>
public sealed class MenuItemsEndpointTests : IDisposable
{
    private const string Url = "/api/menuItems";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public MenuItemsEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task GetAll_ReturnsEveryItemBySortOrderThenPkid_InactiveIncluded()
    {
        var items = (await _client.GetFromJsonAsync<List<MenuItem>>(Url))!;

        Assert.Equal([1, 2, 7, 8, 3, 5, 6, 4, 9], items.Select(i => i.Pkid));
        Assert.Equal("PublishStatus", Assert.Single(items, i => !i.IsActive).LabelEn);
    }

    [Fact]
    public async Task GetAll_CountsAuthorizedRoles()
    {
        var items = (await _client.GetFromJsonAsync<List<MenuItem>>(Url))!;

        int CountOf(string labelEn) => items.Single(i => i.LabelEn == labelEn).AuthorizedRoleCount;
        Assert.Equal(2, CountOf("Partner"));       // User and Editor
        Assert.Equal(1, CountOf("Course"));        // Editor
        Assert.Equal(1, CountOf("PublishStatus")); // User, although the item is inactive
        Assert.Equal(0, CountOf("CourseGroup"));
    }

    [Fact]
    public async Task GetAll_ProtectsOnlyTheMenuEditor()
    {
        var items = (await _client.GetFromJsonAsync<List<MenuItem>>(Url))!;

        Assert.Equal("/menu-editor", Assert.Single(items, i => i.IsProtected).Route);
    }

    [Fact]
    public async Task GetById_ReturnsTheItem()
    {
        var item = (await _client.GetFromJsonAsync<MenuItem>($"{Url}/5"))!;

        Assert.Equal(
            (5, 3, "Partner", "合作廠商", "/partners", "pi pi-building"),
            (item.Pkid, item.MenuGroupPkid, item.LabelEn, item.LabelZh, item.Route, item.Icon));
        Assert.Equal((2, true, 2, false), (item.SortOrder, item.IsActive, item.AuthorizedRoleCount, item.IsProtected));
    }

    [Fact]
    public async Task GetById_Unknown_Returns404()
    {
        var response = await _client.GetAsync($"{Url}/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
