using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for POST /api/agent-token-daily/query, the Admin daily usage report (vw_AgentTokenDaily).</summary>
public sealed class AgentTokenDailyEndpointTests : IDisposable
{
    private const string Url = "/api/agent-token-daily/query";
    private const string Alice = "alice@example.com";
    private const string Bob = "bob@example.com";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public AgentTokenDailyEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private List<AgentTokenDaily> Rows =>
        ((FakeAgentTokenDailyRepository)_factory.Services.GetRequiredService<IAgentTokenDailyRepository>()).Rows;

    private static AgentTokenDaily Row(string userId, string date, string project, string model,
        long tokensIn = 100, long tokensOut = 10, decimal? cost = 1.5m) => new()
    {
        UserId = userId,
        UsageDate = DateOnly.Parse(date),
        Project = project,
        Model = model,
        TokensIn = tokensIn,
        TokensOut = tokensOut,
        Cost = cost,
    };

    // ---------- Filters ----------

    private void SeedFilterRows() => Rows.AddRange(
    [
        Row(Alice, "2026-11-30", "cms-1215", "claude-opus-5-5"),
        Row(Alice, "2026-12-01", "cms-1215", "claude-haiku-5-5"),
        Row(Bob, "2026-12-01", "Course-Portal", "claude-opus-5-5"),
        Row(Bob, "2026-12-02", "cms-1215", "claude-sonnet-5-5"),
        Row(Alice, "2026-12-03", "playground", "claude-opus-5-5"),
    ]);

    [Fact]
    public async Task Query_UserId_ReturnsOnlyThatUsersRows()
    {
        SeedFilterRows();

        var rows = await PostQueryAsync(new AgentTokenDailyQuery { UserId = Bob });

        Assert.Equal([("2026-12-02", Bob), ("2026-12-01", Bob)], Keys(rows));
    }

    [Fact]
    public async Task Query_DateRange_IsInclusive()
    {
        SeedFilterRows();

        var rows = await PostQueryAsync(new AgentTokenDailyQuery
        {
            UsageDateFrom = new DateOnly(2026, 12, 1),
            UsageDateTo = new DateOnly(2026, 12, 2),
        });

        Assert.Equal(["2026-12-02", "2026-12-01", "2026-12-01"], rows.Select(r => r.UsageDate.ToString("yyyy-MM-dd")));
    }

    [Fact]
    public async Task Query_DateFromOnly_HasNoUpperBound()
    {
        SeedFilterRows();

        var rows = await PostQueryAsync(new AgentTokenDailyQuery { UsageDateFrom = new DateOnly(2026, 12, 2) });

        Assert.Equal(["2026-12-03", "2026-12-02"], rows.Select(r => r.UsageDate.ToString("yyyy-MM-dd")));
    }

    [Fact]
    public async Task Query_DateToOnly_HasNoLowerBound()
    {
        SeedFilterRows();

        var rows = await PostQueryAsync(new AgentTokenDailyQuery { UsageDateTo = new DateOnly(2026, 11, 30) });

        Assert.Equal(["2026-11-30"], rows.Select(r => r.UsageDate.ToString("yyyy-MM-dd")));
    }

    [Theory]
    [InlineData("cms", new[] { "cms-1215", "cms-1215", "cms-1215" })]
    [InlineData("PORTAL", new[] { "Course-Portal" })] // contains, case-insensitive like SQL Server
    [InlineData("  play ", new[] { "playground" })]   // trimmed
    public async Task Query_ProjectKeyword_MatchesContains(string keyword, string[] expected)
    {
        SeedFilterRows();

        var rows = await PostQueryAsync(new AgentTokenDailyQuery { Project = keyword });

        Assert.Equal(expected, rows.Select(r => r.Project));
    }

    [Fact]
    public async Task Query_Model_MatchesTheWholeModelId()
    {
        SeedFilterRows();

        var exact = await PostQueryAsync(new AgentTokenDailyQuery { Model = "claude-opus-5-5" });
        var partial = await PostQueryAsync(new AgentTokenDailyQuery { Model = "opus" });

        Assert.Equal(["2026-12-03", "2026-12-01", "2026-11-30"], exact.Select(r => r.UsageDate.ToString("yyyy-MM-dd")));
        Assert.Empty(partial);
    }

    [Fact]
    public async Task Query_CombinedFilters_AreAnded()
    {
        SeedFilterRows();

        var rows = await PostQueryAsync(new AgentTokenDailyQuery
        {
            UserId = Alice,
            UsageDateFrom = new DateOnly(2026, 12, 1),
            Project = "cms",
            Model = "claude-haiku-5-5",
        });

        Assert.Equal([("2026-12-01", Alice)], Keys(rows));
    }

    private static IEnumerable<(string, string)> Keys(IEnumerable<AgentTokenDaily> rows) =>
        rows.Select(r => (r.UsageDate.ToString("yyyy-MM-dd"), r.UserId));

    private async Task<List<AgentTokenDaily>> PostQueryAsync(AgentTokenDailyQuery query)
    {
        var response = await _client.PostAsJsonAsync(Url, query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<AgentTokenDaily>>())!;
    }

    // ---------- Access ----------

    [Fact]
    public async Task Query_WithoutToken_Returns401()
    {
        using var anonymous = _factory.CreateAnonymousClient();

        var response = await anonymous.PostAsJsonAsync(Url, new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Query_NonAdmin_Returns403()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url) { Content = JsonContent.Create(new { }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _factory.CreateAccessToken(Bob, "Bob Lin", "User"));

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Query_Admin_EmptyFilter_ReturnsEveryRowNewestDateFirst_WithUnknownCostAsNull()
    {
        Rows.AddRange(
        [
            Row(Alice, "2026-12-01", "cms-1215", "claude-opus-5-5", 4310, 20, 0.25m),
            Row(Bob, "2026-12-03", "other", "claude-haiku-5-5", 3, 2, null),
            Row(Alice, "2026-12-02", "cms-1215", "claude-opus-5-5"),
        ]);

        var response = await _client.PostAsJsonAsync(Url, new { });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rows = (await response.Content.ReadFromJsonAsync<List<AgentTokenDaily>>())!;
        Assert.Equal(
            [new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 1)],
            rows.Select(r => r.UsageDate));
        Assert.Null(rows[0].Cost);
        Assert.Equal((Alice, "cms-1215", "claude-opus-5-5", 4310L, 20L, (decimal?)0.25m),
            (rows[2].UserId, rows[2].Project, rows[2].Model, rows[2].TokensIn, rows[2].TokensOut, rows[2].Cost));
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"cost\":null", json);
    }

    [Fact]
    public async Task Query_ReturnsCostPartlyUnknown_ForRowsMixingPricedAndUnpricedSessions()
    {
        var mixed = Row(Alice, "2026-12-01", "cms-1215", "claude-opus-5-5", cost: 0.5m);
        mixed.CostPartlyUnknown = true;
        Rows.AddRange([mixed, Row(Bob, "2026-12-01", "cms-1215", "claude-opus-5-5")]);

        var response = await _client.PostAsJsonAsync(Url, new { });

        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"costPartlyUnknown\":true", json);
        Assert.Contains("\"costPartlyUnknown\":false", json);
    }
}
