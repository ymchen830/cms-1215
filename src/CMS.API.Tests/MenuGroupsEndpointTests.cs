using System.Net;
using System.Net.Http.Json;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for /api/menuGroups. The menu is in Fakes/FakeMenuStore.</summary>
public sealed class MenuGroupsEndpointTests : IDisposable
{
    private const string Url = "/api/menuGroups";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public MenuGroupsEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task GetAll_ReturnsEveryGroupInDisplayOrder_InactiveIncluded()
    {
        var groups = (await _client.GetFromJsonAsync<List<MenuGroup>>(Url))!;

        Assert.Equal(
            [("Home", true), ("Course", true), ("Admin", true), ("Archive", false)],
            groups.Select(g => (g.LabelEn, g.IsActive)));
    }

    [Fact]
    public async Task GetAll_CountsItems_InactiveIncluded()
    {
        var groups = (await _client.GetFromJsonAsync<List<MenuGroup>>(Url))!;

        Assert.Equal(
            [("Home", 1), ("Course", 3), ("Admin", 4), ("Archive", 1)],
            groups.Select(g => (g.LabelEn, g.ItemCount)));
    }

    [Fact]
    public async Task GetAll_ProtectsOnlyTheGroupHoldingTheMenuEditor()
    {
        var groups = (await _client.GetFromJsonAsync<List<MenuGroup>>(Url))!;

        Assert.Equal("Admin", Assert.Single(groups, g => g.IsProtected).LabelEn);
    }

    [Fact]
    public async Task GetById_ReturnsTheGroup()
    {
        var group = (await _client.GetFromJsonAsync<MenuGroup>($"{Url}/2"))!;

        Assert.Equal(
            (2, "Admin", "系統管理", "pi pi-shield", 3, true, 4, true),
            (group.Pkid, group.LabelEn, group.LabelZh, group.Icon, group.SortOrder, group.IsActive, group.ItemCount, group.IsProtected));
    }

    [Fact]
    public async Task GetById_Unknown_Returns404()
    {
        var response = await _client.GetAsync($"{Url}/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
