using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CMS.API.Models;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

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

    // ---------- Create ----------

    private static object NewItem(string route = "/reports", int menuGroupPkid = 3, bool isActive = true) =>
        new { menuGroupPkid, labelEn = "Report", labelZh = "報表", route, icon = "pi pi-chart-bar", isActive };

    [Fact]
    public async Task Create_AddsTheItemLastInItsGroup()
    {
        var response = await _client.PostAsJsonAsync(Url, new
        {
            menuGroupPkid = 3, labelEn = " Report ", labelZh = " 報表 ", route = "/reports/sales-2", icon = "pi pi-chart-bar", isActive = false,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<MenuItem>())!;
        Assert.Equal(
            (3, "Report", "報表", "/reports/sales-2", "pi pi-chart-bar"),
            (created.MenuGroupPkid, created.LabelEn, created.LabelZh, created.Route, created.Icon));
        Assert.Equal((false, 0, false), (created.IsActive, created.AuthorizedRoleCount, created.IsProtected));
        Assert.EndsWith($"{Url}/{created.Pkid}", response.Headers.Location!.ToString());
        Assert.Equal(["Course", "Partner", "CourseGroup", "Report"], await LabelsOfGroupAsync(3));
    }

    [Fact]
    public async Task Create_InAnEmptyGroup_Works()
    {
        Store.Items.RemoveAll(i => i.MenuGroupPkid == 4);

        var response = await _client.PostAsJsonAsync(Url, NewItem(menuGroupPkid: 4));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(["Report"], await LabelsOfGroupAsync(4));
    }

    /// <summary>One broken rule each, as the changed property and its JSON value (null = left out).</summary>
    public static TheoryData<string, string?> InvalidValues => new()
    {
        { "menuGroupPkid", null },
        { "menuGroupPkid", "999" }, // no such group
        { "labelEn", null },
        { "labelEn", "\"   \"" },
        { "labelEn", $"\"{new string('x', 101)}\"" },
        { "labelZh", null },
        { "labelZh", "\"   \"" },
        { "labelZh", $"\"{new string('課', 101)}\"" },
        { "route", null },
        { "route", "\"\"" },
        { "route", $"\"/{new string('x', 200)}\"" },
        { "route", "\"/\"" },
        { "route", "\"partners\"" },
        { "route", "\"https://example.com\"" },
        { "route", "\"//example.com\"" },
        { "route", "\"/\\\\example.com\"" },
        { "route", "\"javascript:alert(1)\"" },
        { "route", "\"/partners/\"" },
        { "route", "\"/partners?x=1\"" },
        { "route", "\"/partners#x\"" },
        { "route", "\"/../partners\"" },
        { "route", "\"/partners \"" },
        { "route", "\"/partners\\n\"" },
        { "route", "\"/課程\"" },
        { "icon", null },
        { "icon", "\"book\"" },
        { "icon", "\"pi pi-book nav-item\"" },
        { "icon", $"\"pi pi-{new string('x', 45)}\"" },
        { "isActive", null },
    };

    /// <summary>A valid body for item 5 (Partner) with one property replaced or left out.</summary>
    private static StringContent BodyWith(string property, string? json)
    {
        var values = new Dictionary<string, string>
        {
            ["pkid"] = "5",
            ["menuGroupPkid"] = "3",
            ["labelEn"] = "\"Changed\"",
            ["labelZh"] = "\"改了\"",
            ["route"] = "\"/changed\"",
            ["icon"] = "\"pi pi-book\"",
            ["isActive"] = "true",
        };
        values.Remove(property);
        if (json is not null) values[property] = json;
        var body = "{" + string.Join(",", values.Select(v => $"\"{v.Key}\":{v.Value}")) + "}";
        return new StringContent(body, System.Text.Encoding.UTF8, "application/json");
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public async Task Create_Invalid_Returns400_AndAddsNothing(string property, string? json)
    {
        var response = await _client.PostAsync(Url, BodyWith(property, json));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(9, Store.Items.Count);
    }

    [Fact]
    public async Task Create_AcceptsTheLongestValues()
    {
        var response = await _client.PostAsJsonAsync(Url, new
        {
            menuGroupPkid = 3, labelEn = new string('x', 100), labelZh = new string('課', 100),
            route = "/" + new string('x', 199), icon = "pi pi-" + new string('x', 44), isActive = true,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("/partners")]
    [InlineData("/Partners")] // the column ignores case
    [InlineData("/publish-statuses")] // used by an inactive item
    public async Task Create_RouteInUse_Returns409(string route)
    {
        var response = await _client.PostAsJsonAsync(Url, NewItem(route));

        await AssertConflictAsync(response, RouteInUse);
        Assert.Equal(9, Store.Items.Count);
    }

    [Fact]
    public async Task Create_RouteTakenAfterTheCheck_Returns409()
    {
        Store.BeforeWrite = () => Store.Items.Single(i => i.Pkid == 5).Route = "/Reports";

        await AssertConflictAsync(await _client.PostAsJsonAsync(Url, NewItem("/reports")), RouteInUse);
    }

    [Fact]
    public async Task Create_GroupDeletedAfterTheCheck_Returns400()
    {
        Store.BeforeWrite = () => Store.Groups.RemoveAll(g => g.Pkid == 3);

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync(Url, NewItem())).StatusCode);
    }

    // ---------- Update ----------

    private static object Partner(string labelEn = "Partner", int menuGroupPkid = 3, string route = "/partners", bool isActive = true) =>
        new { pkid = 5, menuGroupPkid, labelEn, labelZh = "合作廠商", route, icon = "pi pi-building", isActive };

    [Fact]
    public async Task Update_ChangesTheItem_AndKeepsItsPlace()
    {
        var response = await _client.PutAsJsonAsync(Url, new
        {
            pkid = 5, menuGroupPkid = 3, labelEn = " Vendor ", labelZh = " 廠商 ", route = "/vendors", icon = "pi pi-star", isActive = false,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<MenuItem>())!;
        Assert.Equal(
            (5, 3, "Vendor", "廠商", "/vendors", "pi pi-star"),
            (updated.Pkid, updated.MenuGroupPkid, updated.LabelEn, updated.LabelZh, updated.Route, updated.Icon));
        Assert.Equal((2, false, 2), (updated.SortOrder, updated.IsActive, updated.AuthorizedRoleCount));
        Assert.Equal(["Course", "Vendor", "CourseGroup"], await LabelsOfGroupAsync(3));
    }

    [Fact]
    public async Task Update_MovingToAnotherGroup_PlacesTheItemLastThere()
    {
        // Course (7) is first in its group, so keeping its SortOrder would put it first in the other one too.
        var response = await _client.PutAsJsonAsync(Url, new
        {
            pkid = 7, menuGroupPkid = 2, labelEn = "Course", labelZh = "課程", route = "/courses", icon = "pi pi-book", isActive = true,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["AppRole", "AppUser", "PublishStatus", "Menu Editor", "Course"], await LabelsOfGroupAsync(2));
        Assert.Equal(["Partner", "CourseGroup"], await LabelsOfGroupAsync(3));
    }

    [Fact]
    public async Task Update_MovingToAnInactiveGroup_IsAllowedForOrdinaryItems()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync(Url, Partner(menuGroupPkid: 4))).StatusCode);
    }

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public async Task Update_Invalid_Returns400_AndChangesNothing(string property, string? json)
    {
        var response = await _client.PutAsync(Url, BodyWith(property, json));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(("合作廠商", "/partners"), await _client.GetFromJsonAsync<MenuItem>($"{Url}/5") is { } i ? (i.LabelZh, i.Route) : default);
    }

    [Fact]
    public async Task Update_Unknown_Returns404()
    {
        var response = await _client.PutAsJsonAsync(Url, new
        {
            pkid = 999, menuGroupPkid = 3, labelEn = "X", labelZh = "X", route = "/x", icon = "pi pi-book", isActive = true,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/courses")]
    [InlineData("/COURSES")]
    public async Task Update_RouteOfAnotherItem_Returns409(string route)
    {
        var response = await _client.PutAsJsonAsync(Url, Partner("Changed", route: route));

        await AssertConflictAsync(response, RouteInUse);
        Assert.Equal("Partner", (await _client.GetFromJsonAsync<MenuItem>($"{Url}/5"))!.LabelEn);
    }

    [Fact]
    public async Task Update_OwnRouteInAnotherCase_IsAllowed()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync(Url, Partner(route: "/Partners"))).StatusCode);
    }

    [Fact]
    public async Task Update_MenuChangedAfterTheCheck_IsRefusedToo()
    {
        Store.BeforeWrite = () => Store.Items.Single(i => i.Pkid == 7).Route = "/vendors";
        await AssertConflictAsync(await _client.PutAsJsonAsync(Url, Partner(route: "/vendors")), RouteInUse);

        Store.BeforeWrite = () => Store.Groups.RemoveAll(g => g.Pkid == 4);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync(Url, Partner(menuGroupPkid: 4))).StatusCode);

        Store.BeforeWrite = () => Store.Items.RemoveAll(i => i.Pkid == 5);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync(Url, Partner())).StatusCode);
    }

    // ---------- Protected: the Menu Editor item ----------

    private static object MenuEditor(
        string labelEn = "Menu Editor", int menuGroupPkid = 2, string route = "/menu-editor", bool isActive = true, int pkid = 9) =>
        new { pkid, menuGroupPkid, labelEn, labelZh = "選單編輯", route, icon = "pi pi-cog", isActive };

    public static TheoryData<object> ForbiddenMenuEditorChanges =>
    new()
    {
        MenuEditor("Changed", isActive: false),
        MenuEditor("Changed", route: "/reports"),
        MenuEditor("Changed", route: "/Menu-Editor"), // the client has no such page: its routes are case-sensitive
        MenuEditor("Changed", menuGroupPkid: 4), // inactive group
    };

    [Theory]
    [MemberData(nameof(ForbiddenMenuEditorChanges), DisableDiscoveryEnumeration = true)]
    public async Task Update_MakingTheMenuEditorUnreachable_Returns409(object body)
    {
        var response = await _client.PutAsJsonAsync(Url, body);

        await AssertConflictAsync(response, ProtectedItem);
        var item = (await _client.GetFromJsonAsync<MenuItem>($"{Url}/9"))!;
        Assert.Equal(("Menu Editor", "/menu-editor", 2, true), (item.LabelEn, item.Route, item.MenuGroupPkid, item.IsActive));
    }

    [Fact]
    public async Task Update_TheMenuEditorsLabelsAndIcon_IsAllowed()
    {
        var response = await _client.PutAsJsonAsync(Url, MenuEditor("Menus"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<MenuItem>())!;
        Assert.Equal(("Menus", "pi pi-cog", 4, true), (item.LabelEn, item.Icon, item.SortOrder, item.IsProtected));
    }

    [Fact]
    public async Task Update_MovingTheMenuEditorToAnotherActiveGroup_IsAllowed()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync(Url, MenuEditor(menuGroupPkid: 3))).StatusCode);

        Assert.Equal("Menu Editor", (await LabelsOfGroupAsync(3)).Last());
    }

    [Fact]
    public async Task Update_GroupDeactivatedWhileTheMenuEditorMovesThere_Returns409()
    {
        Store.BeforeWrite = () => Store.Groups.Single(g => g.Pkid == 3).IsActive = false;

        await AssertConflictAsync(await _client.PutAsJsonAsync(Url, MenuEditor(menuGroupPkid: 3)), ProtectedItem);
        Assert.Equal(2, Store.Items.Single(i => i.Pkid == 9).MenuGroupPkid);
    }

    [Fact]
    public async Task Create_TheMenuEditorAfterItWasLost_MustBeReachable()
    {
        Store.Items.RemoveAll(i => i.Pkid == 9);

        await AssertConflictAsync(await _client.PostAsJsonAsync(Url, MenuEditor(isActive: false)), ProtectedItem);
        await AssertConflictAsync(await _client.PostAsJsonAsync(Url, MenuEditor(menuGroupPkid: 4)), ProtectedItem);
        await AssertConflictAsync(await _client.PostAsJsonAsync(Url, MenuEditor(route: "/Menu-Editor")), ProtectedItem);

        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync(Url, MenuEditor())).StatusCode);
    }

    [Fact]
    public async Task Update_TurningAnotherItemIntoTheMenuEditor_MustBeReachable()
    {
        Store.Items.RemoveAll(i => i.Pkid == 9);

        await AssertConflictAsync(await _client.PutAsJsonAsync(Url, MenuEditor(isActive: false, pkid: 5)), ProtectedItem);
        // Seminar (8) stays in its group, but that one is inactive.
        await AssertConflictAsync(await _client.PutAsJsonAsync(Url, MenuEditor(menuGroupPkid: 4, pkid: 8)), ProtectedItem);

        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync(Url, MenuEditor(pkid: 5))).StatusCode);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_RemovesTheItem()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/5")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Url}/5")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{Url}/5")).StatusCode);
    }

    [Fact]
    public async Task Delete_TheMenuEditor_Returns409_AndKeepsIt()
    {
        await AssertConflictAsync(await _client.DeleteAsync($"{Url}/9"), ProtectedItem);

        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{Url}/9")).StatusCode);
    }

    [Fact]
    public async Task Delete_MenuChangedAfterTheCheck_IsRefusedToo()
    {
        Store.Items.RemoveAll(i => i.Pkid == 9);
        Store.BeforeWrite = () => Store.Items.Single(i => i.Pkid == 5).Route = "/menu-editor";
        await AssertConflictAsync(await _client.DeleteAsync($"{Url}/5"), ProtectedItem);

        Store.BeforeWrite = () => Store.Items.RemoveAll(i => i.Pkid == 7);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{Url}/7")).StatusCode);
    }

    // ---------- helpers ----------

    private const string RouteInUse = "此頁面已在選單中";
    private const string ProtectedItem = "「選單編輯」是管理選單的唯一入口，不能停用或刪除";

    private FakeMenuStore Store => _factory.Services.GetRequiredService<FakeMenuStore>();

    private async Task<IEnumerable<string>> LabelsOfGroupAsync(int menuGroupPkid) =>
        (await _client.GetFromJsonAsync<List<MenuItem>>(Url))!.Where(i => i.MenuGroupPkid == menuGroupPkid).Select(i => i.LabelEn);

    private static async Task AssertConflictAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(message, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
    }
}
