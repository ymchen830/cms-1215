using System.Net;
using System.Net.Http.Json;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>
/// Endpoint tests for /api/partners. A fresh factory (and fake repository) is created per test,
/// so tests are independent of each other and of SQL Server.
/// </summary>
public sealed class PartnersEndpointTests : IDisposable
{
    private const string BaseUrl = "/api/partners";
    private static readonly System.Text.Json.JsonSerializerOptions WebJson = new(System.Text.Json.JsonSerializerDefaults.Web);

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public PartnersEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static PartnerRequest ValidRequest(short pkid = 0) => new()
    {
        Pkid = pkid,
        Name = "AWS",
        AppKey = "AWS",
        NameOnPartnerMenu = "亞馬遜 AWS",
        NameOnCourseDetailPage = "亞馬遜",
        DisplayOrder = 5,
        ImageFilename = "aws.png",
    };

    // ---------- List ----------

    [Fact]
    public async Task GetAll_ReturnsPartnersOrderedByDisplayOrder()
    {
        var partners = await _client.GetFromJsonAsync<List<Partner>>(BaseUrl);

        Assert.NotNull(partners);
        Assert.Equal([2, 1, 3], partners.Select(p => (int)p.Pkid));
        Assert.Equal(4, partners[1].CourseCount);
        Assert.Equal(2, partners[1].CertificationCount);
        Assert.Equal(1, partners[1].PartnerCourseGroupCount);
    }

    [Fact]
    public async Task GetAll_UsesCamelCaseJson()
    {
        var json = await _client.GetStringAsync(BaseUrl);

        Assert.Contains("\"pkid\":1", json);
        Assert.Contains("\"nameOnPartnerMenu\":", json);
        Assert.Contains("\"partnerCourseGroupCount\":", json);
    }

    // ---------- Filter ----------

    [Fact]
    public async Task Query_EmptyFilter_ReturnsAllPartners()
    {
        var partners = await PostQueryAsync(new PartnerQuery());

        Assert.Equal(3, partners.Count);
    }

    [Theory]
    [InlineData(" cisco ", 2)]      // Name, trimmed, case-insensitive
    [InlineData("ORA", 3)]          // AppKey
    [InlineData("微軟 Micro", 1)]    // NameOnPartnerMenu
    [InlineData("甲骨文", 3)]        // NameOnCourseDetailPage
    [InlineData("ms.png", 1)]       // ImageFilename
    public async Task Query_Keyword_MatchesEveryStringColumn(string keyword, int expectedPkid)
    {
        var partners = await PostQueryAsync(new PartnerQuery { Keyword = keyword });

        Assert.Equal([expectedPkid], partners.Select(p => (int)p.Pkid));
    }

    [Fact]
    public async Task Query_NoMatch_ReturnsEmptyList()
    {
        var partners = await PostQueryAsync(new PartnerQuery { Keyword = "no-such-partner" });

        Assert.Empty(partners);
    }

    // ---------- View ----------

    [Fact]
    public async Task GetById_ExistingPartner_ReturnsPartner()
    {
        var partner = await _client.GetFromJsonAsync<Partner>($"{BaseUrl}/1");

        Assert.NotNull(partner);
        Assert.Equal("Microsoft", partner.Name);
        Assert.Equal("MS", partner.AppKey);
        Assert.Equal("ms.png", partner.ImageFilename);
    }

    [Fact]
    public async Task GetById_UnknownPartner_Returns404()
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
    public async Task Create_MissingDisplayOrder_Returns400WithFieldError()
    {
        var body = System.Text.Json.JsonSerializer.SerializeToNode(ValidRequest(), WebJson)!.AsObject();
        body.Remove("displayOrder");

        var response = await _client.PostAsJsonAsync(BaseUrl, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty("DisplayOrder", out _));
    }

