using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace CMS.API.Tests;

/// <summary>Endpoint tests for POST /api/agent-token-daily/summary, the Admin Token dashboard.</summary>
public sealed class AgentTokenSummaryEndpointTests : IDisposable
{
    private const string Url = "/api/agent-token-daily/summary";
    private const string Alice = "alice@example.com";
    private const string Bob = "bob@example.com";
    private const string Opus = "claude-opus-5-5";
    private const string Haiku = "claude-haiku-5-5";

    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public AgentTokenSummaryEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private FakeAgentTokenDailyRepository Fake =>
        (FakeAgentTokenDailyRepository)_factory.Services.GetRequiredService<IAgentTokenDailyRepository>();

    private static AgentTokenSession Session(string sessionId, string userId, string date, string model, decimal? cost,
        long tokensIn = 100, long tokensOut = 10, string project = "cms-1215", long cacheRead = 0) => new()
    {
        SessionId = sessionId,
        UserId = userId,
        UsageDate = DateOnly.Parse(date),
        Project = project,
        Model = model,
        TokensIn = tokensIn,
        TokensOut = tokensOut,
        CacheReadTokens = cacheRead,
        Cost = cost,
    };

    private static object Range(string from, string to) => new { usageDateFrom = from, usageDateTo = to };

    private async Task<AgentTokenSummary> PostAsync(object body)
    {
        var response = await _client.PostAsJsonAsync(Url, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AgentTokenSummary>())!;
    }

    // ---------- Days ----------

