using System.Net;
using System.Net.Http.Json;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>
/// Endpoint tests for /api/publishStatuses. A fresh factory (and fake repository) is created per test,
/// so tests are independent of each other and of SQL Server.
/// </summary>
public sealed class PublishStatusesEndpointTests : IDisposable
{
    private const string BaseUrl = "/api/publishStatuses";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public PublishStatusesEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- List ----------

    [Fact]
    public async Task GetAll_ReturnsAllStatusesOrderedByPkid()
    {
        var statuses = await _client.GetFromJsonAsync<List<PublishStatus>>(BaseUrl);

        Assert.NotNull(statuses);
        Assert.Equal([1, 2, 3], statuses.Select(s => (int)s.Pkid));
        Assert.Equal(5, statuses[1].CourseCount);
        Assert.Equal(3, statuses[1].Promotion2Count);
    }

    [Fact]
    public async Task GetAll_UsesCamelCaseJson()
    {
        var json = await _client.GetStringAsync(BaseUrl);

        Assert.Contains("\"pkid\":1", json);
        Assert.Contains("\"isDraft\":true", json);
        Assert.Contains("\"promotion2Count\":0", json);
    }

    // ---------- Filter ----------

    [Fact]
    public async Task Query_EmptyFilter_ReturnsAllStatuses()
    {
        var statuses = await PostQueryAsync(new PublishStatusQuery());

        Assert.Equal(3, statuses.Count);
    }

    [Fact]
    public async Task Query_Keyword_MatchesDescription()
    {
        var statuses = await PostQueryAsync(new PublishStatusQuery { Keyword = " 發布 " });

        var status = Assert.Single(statuses);
        Assert.Equal(2, status.Pkid);
    }

    [Fact]
    public async Task Query_IsPublishedTrue_ReturnsPublishedOnly()
    {
        var statuses = await PostQueryAsync(new PublishStatusQuery { IsPublished = true });

        Assert.Equal([2], statuses.Select(s => (int)s.Pkid));
    }

    [Fact]
    public async Task Query_FalseFlags_AreAppliedNotIgnored()
    {
        var statuses = await PostQueryAsync(new PublishStatusQuery { IsDraft = false, IsDiscontinued = false });

        Assert.Equal([2], statuses.Select(s => (int)s.Pkid));
    }

    [Fact]
    public async Task Query_NoMatch_ReturnsEmptyList()
    {
        var statuses = await PostQueryAsync(new PublishStatusQuery { Keyword = "no-such-status" });

        Assert.Empty(statuses);
    }

    // ---------- View ----------

    [Fact]
    public async Task GetById_ExistingStatus_ReturnsStatus()
    {
        var status = await _client.GetFromJsonAsync<PublishStatus>($"{BaseUrl}/1");

        Assert.NotNull(status);
        Assert.Equal("草稿", status.Description);
        Assert.True(status.IsDraft);
        Assert.False(status.IsPublished);
        Assert.Equal(2, status.CourseCount);
    }

