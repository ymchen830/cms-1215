using System.Net;
using System.Net.Http.Json;
using CMS.API.Infrastructure;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for POST /api/agent-token-sessions, the SessionEnd hook's token usage report.</summary>
public sealed class AgentTokenSessionsEndpointTests : IDisposable
{
    private const string Url = "/api/agent-token-sessions";
    private const string ActiveUser = "alice@example.com";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public AgentTokenSessionsEndpointTests()
    {
        // The hook has no JWT: only the API key.
        _client = _factory.CreateAnonymousClient();
        _client.DefaultRequestHeaders.Add(AgentReportApiKeyAttribute.HeaderName, CmsApiFactory.TestAgentReportApiKey);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private List<Models.AgentTokenSession> Rows =>
        ((FakeAgentTokenSessionRepository)_factory.Services.GetRequiredService<IAgentTokenSessionRepository>()).Rows;

    private static object Item(string usageDate = "2026-12-01", string model = "claude-opus-5-5",
        long input = 10, long output = 20, long cacheWrite = 300, long cacheRead = 4000) =>
        new { usageDate, model, inputTokens = input, outputTokens = output, cacheWriteTokens = cacheWrite, cacheReadTokens = cacheRead };

    private static object Report(string sessionId = "session-1", string userId = ActiveUser, string project = "cms-1215", params object[] items) =>
        new { sessionId, userId, project, items = items.Length == 0 ? [Item()] : items };

    [Fact]
    public async Task Submit_StoresOneRowPerDateAndModel_WithAllInputTokensInTokensIn()
    {
        var response = await _client.PostAsJsonAsync(Url, Report(items:
        [
            Item("2026-12-01", "claude-opus-5-5", 10, 20, 300, 4000),
            Item("2026-12-01", "claude-haiku-5-5", 1, 2, 0, 0),
            Item("2026-12-02", "claude-opus-5-5", 5, 6, 7, 8),
        ]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var rows = Rows.OrderBy(r => r.UsageDate).ThenBy(r => r.Model).ToList();
        Assert.Equal(
            [
                ("session-1", ActiveUser, new DateOnly(2026, 12, 1), "cms-1215", "claude-haiku-5-5", 1L, 2L, 0L, 0L),
                ("session-1", ActiveUser, new DateOnly(2026, 12, 1), "cms-1215", "claude-opus-5-5", 4310L, 20L, 300L, 4000L),
                ("session-1", ActiveUser, new DateOnly(2026, 12, 2), "cms-1215", "claude-opus-5-5", 20L, 6L, 7L, 8L),
            ],
            rows.Select(r => (r.SessionId, r.UserId, r.UsageDate, r.Project, r.Model, r.TokensIn, r.TokensOut, r.CacheWriteTokens, r.CacheReadTokens)));
        Assert.All(rows, r => Assert.Null(r.Cost)); // costs come with ticket #9
    }

    // ---------- 1-hour cache writes ----------

    [Fact]
    public async Task Submit_StoresTheOneHourPartOfTheCacheWrites()
    {
        var response = await _client.PostAsJsonAsync(Url, Report(items:
            [new { usageDate = "2026-12-01", model = "claude-opus-5-5", inputTokens = 10, outputTokens = 20, cacheWriteTokens = 300, cacheWrite1hTokens = 200, cacheReadTokens = 4000 }]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var row = Assert.Single(Rows);
        Assert.Equal((4310L, 300L, 200L), (row.TokensIn, row.CacheWriteTokens, row.CacheWrite1hTokens));
    }

    [Fact]
    public async Task Submit_WithoutOneHourCacheWrites_StoresZero()
    {
        var body = new StringContent($$"""{"sessionId":"s","userId":"{{ActiveUser}}","project":"p","items":[{{ValidItemJson}}]}""", System.Text.Encoding.UTF8, "application/json");

        var response = await _client.PostAsync(Url, body);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0L, Assert.Single(Rows).CacheWrite1hTokens);
    }

    // ---------- API key ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wrong-key")]
    [InlineData("test-agent-report-key ")]
    public async Task Submit_WithoutTheRightApiKey_Returns401_AndStoresNothing(string? apiKey)
    {
        using var client = _factory.CreateAnonymousClient();
        if (apiKey is not null) client.DefaultRequestHeaders.Add(AgentReportApiKeyAttribute.HeaderName, apiKey);

        var response = await client.PostAsJsonAsync(Url, Report());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(Rows);
    }

    [Fact]
    public async Task Submit_WithAJwtButNoApiKey_Returns401()
    {
        using var client = _factory.CreateClient(); // signed in as Admin

        var response = await client.PostAsJsonAsync(Url, Report());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- Validation ----------

    /// <summary>One broken rule each, as a JSON body.</summary>
    public static TheoryData<string> InvalidReports => new()
    {
        """{"userId":"alice@example.com","project":"p","items":[ITEM]}""",                       // sessionId missing
        """{"sessionId":"  ","userId":"alice@example.com","project":"p","items":[ITEM]}""",
        $$"""{"sessionId":"{{new string('s', 101)}}","userId":"alice@example.com","project":"p","items":[ITEM]}""",
        """{"sessionId":"s","project":"p","items":[ITEM]}""",                                    // userId missing
        """{"sessionId":"s","userId":"alice@example.com","items":[ITEM]}""",                     // project missing
        """{"sessionId":"s","userId":"alice@example.com","project":" ","items":[ITEM]}""",
        $$"""{"sessionId":"s","userId":"alice@example.com","project":"{{new string('p', 201)}}","items":[ITEM]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p"}""",                      // items missing
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"model":"m","inputTokens":1,"outputTokens":1,"cacheWriteTokens":1,"cacheReadTokens":1}]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"usageDate":"2026-12-01","inputTokens":1,"outputTokens":1,"cacheWriteTokens":1,"cacheReadTokens":1}]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"usageDate":"2026-12-01","model":" ","inputTokens":1,"outputTokens":1,"cacheWriteTokens":1,"cacheReadTokens":1}]}""",
        $$"""{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"usageDate":"2026-12-01","model":"{{new string('m', 101)}}","inputTokens":1,"outputTokens":1,"cacheWriteTokens":1,"cacheReadTokens":1}]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"usageDate":"2026-12-01","model":"m","outputTokens":1,"cacheWriteTokens":1,"cacheReadTokens":1}]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"usageDate":"2026-12-01","model":"m","inputTokens":-1,"outputTokens":1,"cacheWriteTokens":1,"cacheReadTokens":1}]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"usageDate":"2026-12-01","model":"m","inputTokens":1,"outputTokens":-1,"cacheWriteTokens":1,"cacheReadTokens":1}]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"usageDate":"2026-12-01","model":"m","inputTokens":1,"outputTokens":1,"cacheWriteTokens":-1,"cacheReadTokens":1}]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"usageDate":"2026-12-01","model":"m","inputTokens":1,"outputTokens":1,"cacheWriteTokens":1,"cacheReadTokens":-1}]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[ITEM,{"usageDate":"2026-12-01","model":"m","inputTokens":1,"outputTokens":1,"cacheWriteTokens":1}]}""",
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[ITEM,null]}""",
        // the input tokens together are more than a bigint holds
        """{"sessionId":"s","userId":"alice@example.com","project":"p","items":[{"usageDate":"2026-12-01","model":"m","inputTokens":9223372036854775807,"outputTokens":1,"cacheWriteTokens":1,"cacheReadTokens":0}]}""",
    };

    [Theory]
    [InlineData(-1)]  // negative
    [InlineData(301)] // more than the cache writes
    public async Task Submit_WithOneHourCacheWritesOutOfRange_Returns400_AndStoresNothing(long cacheWrite1h)
    {
        var response = await _client.PostAsJsonAsync(Url, Report(items:
        [
            Item(model: "fine"),
            new { usageDate = "2026-12-01", model = "claude-opus-5-5", inputTokens = 10, outputTokens = 20, cacheWriteTokens = 300, cacheWrite1hTokens = cacheWrite1h, cacheReadTokens = 4000 },
        ]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Rows);
    }

    [Fact]
    public async Task Submit_WithAllCacheWritesInTheOneHourCache_Succeeds()
    {
        var response = await _client.PostAsJsonAsync(Url, Report(items:
            [new { usageDate = "2026-12-01", model = "claude-opus-5-5", inputTokens = 0, outputTokens = 0, cacheWriteTokens = 300, cacheWrite1hTokens = 300, cacheReadTokens = 0 }]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(300L, Assert.Single(Rows).CacheWrite1hTokens);
    }

    private const string ValidItemJson = """{"usageDate":"2026-12-01","model":"m","inputTokens":1,"outputTokens":1,"cacheWriteTokens":1,"cacheReadTokens":1}""";

    [Theory]
    [MemberData(nameof(InvalidReports))]
    public async Task Submit_Invalid_Returns400_AndStoresNothing(string json)
    {
        var body = new StringContent(json.Replace("ITEM", ValidItemJson), System.Text.Encoding.UTF8, "application/json");

        var response = await _client.PostAsync(Url, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Rows);
    }

    [Fact]
    public async Task Submit_AcceptsTheLongestValues()
    {
        var response = await _client.PostAsJsonAsync(Url, Report(new string('s', 100), ActiveUser, new string('p', 200),
            Item(model: new string('m', 100))));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // ---------- Users ----------

    [Theory]
    [InlineData("nobody@example.com")] // no such user
    [InlineData("carol@example.com")]  // inactive
    public async Task Submit_ForAnUnknownOrInactiveUser_Returns400_AndStoresNothing(string userId)
    {
        var response = await _client.PostAsJsonAsync(Url, Report(userId: userId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Rows);
    }

    [Fact]
    public async Task Submit_StoresTheUserIdAsTheUserTableHasIt()
    {
        var response = await _client.PostAsJsonAsync(Url, Report(userId: "ALICE@example.com"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(ActiveUser, Assert.Single(Rows).UserId);
    }

    [Theory]
    [InlineData("claude-opus-5-5")]
    [InlineData("CLAUDE-OPUS-5-5")]
    [InlineData(" claude-opus-5-5 ")]
    public async Task Submit_WithTheSameDateAndModelTwice_Returns400_AndStoresNothing(string secondModel)
    {
        var response = await _client.PostAsJsonAsync(Url, Report(items: [Item(model: "claude-opus-5-5"), Item(model: secondModel)]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Rows);
    }

    [Fact]
    public async Task Submit_TrimsTheNames()
    {
        var response = await _client.PostAsJsonAsync(Url, Report(" session-1 ", ActiveUser, " cms-1215 ", Item(model: " claude-opus-5-5 ")));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var row = Assert.Single(Rows);
        Assert.Equal(("session-1", "cms-1215", "claude-opus-5-5"), (row.SessionId, row.Project, row.Model));
    }

    // ---------- Taipei date ----------

    [Theory]
    [InlineData("2026-12-18", HttpStatusCode.NoContent)]  // already today in Taipei, still the 17th in UTC
    [InlineData("2026-12-19", HttpStatusCode.BadRequest)] // tomorrow in Taipei
    public async Task Submit_RejectsDatesAfterTodayInTaipei(string usageDate, HttpStatusCode expected)
    {
        // 16:30 UTC on the 17th is 00:30 on the 18th in Taipei (UTC+8).
        using var factory = _factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTimeOffset(2026, 12, 17, 16, 30, 0, TimeSpan.Zero)))));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        client.DefaultRequestHeaders.Add(AgentReportApiKeyAttribute.HeaderName, CmsApiFactory.TestAgentReportApiKey);

        var response = await client.PostAsJsonAsync(Url, Report(items: [Item(usageDate)]));

        Assert.Equal(expected, response.StatusCode);
    }

    // ---------- Empty items ----------

    [Fact]
    public async Task Submit_SkipsItemsWithoutTokens()
    {
        var response = await _client.PostAsJsonAsync(Url, Report(items: [Item(model: "used"), Item(model: "unused", input: 0, output: 0, cacheWrite: 0, cacheRead: 0)]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("used", Assert.Single(Rows).Model);
    }

    [Fact]
    public async Task Submit_WithNoTokensAtAll_Succeeds_AndChangesNothing()
    {
        await _client.PostAsJsonAsync(Url, Report(items: [Item(model: "before")]));

        var response = await _client.PostAsJsonAsync(Url, Report(items: [Item(input: 0, output: 0, cacheWrite: 0, cacheRead: 0)]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("before", Assert.Single(Rows).Model);
    }

    // ---------- Resubmitting ----------

    [Fact]
    public async Task Submit_TheSameSessionAgain_ReplacesItsRows()
    {
        await _client.PostAsJsonAsync(Url, Report(items: [Item("2026-12-01", "claude-opus-5-5", 1, 1, 1, 1), Item("2026-12-01", "claude-haiku-5-5")]));
        await _client.PostAsJsonAsync(Url, Report("other-session", items: [Item()]));

        var response = await _client.PostAsJsonAsync(Url, Report(items: [Item("2026-12-01", "claude-opus-5-5", 2, 2, 2, 2), Item("2026-12-02", "claude-opus-5-5")]));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var session = Rows.Where(r => r.SessionId == "session-1").OrderBy(r => r.UsageDate).ToList();
        Assert.Equal(
            [(new DateOnly(2026, 12, 1), "claude-opus-5-5", 6L), (new DateOnly(2026, 12, 2), "claude-opus-5-5", 4310L)],
            session.Select(r => (r.UsageDate, r.Model, r.TokensIn)));
        Assert.Single(Rows, r => r.SessionId == "other-session");
    }

    [Fact]
    public async Task Submit_ASessionOfAnotherUser_Returns409_AndChangesNothing()
    {
        await _client.PostAsJsonAsync(Url, Report(userId: "bob@example.com", items: [Item(model: "bobs")]));

        var response = await _client.PostAsJsonAsync(Url, Report(userId: ActiveUser, items: [Item(model: "alices")]));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var row = Assert.Single(Rows);
        Assert.Equal(("bob@example.com", "bobs"), (row.UserId, row.Model));
    }

    // ---------- Swagger ----------

    [Fact]
    public async Task Swagger_AsksForTheApiKeyOnlyOnThisEndpoint()
    {
        using var doc = System.Text.Json.JsonDocument.Parse(await _client.GetStringAsync("/swagger/v1/swagger.json"));
        var paths = doc.RootElement.GetProperty("paths");

        string Schemes(string path, string method) => string.Join(",", paths.GetProperty(path).GetProperty(method)
            .TryGetProperty("security", out var security) ? security.EnumerateArray().SelectMany(r => r.EnumerateObject().Select(p => p.Name)) : ["(global)"]);

        Assert.Equal("ApiKey", Schemes(Url, "post"));
        Assert.Equal("(global)", Schemes("/api/menuItems", "get"));
        Assert.Equal(["Bearer"], doc.RootElement.GetProperty("security").EnumerateArray().SelectMany(r => r.EnumerateObject().Select(p => p.Name)));
    }
}
