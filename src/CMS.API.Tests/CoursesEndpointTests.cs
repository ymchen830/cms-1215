using System.Net;
using System.Net.Http.Json;
using CMS.API.Models;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for /api/courses (fresh factory + fake repository per test).</summary>
public sealed class CoursesEndpointTests : IDisposable
{
    private const string BaseUrl = "/api/courses";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public CoursesEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static CourseRequest ValidRequest(int pkid = 0) => new()
    {
        Pkid = pkid,
        Title = " Docker 入門 ",
        CourseId = "DK-100",
        ProdCourseId = "DK100",
        FriendlyUrl = "docker-intro",
        DisplayOrder = 5,
        PartnerPkid = 1,
        CourseGroupPkid = 2,
        PublishStatusPkid = 2,
        ScheduleOn = new DateOnly(2026, 5, 1),
        ScheduleOff = new DateOnly(2026, 9, 30),
        Hour = 8,
        ListPrice = 6000,
        LearningCredit = 1.5m,
        Note = "  ",
        CanRepeat = true,
    };

    // ---------- List ----------

    [Fact]
    public async Task GetAll_ReturnsCoursesOrderedByDisplayOrderThenPkidDescending()
    {
        var courses = await _client.GetFromJsonAsync<List<Course>>(BaseUrl);

        Assert.NotNull(courses);
        Assert.Equal([2, 1, 3], courses.Select(c => c.Pkid));
    }

    [Fact]
    public async Task GetAll_ReturnsNestedForeignKeyObjects()
    {
        var courses = await _client.GetFromJsonAsync<List<Course>>(BaseUrl);

        var azure = courses!.Single(c => c.Pkid == 1);
        Assert.Equal("Microsoft", azure.Partner.Name);
        Assert.Equal("Cloud 雲端", azure.CourseGroup!.Description);
        Assert.Equal("已發布", azure.PublishStatus.Description);
        Assert.Null(courses!.Single(c => c.Pkid == 3).CourseGroup);
    }

    [Fact]
    public async Task GetAll_UsesCamelCaseJsonAndIsoDates()
    {
        var json = await _client.GetStringAsync(BaseUrl);

        Assert.Contains("\"pkid\":1", json);
        Assert.Contains("\"prodCourseId\":", json);
        Assert.Contains("\"partner\":{\"pkid\":1,\"name\":\"Microsoft\"}", json);
        Assert.Contains("\"scheduleOn\":\"2026-01-01\"", json);
        Assert.Contains("\"courseGroup\":null", json);
    }

    // ---------- Filter ----------

    [Fact]
    public async Task Query_EmptyFilter_ReturnsAllCourses()
    {
        var courses = await PostQueryAsync(new CourseQuery());

        Assert.Equal(3, courses.Count);
    }

    [Theory]
    [InlineData(" azure ", 1)]      // trimmed, case-insensitive, Title
    [InlineData("CS-101", 2)]       // CourseId
    [InlineData("ccna200", 3)]      // ProdCourseId
    [InlineData("csharp-prog", 2)]  // FriendlyUrl
    public async Task Query_Keyword_MatchesIdentifyingColumns(string keyword, int expectedPkid)
    {
        var courses = await PostQueryAsync(new CourseQuery { Keyword = keyword });

        Assert.Equal([expectedPkid], courses.Select(c => c.Pkid));
    }

    [Fact]
    public async Task Query_NoMatch_ReturnsEmptyList()
    {
        var courses = await PostQueryAsync(new CourseQuery { Keyword = "no-such-course" });

        Assert.Empty(courses);
    }

    [Fact]
    public async Task Query_ByPartner_ReturnsOnlyThatPartnersCourses()
    {
        var courses = await PostQueryAsync(new CourseQuery { PartnerPkid = 1 });

        Assert.Equal([2, 1], courses.Select(c => c.Pkid));
    }

    [Fact]
    public async Task Query_ByCourseGroup_ReturnsOnlyThatGroup()
    {
        var courses = await PostQueryAsync(new CourseQuery { CourseGroupPkid = 1 });

        Assert.Equal([2], courses.Select(c => c.Pkid));
    }

