using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CMS.API.Models;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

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

    // ---------- Create ----------

    [Fact]
    public async Task Create_AddsTheGroupAfterAllOthers()
    {
        var response = await _client.PostAsJsonAsync(Url,
            new { labelEn = " Report ", labelZh = " 報表 ", icon = "pi pi-chart-bar", isActive = false });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<MenuGroup>())!;
        Assert.Equal(
            ("Report", "報表", "pi pi-chart-bar", false, 0, false),
            (created.LabelEn, created.LabelZh, created.Icon, created.IsActive, created.ItemCount, created.IsProtected));
        Assert.EndsWith($"{Url}/{created.Pkid}", response.Headers.Location!.ToString());

        var groups = (await _client.GetFromJsonAsync<List<MenuGroup>>(Url))!;
        Assert.Equal(["Home", "Course", "Admin", "Archive", "Report"], groups.Select(g => g.LabelEn));
    }

    /// <summary>Bodies that break one rule each, sent to both POST and PUT (pkid 3 is the Course group).</summary>
    public static TheoryData<string> InvalidBodies =>
    new()
    {
        """{"pkid":3,"labelZh":"課程","icon":"pi pi-book","isActive":true}""",
        """{"pkid":3,"labelEn":"Course","icon":"pi pi-book","isActive":true}""",
        """{"pkid":3,"labelEn":"Course","labelZh":"課程","isActive":true}""",
        """{"pkid":3,"labelEn":"Course","labelZh":"課程","icon":"pi pi-book"}""",
        """{"pkid":3,"labelEn":"   ","labelZh":"課程","icon":"pi pi-book","isActive":true}""",
        """{"pkid":3,"labelEn":"Course","labelZh":"   ","icon":"pi pi-book","isActive":true}""",
        $$"""{"pkid":3,"labelEn":"{{new string('x', 101)}}","labelZh":"課程","icon":"pi pi-book","isActive":true}""",
        $$"""{"pkid":3,"labelEn":"Course","labelZh":"{{new string('課', 101)}}","icon":"pi pi-book","isActive":true}""",
        $$"""{"pkid":3,"labelEn":"Course","labelZh":"課程","icon":"pi pi-{{new string('x', 45)}}","isActive":true}""",
        """{"pkid":3,"labelEn":"Course","labelZh":"課程","icon":"book","isActive":true}""",
        """{"pkid":3,"labelEn":"Course","labelZh":"課程","icon":"pi pi-book nav-item","isActive":true}""",
        """{"pkid":3,"labelEn":"Course","labelZh":"課程","icon":"pi pi-書","isActive":true}""",
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Create_Invalid_Returns400_AndAddsNothing(string body)
    {
        var response = await _client.PostAsync(Url, Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(4, (await _client.GetFromJsonAsync<List<MenuGroup>>(Url))!.Count);
    }

    [Fact]
    public async Task Create_AcceptsTheLongestValues()
    {
        var response = await _client.PostAsJsonAsync(Url, new
        {
            labelEn = new string('x', 100), labelZh = new string('課', 100), icon = "pi pi-" + new string('x', 44), isActive = true,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---------- Update ----------

    private static object CourseGroup(string labelEn = "Course", bool isActive = true) =>
        new { pkid = 3, labelEn, labelZh = "課程管理", icon = "pi pi-book", isActive };

    private static object ProtectedGroup(string labelEn = "Admin", bool isActive = true) =>
        new { pkid = 2, labelEn, labelZh = "系統管理", icon = "pi pi-shield", isActive };

    [Fact]
    public async Task Update_ChangesTheGroup_AndKeepsItsPlace()
    {
        var response = await _client.PutAsJsonAsync(Url,
            new { pkid = 3, labelEn = " Training ", labelZh = " 訓練 ", icon = "pi pi-star", isActive = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<MenuGroup>())!;
        Assert.Equal(
            (3, "Training", "訓練", "pi pi-star", 2, false, 3),
            (updated.Pkid, updated.LabelEn, updated.LabelZh, updated.Icon, updated.SortOrder, updated.IsActive, updated.ItemCount));
        Assert.Equal("Training", (await _client.GetFromJsonAsync<MenuGroup>($"{Url}/3"))!.LabelEn);
    }

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Update_Invalid_Returns400_AndChangesNothing(string body)
    {
        var response = await _client.PutAsync(Url, Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("課程管理", (await _client.GetFromJsonAsync<MenuGroup>($"{Url}/3"))!.LabelZh);
    }

    [Fact]
    public async Task Update_Unknown_Returns404()
    {
        var response = await _client.PutAsJsonAsync(Url,
            new { pkid = 999, labelEn = "X", labelZh = "X", icon = "pi pi-book", isActive = false });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_DeactivatingTheProtectedGroup_Returns409()
    {
        var response = await _client.PutAsJsonAsync(Url, ProtectedGroup("Changed", isActive: false));

        await AssertConflictAsync(response, "「選單編輯」是管理選單的唯一入口，不能停用或刪除");
        var group = (await _client.GetFromJsonAsync<MenuGroup>($"{Url}/2"))!;
        Assert.Equal(("Admin", true), (group.LabelEn, group.IsActive));
    }

    [Fact]
    public async Task Update_TheProtectedGroupsLabels_IsAllowed()
    {
        var response = await _client.PutAsJsonAsync(Url, ProtectedGroup("System"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Update_GroupBecomesProtectedAfterTheCheck_Returns409()
    {
        // Another Admin moves the Menu Editor item into the group between the controller's check and the update.
        Store.BeforeWrite = () => Store.Items.Single(i => i.Route == "/menu-editor").MenuGroupPkid = 3;

        var response = await _client.PutAsJsonAsync(Url, CourseGroup(isActive: false));

        await AssertConflictAsync(response, "「選單編輯」是管理選單的唯一入口，不能停用或刪除");
        Assert.True((await _client.GetFromJsonAsync<MenuGroup>($"{Url}/3"))!.IsActive);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_EmptyGroup_RemovesIt()
    {
        Store.Items.RemoveAll(i => i.MenuGroupPkid == 4);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/4")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Url}/4")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{Url}/4")).StatusCode);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)] // also the protected group
    [InlineData(4)] // inactive
    public async Task Delete_GroupWithItems_Returns409_AndKeepsIt(int pkid)
    {
        var response = await _client.DeleteAsync($"{Url}/{pkid}");

        await AssertConflictAsync(response, "此群組底下還有項目，請先移走或刪除");
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{Url}/{pkid}")).StatusCode);
    }

    [Fact]
    public async Task Delete_ItemAddedAfterTheCheck_Returns409()
    {
        var item = Store.Items.Single(i => i.MenuGroupPkid == 4);
        Store.Items.Remove(item);
        Store.BeforeWrite = () => Store.Items.Add(item);

        var response = await _client.DeleteAsync($"{Url}/4");

        await AssertConflictAsync(response, "此群組底下還有項目，請先移走或刪除");
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{Url}/4")).StatusCode);
    }

    // ---------- helpers ----------

    private FakeMenuStore Store => _factory.Services.GetRequiredService<FakeMenuStore>();

    private static async Task AssertConflictAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(message, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
    }

    private static StringContent Json(string body) => new(body, System.Text.Encoding.UTF8, "application/json");
}