    [Fact]
    public async Task Create_WithoutPkid_Returns201()
    {
        var body = System.Text.Json.JsonSerializer.SerializeToNode(ValidRequest(), WebJson)!.AsObject();
        body.Remove("pkid");

        var response = await _client.PostAsJsonAsync(BaseUrl, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_ValidRequest_Returns201WithNewPkid()
    {
        var response = await _client.PostAsJsonAsync(BaseUrl, ValidRequest(pkid: 77));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<Partner>();
        Assert.Equal(4, created!.Pkid); // IDENTITY: body pkid is ignored
        Assert.EndsWith($"{BaseUrl}/4", response.Headers.Location?.AbsolutePath, StringComparison.OrdinalIgnoreCase);

        var fetched = await _client.GetFromJsonAsync<Partner>($"{BaseUrl}/4");
        Assert.Equal("AWS", fetched!.Name);
        Assert.Equal("亞馬遜 AWS", fetched.NameOnPartnerMenu);
        Assert.Equal(5, fetched.DisplayOrder);
    }

    [Fact]
    public async Task Create_WithoutImageFilename_Returns201()
    {
        var request = ValidRequest();
        request.ImageFilename = null;

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null((await response.Content.ReadFromJsonAsync<Partner>())!.ImageFilename);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("appKey")]
    [InlineData("nameOnPartnerMenu")]
    [InlineData("nameOnCourseDetailPage")]
    public async Task Create_MissingRequiredField_Returns400(string field)
    {
        var body = new Dictionary<string, object?>
        {
            ["name"] = "AWS",
            ["appKey"] = "AWS",
            ["nameOnPartnerMenu"] = "AWS",
            ["nameOnCourseDetailPage"] = "AWS",
            ["displayOrder"] = 1,
            [field] = "",
        };

        var response = await _client.PostAsJsonAsync(BaseUrl, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_AppKeyTooLong_Returns400()
    {
        var request = ValidRequest();
        request.AppKey = new string('x', 11);

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_ImageFilenameTooLong_Returns400()
    {
        var request = ValidRequest();
        request.ImageFilename = new string('x', 51);

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Edit ----------

    [Fact]
    public async Task Update_ExistingPartner_Returns200AndPersists()
    {
        var request = ValidRequest(pkid: 2);
        request.Name = "Cisco Systems";
        request.ImageFilename = "cisco.png";

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Cisco Systems", (await response.Content.ReadFromJsonAsync<Partner>())!.Name);

        var fetched = await _client.GetFromJsonAsync<Partner>($"{BaseUrl}/2");
        Assert.Equal("Cisco Systems", fetched!.Name);
        Assert.Equal("cisco.png", fetched.ImageFilename);
    }

    [Fact]
    public async Task Update_UnknownPartner_Returns404()
    {
        var response = await _client.PutAsJsonAsync(BaseUrl, ValidRequest(pkid: 99));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_MissingName_Returns400()
    {
        var request = ValidRequest(pkid: 1);
        request.Name = "";

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_UnusedPartner_Returns204AndRemoves()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/2");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{BaseUrl}/2")).StatusCode);
    }

    [Theory]
    [InlineData(1)] // courses, certifications and course groups
    [InlineData(3)] // certifications only
    public async Task Delete_PartnerInUse_Returns409(int pkid)
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/{pkid}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_UnknownPartner_Returns404()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/99");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Lookup ----------

    [Fact]
    public async Task Lookup_ReturnsSlimListOrderedByDisplayOrder()
    {
        var json = await _client.GetStringAsync("/api/lookups/partners");
        var lookup = await _client.GetFromJsonAsync<List<PartnerLookup>>("/api/lookups/partners");

        Assert.NotNull(lookup);
        Assert.Equal([2, 1, 3], lookup.Select(p => (int)p.Pkid));
        Assert.Equal("Cisco", lookup[0].Name);
        Assert.DoesNotContain("courseCount", json);
    }

    private async Task<List<Partner>> PostQueryAsync(PartnerQuery query)
    {
        var response = await _client.PostAsJsonAsync($"{BaseUrl}/query", query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<Partner>>())!;
    }
}
