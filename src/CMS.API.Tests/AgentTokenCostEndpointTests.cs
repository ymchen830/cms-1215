using System.Net;
using System.Net.Http.Json;
using CMS.API.Infrastructure;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CMS.API.Tests;

/// <summary>
/// The cost POST /api/agent-token-sessions works out for each row from the ModelPricing settings.
/// The prices here are made up for the tests, under model ids the real price list does not have.
/// Expected costs are worked out by hand.
/// </summary>
public sealed class AgentTokenCostEndpointTests : IDisposable
{
    private const string Url = "/api/agent-token-sessions";

    // USD per million tokens.
    private static readonly Dictionary<string, string?> TestPrices = new()
    {
        ["ModelPricing:test-model:Input"] = "3",
        ["ModelPricing:test-model:Output"] = "15",
        ["ModelPricing:test-model:CacheWrite5m"] = "3.75",
        ["ModelPricing:test-model:CacheWrite1h"] = "6",
        ["ModelPricing:test-model:CacheRead"] = "0.3",
        ["ModelPricing:test-cheap-model:Input"] = "0.5",
        ["ModelPricing:test-cheap-model:Output"] = "0.5",
        ["ModelPricing:test-cheap-model:CacheWrite5m"] = "0.5",
        ["ModelPricing:test-cheap-model:CacheWrite1h"] = "0.5",
        ["ModelPricing:test-cheap-model:CacheRead"] = "0.5",
        // no CacheRead price
        ["ModelPricing:test-incomplete-model:Input"] = "1",
        ["ModelPricing:test-incomplete-model:Output"] = "1",
        ["ModelPricing:test-incomplete-model:CacheWrite5m"] = "1",
        ["ModelPricing:test-incomplete-model:CacheWrite1h"] = "1",
    };

    private readonly CapturingLoggerProvider _logs = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public AgentTokenCostEndpointTests()
    {
        _factory = new CmsApiFactory().WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration(config => config.AddInMemoryCollection(TestPrices))
             .ConfigureLogging(logging => logging.AddProvider(_logs)));
        _client = _factory.CreateClient();
        _client.DefaultRequestHeaders.Authorization = null;
        _client.DefaultRequestHeaders.Add(AgentReportApiKeyAttribute.HeaderName, CmsApiFactory.TestAgentReportApiKey);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private List<Models.AgentTokenSession> Rows =>
        ((FakeAgentTokenSessionRepository)_factory.Services.GetRequiredService<IAgentTokenSessionRepository>()).Rows;

    private Task<HttpResponseMessage> Submit(params object[] items) =>
        _client.PostAsJsonAsync(Url, new { sessionId = "session-1", userId = "alice@example.com", project = "cms-1215", items });

    private static object Item(string model, long input, long output, long cacheWrite, long cacheWrite1h, long cacheRead) =>
        new { usageDate = "2026-12-01", model, inputTokens = input, outputTokens = output, cacheWriteTokens = cacheWrite, cacheWrite1hTokens = cacheWrite1h, cacheReadTokens = cacheRead };