    [Fact]
    public async Task Summary_ReturnsEveryDayOfTheRange_ZeroFillingDaysWithoutUsage()
    {
        Fake.Sessions.AddRange(
        [
            Session("s1", Alice, "2026-12-02", Opus, 1.5m, cacheRead: 60),
            Session("s2", Alice, "2026-12-02", Haiku, 0.5m),
            Session("s3", Bob, "2026-12-05", Opus, 2m),
            Session("s9", Bob, "2026-11-30", Opus, 9m), // outside the range
        ]);

        var summary = await PostAsync(Range("2026-12-01", "2026-12-07"));

        Assert.Equal(7, summary.Days.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), summary.Days[0].UsageDate);
        Assert.Equal(new DateOnly(2026, 12, 7), summary.Days[6].UsageDate);
        var dec2 = summary.Days[1];
        Assert.Equal((200L, 20L, 60L, (decimal?)2.0m, false, 2), (dec2.TokensIn, dec2.TokensOut, dec2.CacheReadTokens, dec2.Cost, dec2.CostPartlyUnknown, dec2.SessionCount));
        var empty = summary.Days[0];
        Assert.Equal((0L, 0L, (decimal?)0m, false, 0), (empty.TokensIn, empty.TokensOut, empty.Cost, empty.CostPartlyUnknown, empty.SessionCount));
        Assert.Equal(2, summary.Totals.ActiveDays);
        Assert.Equal(3, summary.Totals.SessionCount);
        Assert.Equal(4.0m, summary.Totals.Cost);
    }

    [Fact]
    public async Task Summary_DayModels_SplitEachDayByModel()
    {
        Fake.Sessions.AddRange([Session("s1", Alice, "2026-12-02", Opus, 1.5m), Session("s2", Bob, "2026-12-02", Haiku, 0.5m)]);

        var summary = await PostAsync(Range("2026-12-01", "2026-12-03"));

        Assert.Equal([(new DateOnly(2026, 12, 2), Haiku), (new DateOnly(2026, 12, 2), Opus)],
            summary.DayModels.Select(m => (m.UsageDate, m.Model)));
    }

    // ---------- Cost rule ----------

    [Fact]
    public async Task Summary_MixedCosts_KnownSumWithPartlyUnknown_AndAllUnknownIsNull()
    {
        Fake.Sessions.AddRange(
        [
            Session("s1", Alice, "2026-12-01", Opus, 1.25m),
            Session("s2", Alice, "2026-12-01", "claude-new-model", null), // the same day: mixed
            Session("s3", Alice, "2026-12-02", "claude-new-model", null), // a day with only unknown costs
        ]);

        var summary = await PostAsync(Range("2026-12-01", "2026-12-02"));

        Assert.Equal(((decimal?)1.25m, true), (summary.Days[0].Cost, summary.Days[0].CostPartlyUnknown));
        Assert.Equal(((decimal?)null, false), (summary.Days[1].Cost, summary.Days[1].CostPartlyUnknown));
        Assert.Equal(((decimal?)1.25m, true), (summary.Totals.Cost, summary.Totals.CostPartlyUnknown));
        var json = await (await _client.PostAsJsonAsync(Url, Range("2026-12-02", "2026-12-02"))).Content.ReadAsStringAsync();
        Assert.Contains("\"cost\":null", json);
    }

    // ---------- Groups ----------

    [Fact]
    public async Task Summary_Groups_ByKnownCost_UnknownLast_ThenTokens_WithUserNames()
    {
        Fake.UserNames[Alice] = "Alice Wang";
        Fake.Sessions.AddRange(
        [
            Session("s1", Alice, "2026-12-01", Haiku, 0.5m, tokensIn: 5000),
            Session("s2", Bob, "2026-12-01", Opus, 3m, project: "Course-Portal"),
            Session("s3", Bob, "2026-12-01", "claude-new-model", null, tokensIn: 99999),
        ]);

        var summary = await PostAsync(Range("2026-12-01", "2026-12-01"));

        Assert.Equal([Opus, Haiku, "claude-new-model"], summary.ByModel.Select(g => g.Key));
        Assert.Null(summary.ByModel[2].Cost);
        Assert.Equal(["Course-Portal", "cms-1215"], summary.ByProject.Select(g => g.Key));
        Assert.Equal([(Bob, Bob), (Alice, "Alice Wang")], summary.ByUser.Select(g => (g.Key, g.Label)));
        Assert.True(summary.ByUser[0].CostPartlyUnknown);
    }

    // ---------- Previous period and filters ----------

    [Fact]
    public async Task Summary_PreviousTotals_AreTheSameNumberOfDaysJustBefore_WithTheSameFilters()
    {
        Fake.Sessions.AddRange(
        [
            Session("p1", Alice, "2026-12-04", Opus, 1m),
            Session("p2", Alice, "2026-12-10", Opus, 2m),
            Session("p3", Bob, "2026-12-10", Opus, 50m),     // filtered out by user
            Session("old", Alice, "2026-12-03", Opus, 70m),  // before the previous period
            Session("c1", Alice, "2026-12-11", Opus, 4m),
        ]);

        var summary = await PostAsync(new { usageDateFrom = "2026-12-11", usageDateTo = "2026-12-17", userId = Alice });

        Assert.Equal((new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 10)), Fake.LastPreviousRange);
        Assert.Equal((3.0m, 2, 2), (summary.PreviousTotals.Cost!.Value, summary.PreviousTotals.SessionCount, summary.PreviousTotals.ActiveDays));
        Assert.Equal(4m, summary.Totals.Cost);
    }

    [Fact]
    public async Task Summary_PeriodWithoutUsage_HasZeroTotals()
    {
        var summary = await PostAsync(Range("2026-12-01", "2026-12-03"));

        Assert.Equal(3, summary.Days.Count);
        Assert.Equal((0, (decimal?)0m, false), (summary.Totals.SessionCount, summary.Totals.Cost, summary.Totals.CostPartlyUnknown));
        Assert.Equal(0, summary.PreviousTotals.SessionCount);
        Assert.Empty(summary.ByModel);
    }

    // ---------- Validation ----------

    [Theory]
    [InlineData("{}", "請選擇開始與結束日期")]
    [InlineData("""{"usageDateFrom":"2026-12-01"}""", "請選擇開始與結束日期")]
    [InlineData("""{"usageDateFrom":"2026-12-05","usageDateTo":"2026-12-01"}""", "開始日期不可晚於結束日期")]
    [InlineData("""{"usageDateFrom":"2025-12-01","usageDateTo":"2026-12-02"}""", "期間最多 366 天")]
    public async Task Summary_BadRange_Returns400WithMessage(string body, string message)
    {
        var response = await _client.PostAsync(Url, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Summary_Accepts366Days()
    {
        var summary = await PostAsync(Range("2025-12-02", "2026-12-02"));

        Assert.Equal(366, summary.Days.Count);
    }

    // ---------- Access ----------

    [Fact]
    public async Task Summary_WithoutToken_Returns401()
    {
        using var anonymous = _factory.CreateAnonymousClient();

        var response = await anonymous.PostAsJsonAsync(Url, Range("2026-12-01", "2026-12-02"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Summary_NonAdmin_Returns403()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url) { Content = JsonContent.Create(Range("2026-12-01", "2026-12-02")) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _factory.CreateAccessToken(Bob, "Bob Lin", "User"));

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