    [Fact]
    public async Task Query_ByPublishStatus_ReturnsOnlyThatStatus()
    {
        var courses = await PostQueryAsync(new CourseQuery { PublishStatusPkid = 3 });

        Assert.Equal([3], courses.Select(c => c.Pkid));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public async Task Query_ByCanRepeat_FiltersOnFlag(bool canRepeat, int expectedCount)
    {
        var courses = await PostQueryAsync(new CourseQuery { CanRepeat = canRepeat });

        Assert.Equal(expectedCount, courses.Count);
        Assert.All(courses, c => Assert.Equal(canRepeat, c.CanRepeat));
    }

    [Fact]
    public async Task Query_ScheduleOnRange_IsInclusive()
    {
        var courses = await PostQueryAsync(new CourseQuery
        {
            ScheduleOnFrom = new DateOnly(2026, 1, 1),
            ScheduleOnTo = new DateOnly(2026, 3, 1),
        });

        Assert.Equal([2, 1], courses.Select(c => c.Pkid));
    }

    [Fact]
    public async Task Query_ScheduleOffRange_IsInclusive()
    {
        var courses = await PostQueryAsync(new CourseQuery
        {
            ScheduleOffFrom = new DateOnly(2025, 12, 31),
            ScheduleOffTo = new DateOnly(2026, 6, 30),
        });

        Assert.Equal([2, 3], courses.Select(c => c.Pkid));
    }

    [Fact]
    public async Task Query_CombinedFilters_AreAnded()
    {
        var courses = await PostQueryAsync(new CourseQuery { PartnerPkid = 1, CanRepeat = false });

        Assert.Equal([2], courses.Select(c => c.Pkid));
    }

    // ---------- View ----------

    [Fact]
    public async Task GetById_ExistingCourse_ReturnsCourse()
    {
        var course = await _client.GetFromJsonAsync<Course>($"{BaseUrl}/1");

        Assert.NotNull(course);
        Assert.Equal("Azure 基礎", course.Title);
        Assert.Equal(2, course.FaqCount);
    }

    [Fact]
    public async Task GetById_UnknownCourse_Returns404()
    {
        var response = await _client.GetAsync($"{BaseUrl}/99");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("99999999999")] // outside int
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
        var created = await response.Content.ReadFromJsonAsync<Course>();
        Assert.Equal(4, created!.Pkid); // IDENTITY: body pkid is ignored
        Assert.EndsWith($"{BaseUrl}/4", response.Headers.Location?.AbsolutePath, StringComparison.OrdinalIgnoreCase);

        var fetched = await _client.GetFromJsonAsync<Course>($"{BaseUrl}/4");
        Assert.Equal("Docker 入門", fetched!.Title); // trimmed
        Assert.Equal("Microsoft", fetched.Partner.Name);
        Assert.Equal("Cloud 雲端", fetched.CourseGroup!.Description);
        Assert.Equal(new DateOnly(2026, 5, 1), fetched.ScheduleOn);
        Assert.Equal(1.5m, fetched.LearningCredit);
        Assert.Null(fetched.Note); // blank optional text becomes null
        Assert.True(fetched.CanRepeat);
    }

    [Fact]
    public async Task Create_WithoutCourseGroup_Succeeds()
    {
        var request = ValidRequest();
        request.CourseGroupPkid = null;

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Null((await response.Content.ReadFromJsonAsync<Course>())!.CourseGroup);
    }

    [Theory]
    [InlineData("title")]
    [InlineData("courseId")]
    [InlineData("prodCourseId")]
    [InlineData("friendlyUrl")]
    [InlineData("partnerPkid")]
    [InlineData("publishStatusPkid")]
    [InlineData("scheduleOn")]
    [InlineData("scheduleOff")]
    [InlineData("displayOrder")]
    [InlineData("canRepeat")]
    public async Task Create_MissingRequiredField_Returns400(string field)
    {
        var body = System.Text.Json.JsonSerializer.SerializeToNode(
            ValidRequest(), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!
            .AsObject();
        body.Remove(field);

        var response = await _client.PostAsJsonAsync(BaseUrl, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutPkid_Returns201()
    {
        var body = System.Text.Json.JsonSerializer.SerializeToNode(
            ValidRequest(), new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!
            .AsObject();
        body.Remove("pkid");

        var response = await _client.PostAsJsonAsync(BaseUrl, body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_TitleTooLong_Returns400()
    {
        var request = ValidRequest();
        request.Title = new string('x', 201);

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_NegativePrice_Returns400()
    {
        var request = ValidRequest();
        request.ListPrice = -1;

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(99, 2, 2)]  // unknown partner
    [InlineData(1, 99, 2)]  // unknown course group
    [InlineData(1, 2, 99)]  // unknown publish status
    public async Task Create_UnknownForeignKey_Returns400(short partner, short group, byte status)
    {
        var request = ValidRequest();
        request.PartnerPkid = partner;
        request.CourseGroupPkid = group;
        request.PublishStatusPkid = status;

        var response = await _client.PostAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{BaseUrl}/4")).StatusCode);
    }

    // ---------- Edit ----------

    [Fact]
    public async Task Update_ExistingCourse_Returns200AndPersists()
    {
        var request = ValidRequest(pkid: 3);
        request.CourseGroupPkid = 3;
        request.PartnerPkid = 3;

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = await _client.GetFromJsonAsync<Course>($"{BaseUrl}/3");
        Assert.Equal("Docker 入門", fetched!.Title);
        Assert.Equal("Oracle", fetched.Partner.Name);
        Assert.Equal("Security", fetched.CourseGroup!.Description);
    }

    [Fact]
    public async Task Update_UnknownCourse_Returns404()
    {
        var response = await _client.PutAsJsonAsync(BaseUrl, ValidRequest(pkid: 99));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_MissingTitle_Returns400()
    {
        var request = ValidRequest(pkid: 1);
        request.Title = "";

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_UnknownPartner_Returns400()
    {
        var request = ValidRequest(pkid: 1);
        request.PartnerPkid = 99;

        var response = await _client.PutAsJsonAsync(BaseUrl, request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_UnusedCourse_Returns204AndRemoves()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/2");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{BaseUrl}/2")).StatusCode);
    }

    [Theory]
    [InlineData(1)] // has FAQs
    [InlineData(3)] // is a hot course
    public async Task Delete_CourseInUse_Returns409(int pkid)
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/{pkid}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{BaseUrl}/{pkid}")).StatusCode);
    }

    [Fact]
    public async Task Delete_UnknownCourse_Returns404()
    {
        var response = await _client.DeleteAsync($"{BaseUrl}/99");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<List<Course>> PostQueryAsync(CourseQuery query)
    {
        var response = await _client.PostAsJsonAsync($"{BaseUrl}/query", query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<Course>>())!;
    }
}