    [Fact]
    public async Task GetById_UnknownStatus_Returns404()
    {
        var response = await _client.GetAsync($"{BaseUrl}/99");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("256")]
    public async Task GetById_InvalidId_Returns400(string id)
    {
        var response = await _client.GetAsync($"{BaseUrl}/{id}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Add ----------

    [Fact]
    public async Task Create_ValidRequest_Returns201AndPersists()
    {
        var request = new PublishStatusRequest { Pkid = 10, Description = "審核中", IsDraft = true, IsPublished = false, IsDiscontinued = false };

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.EndsWith($"{BaseUrl}/10", response.Headers.Location?.AbsolutePath, StringComparison.OrdinalIgnoreCase);

        var created = await response.Content.ReadFromJsonAsync<PublishStatus>();
        Assert.Equal(10, created!.Pkid);

        var fetched = await _client.GetFromJsonAsync<PublishStatus>($"{BaseUrl}/10");
        Assert.Equal("審核中", fetched!.Description);
        Assert.True(fetched.IsDraft);
        Assert.False(fetched.IsPublished);
        Assert.False(fetched.IsDiscontinued);
    }

    [Fact]
    public async Task Create_DuplicatePkid_Returns409()
    {
        var request = new PublishStatusRequest { Pkid = 1, Description = "Again", IsDraft = false, IsPublished = false, IsDiscontinued = false };

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_MissingDescription_Returns400()
    {
        var request = new PublishStatusRequest { Pkid = 11, Description = "", IsDraft = false, IsPublished = false, IsDiscontinued = false };

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("isDraft", "IsDraft")]
    [InlineData("isPublished", "IsPublished")]
    [InlineData("isDiscontinued", "IsDiscontinued")]
    public async Task Create_MissingFlag_Returns400WithFieldError(string field, string error)
    {
        var body = new System.Text.Json.Nodes.JsonObject
        {
            ["pkid"] = 20,
            ["description"] = "Flags",
            ["isDraft"] = false,
            ["isPublished"] = false,
            ["isDiscontinued"] = false,
        };
        body.Remove(field);

        var response = await _client.PostAsJsonAsync(BaseUrl, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(error, out _));
    }

    [Fact]
    public async Task Create_MissingPkid_Returns400()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, new { description = "No key" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_PkidOutOfTinyintRange_Returns400()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, new { pkid = 256, description = "Too big" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_DescriptionTooLong_Returns400()
    {
        var request = new PublishStatusRequest { Pkid = 12, Description = new string('x', 51), IsDraft = false, IsPublished = false, IsDiscontinued = false };

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Edit ----------

    [Fact]
    public async Task Update_ExistingStatus_Returns200AndPersists()
    {
        var request = new PublishStatusRequest { Pkid = 3, Description = "下架", IsDiscontinued = true, IsDraft = true, IsPublished = false };

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<PublishStatus>();
        Assert.Equal("下架", updated!.Description);

        var fetched = await _client.GetFromJsonAsync<PublishStatus>($"{BaseUrl}/3");
        Assert.Equal("下架", fetched!.Description);
        Assert.True(fetched.IsDraft);
        Assert.True(fetched.IsDiscontinued);
    }

    [Fact]
    public async Task Update_UnknownStatus_Returns404()
    {
        var request = new PublishStatusRequest { Pkid = 99, Description = "Nobody", IsDraft = false, IsPublished = false, IsDiscontinued = false };

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_MissingDescription_Returns400()
    {
        var request = new PublishStatusRequest { Pkid = 1, Description = "", IsDraft = false, IsPublished = false, IsDiscontinued = false };

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_UnusedStatus_Returns204AndRemoves()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/3");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{BaseUrl}/3")).StatusCode);
    }

    [Theory]
    [InlineData(1)] // used by courses only
    [InlineData(2)] // used by courses and promotions
    public async Task Delete_StatusInUse_Returns409(int pkid)
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/{pkid}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_UnknownStatus_Returns404()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/99");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Lookup ----------

    [Fact]
    public async Task Lookup_ReturnsSlimListOrderedByPkid()
    {
        var json = await _client.GetStringAsync("/api/lookups/publishStatuses");
        var lookup = await _client.GetFromJsonAsync<List<PublishStatusLookup>>("/api/lookups/publishStatuses");

        Assert.NotNull(lookup);
        Assert.Equal([1, 2, 3], lookup.Select(s => (int)s.Pkid));
        Assert.Equal("草稿", lookup[0].Description);
        Assert.DoesNotContain("courseCount", json);
    }

    private async Task<List<PublishStatus>> PostQueryAsync(PublishStatusQuery query)
    {
        var response = await _client.PostAsJsonAsync($"{BaseUrl}/query", query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<PublishStatus>>())!;
    }
}
