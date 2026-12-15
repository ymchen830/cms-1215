using System.Net;
using System.Net.Http.Json;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for /api/courseGroups (fresh factory + fake repository per test).</summary>
public sealed class CourseGroupsEndpointTests : IDisposable
{
    private const string BaseUrl = "/api/courseGroups";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public CourseGroupsEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static CourseGroupRequest ValidRequest(short pkid = 0) => new() { Pkid = pkid, Description = "Data 資料" };

    // ---------- List ----------

    [Fact]
    public async Task GetAll_ReturnsGroupsOrderedByPkid()
    {
        var groups = await _client.GetFromJsonAsync<List<CourseGroup>>(BaseUrl);

        Assert.NotNull(groups);
        Assert.Equal([1, 2, 3], groups.Select(g => (int)g.Pkid));
        Assert.Equal(5, groups[0].CourseCount);
        Assert.Equal(1, groups[0].PartnerCourseGroupCount);
    }

    [Fact]
    public async Task GetAll_UsesCamelCaseJson()
    {
        var json = await _client.GetStringAsync(BaseUrl);

        Assert.Contains("\"pkid\":1", json);
        Assert.Contains("\"description\":", json);
        Assert.Contains("\"partnerCourseGroupCount\":", json);
    }

    // ---------- Filter ----------

    [Fact]
    public async Task Query_EmptyFilter_ReturnsAllGroups()
    {
        var groups = await PostQueryAsync(new CourseGroupQuery());

        Assert.Equal(3, groups.Count);
    }

    [Theory]
    [InlineData(" cloud ", 2)]  // trimmed, case-insensitive
    [InlineData("雲端", 2)]
    [InlineData("PROGRAM", 1)]
    public async Task Query_Keyword_MatchesDescription(string keyword, int expectedPkid)
    {
        var groups = await PostQueryAsync(new CourseGroupQuery { Keyword = keyword });

        Assert.Equal([expectedPkid], groups.Select(g => (int)g.Pkid));
    }

    [Fact]
    public async Task Query_NoMatch_ReturnsEmptyList()
    {
        var groups = await PostQueryAsync(new CourseGroupQuery { Keyword = "no-such-group" });

        Assert.Empty(groups);
    }

    // ---------- View ----------

    [Fact]
    public async Task GetById_ExistingGroup_ReturnsGroup()
    {
        var group = await _client.GetFromJsonAsync<CourseGroup>($"{BaseUrl}/1");

        Assert.NotNull(group);
        Assert.Equal("Programming", group.Description);
    }

    [Fact]
    public async Task GetById_UnknownGroup_Returns404()
    {
        var response = await _client.GetAsync($"{BaseUrl}/99");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("40000")] // outside smallint
    public async Task GetById_InvalidId_Returns400(string id)
    {
        var response = await _client.GetAsync($"{BaseUrl}/{id}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Add ----------

    [Fact]
    public async Task Create_ValidRequest_Returns201WithNewPkid()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, ValidRequest(pkid: 77));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CourseGroup>();
        Assert.Equal(4, created!.Pkid); // IDENTITY: body pkid is ignored
        Assert.EndsWith($"{BaseUrl}/4", response.Headers.Location?.AbsolutePath, StringComparison.OrdinalIgnoreCase);

        var fetched = await _client.GetFromJsonAsync<CourseGroup>($"{BaseUrl}/4");
        Assert.Equal("Data 資料", fetched!.Description);
    }

    [Fact]
    public async Task Create_MissingDescription_Returns400()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, new Dictionary<string, object?> { ["description"] = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_DescriptionTooLong_Returns400()
    {
        var request = ValidRequest();
        request.Description = new string('x', 101);

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Edit ----------

    [Fact]
    public async Task Update_ExistingGroup_Returns200AndPersists()
    {
        var request = ValidRequest(pkid: 3);
        request.Description = "Security 資安";

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Security 資安", (await response.Content.ReadFromJsonAsync<CourseGroup>())!.Description);

        var fetched = await _client.GetFromJsonAsync<CourseGroup>($"{BaseUrl}/3");
        Assert.Equal("Security 資安", fetched!.Description);
    }

    [Fact]
    public async Task Update_UnknownGroup_Returns404()
    {
        var response = await _client.PutAsJsonAsync(BaseUrl, ValidRequest(pkid: 99));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_MissingDescription_Returns400()
    {
        var request = ValidRequest(pkid: 1);
        request.Description = "";

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_UnusedGroup_Returns204AndRemoves()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/3");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{BaseUrl}/3")).StatusCode);
    }

    [Theory]
    [InlineData(1)] // courses and partner course groups
    [InlineData(2)] // partner course groups only
    public async Task Delete_GroupInUse_Returns409(int pkid)
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/{pkid}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_UnknownGroup_Returns404()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/99");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Lookup ----------

    [Fact]
    public async Task Lookup_ReturnsSlimListOrderedByPkid()
    {
        var json = await _client.GetStringAsync("/api/lookups/courseGroups");
        var lookup = await _client.GetFromJsonAsync<List<CourseGroupLookup>>("/api/lookups/courseGroups");

        Assert.NotNull(lookup);
        Assert.Equal([1, 2, 3], lookup.Select(g => (int)g.Pkid));
        Assert.Equal("Programming", lookup[0].Description);
        Assert.DoesNotContain("courseCount", json);
    }

    private async Task<List<CourseGroup>> PostQueryAsync(CourseGroupQuery query)
    {
        var response = await _client.PostAsJsonAsync($"{BaseUrl}/query", query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<CourseGroup>>())!;
    }
}