    [Fact]
    public async Task Submit_PricesEachKindOfTokenAtItsOwnPrice()
    {
        // 1000 x 3 + 2000 x 15 + (3000 - 1000) x 3.75 + 1000 x 6 + 10000 x 0.3
        // = 3000 + 30000 + 7500 + 6000 + 3000 = 49500 per million = 0.0495 USD
        var response = await Submit(Item("test-model", 1000, 2000, 3000, 1000, 10000));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0.0495m, Assert.Single(Rows).Cost);
    }

    [Fact]
    public async Task Submit_MatchesTheModelIdWithoutRegardToCase()
    {
        // 1000 x 3 = 3000 per million = 0.003 USD
        var response = await Submit(Item("TEST-Model", 1000, 0, 0, 0, 0));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0.003m, Assert.Single(Rows).Cost);
    }

    [Fact]
    public async Task Submit_ForAnUnknownModel_StoresNoCost_AndLogsAWarningNamingTheModel()
    {
        var response = await Submit(Item("test-model", 1000, 0, 0, 0, 0), Item("no-such-model", 1000, 2000, 3000, 1000, 10000));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0.003m, Assert.Single(Rows, r => r.Model == "test-model").Cost);
        Assert.Null(Assert.Single(Rows, r => r.Model == "no-such-model").Cost);
        Assert.Single(_logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("no-such-model"));
        Assert.DoesNotContain(_logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("test-model"));
    }

    [Fact]
    public async Task Submit_WithoutOneHourCacheWrites_PricesAllCacheWritesAtTheFiveMinutePrice()
    {
        // 4000 x 3.75 = 15000 per million = 0.015 USD
        var response = await _client.PostAsJsonAsync(Url, new
        {
            sessionId = "session-1", userId = "alice@example.com", project = "cms-1215",
            items = new[] { new { usageDate = "2026-12-01", model = "test-model", inputTokens = 0, outputTokens = 0, cacheWriteTokens = 4000, cacheReadTokens = 0 } },
        });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0.015m, Assert.Single(Rows).Cost);
    }

    [Theory]
    [InlineData(1, 0.000001)]  // 0.0000005 rounds away from zero
    [InlineData(3, 0.000002)]  // 0.0000015
    [InlineData(2, 0.000001)]  // 0.000001 exactly
    public async Task Submit_RoundsTheCostToSixDecimals_AsTheCostColumnKeepsIt(long input, decimal expected)
    {
        var response = await Submit(Item("test-cheap-model", input, 0, 0, 0, 0));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(expected, Assert.Single(Rows).Cost);
    }

    [Fact]
    public async Task Submit_ForAModelMissingOneOfItsPrices_StoresNoCost_AndLogsAWarning()
    {
        var response = await Submit(Item("test-incomplete-model", 1000, 0, 0, 0, 0));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(Assert.Single(Rows).Cost);
        Assert.Single(_logs.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("test-incomplete-model"));
    }

    [Fact]
    public async Task Submit_ResentAfterThePricesChange_StoresTheCostAtTheNewPrices()
    {
        // At the old prices: 1000 x 3 + 2000 x 15 + 4000 x 0.3 = 3000 + 30000 + 1200 = 34200 per million = 0.0342 USD
        var first = await Submit(Item("test-model", 1000, 2000, 0, 0, 4000));
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(0.0342m, Assert.Single(Rows).Cost);

        // ModelPricing reads the settings once, so new prices mean a restarted API over the same stored rows.
        var stored = (FakeAgentTokenSessionRepository)_factory.Services.GetRequiredService<IAgentTokenSessionRepository>();
        using var repriced = _factory.WithWebHostBuilder(b => b
            .ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ModelPricing:test-model:Input"] = "5",
                ["ModelPricing:test-model:Output"] = "25",
                ["ModelPricing:test-model:CacheRead"] = "0.5",
            }))
            .ConfigureTestServices(services =>
            {
                services.RemoveAll<IAgentTokenSessionRepository>();
                services.AddSingleton<IAgentTokenSessionRepository>(stored);
            }));
        using var client = repriced.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        client.DefaultRequestHeaders.Add(AgentReportApiKeyAttribute.HeaderName, CmsApiFactory.TestAgentReportApiKey);

        // The same session again, at the new prices: 1000 x 5 + 2000 x 25 + 4000 x 0.5 = 5000 + 50000 + 2000 = 57000 per million = 0.057 USD
        var resent = await client.PostAsJsonAsync(Url, new { sessionId = "session-1", userId = "alice@example.com", project = "cms-1215", items = new[] { Item("test-model", 1000, 2000, 0, 0, 4000) } });

        Assert.Equal(HttpStatusCode.NoContent, resent.StatusCode);
        Assert.Equal(0.057m, Assert.Single(stored.Rows).Cost);
    }

    [Fact]
    public async Task Submit_WithACostLargerThanTheCostColumnHolds_Returns400_AndStoresNothing()
    {
        // 400,000,000,000,000,000 x 3 per million = 1,200,000,000,000 USD; decimal(18,6) holds less than 1,000,000,000,000.
        var response = await Submit(Item("test-cheap-model", 1000, 0, 0, 0, 0), Item("test-model", 400_000_000_000_000_000, 0, 0, 0, 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Rows);
    }
}
