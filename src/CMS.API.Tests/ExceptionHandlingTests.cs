using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CMS.API.Infrastructure;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CMS.API.Tests;

/// <summary>
/// ExceptionHandlingMiddleware: unhandled exceptions become one generic 500, and 400 / 401 / 403 are unchanged.
/// The partner repository always throws here; every other repository is the usual fake.
/// </summary>
public sealed class ExceptionHandlingTests : IDisposable
{
    private readonly CmsApiFactory _factory = new();
    private readonly CapturingLoggerProvider _logs = new();
    private readonly WebApplicationFactory<Program> _throwing;

    public ExceptionHandlingTests() => _throwing = CreateThrowing("Development");

    public void Dispose()
    {
        _throwing.Dispose();
        _factory.Dispose();
    }

    // ---------- 500 ----------

    [Theory]
    [InlineData("GET", "/api/partners", null)]
    [InlineData("POST", "/api/partners/query", "{}")]
    [InlineData("DELETE", "/api/partners/1", null)]
    [InlineData("GET", "/api/lookups/partners", null)]
    public async Task UnhandledException_Returns500WithGenericMessageOnly(string method, string url, string? body)
    {
        using var client = _throwing.CreateClient();

        var response = await SendAsync(client, method, url, body);

        await AssertGenericErrorAsync(response);
    }

    [Fact]
    public async Task UnhandledException_InProduction_ReturnsTheSameResponse()
    {
        using var production = CreateThrowing("Production");
        using var client = production.CreateClient();

        await AssertGenericErrorAsync(await client.GetAsync("/api/partners"));
    }

    [Fact]
    public async Task UnhandledException_IsLoggedWithMessageAndStackTrace()
    {
        using var client = _throwing.CreateClient();

        await client.GetAsync("/api/partners");

        var logged = Assert.Single(_logs.Errors, e => e.Category == typeof(ExceptionHandlingMiddleware).FullName);
        Assert.Equal(ThrowingPartnerRepository.SecretMessage, logged.Exception?.Message);
        Assert.Contains(nameof(ThrowingPartnerRepository), logged.Exception?.StackTrace);
    }

    // Without the CORS header the browser hides the response, and the client could not read the status or message.
    [Fact]
    public async Task UnhandledException_KeepsCorsHeader()
    {
        using var client = _throwing.CreateClient();
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:4200");

        var response = await client.GetAsync("/api/partners");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(["http://localhost:4200"], response.Headers.GetValues("Access-Control-Allow-Origin"));
    }

    // ---------- Unchanged responses ----------

    [Fact]
    public async Task WithoutToken_StillReturns401()
    {
        using var client = _throwing.CreateClient();
        client.DefaultRequestHeaders.Authorization = null;

        var response = await client.GetAsync("/api/partners");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(response.Headers.WwwAuthenticate, h => h.Scheme == "Bearer");
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task WrongPassword_StillReturns401WithItsOwnMessage()
    {
        using var client = _throwing.CreateClient();

        var response = await client.PostAsJsonAsync("/api/Auth/login", new { userId = "alice@example.com", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("""{"message":"Invalid credentials."}""", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task WithoutAdminRole_StillReturns403()
    {
        using var client = _throwing.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _factory.CreateAccessToken(roleIds: "User"));

        var response = await client.GetAsync("/api/appUsers");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task InvalidBody_StillReturns400WithFieldErrors()
    {
        using var client = _throwing.CreateClient();

        var response = await client.PostAsJsonAsync("/api/partners", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.True(problem.GetProperty("errors").TryGetProperty("Name", out _));
    }

    // ---------- helpers ----------

    private WebApplicationFactory<Program> CreateThrowing(string environment) =>
        _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IPartnerRepository>();
                services.AddSingleton<IPartnerRepository, ThrowingPartnerRepository>();
                services.AddSingleton<ILoggerProvider>(_logs);
            });
        });

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url, string? body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (body is not null)
        {
            request.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request);
    }

    /// <summary>The body is exactly { message }, so there is no room for a stack trace, SQL or connection details.</summary>
    internal static async Task AssertGenericErrorAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var text = await response.Content.ReadAsStringAsync();
        var property = Assert.Single(JsonDocument.Parse(text).RootElement.EnumerateObject());
        Assert.Equal("message", property.Name);
        Assert.Equal(ExceptionHandlingMiddleware.GenericMessage, property.Value.GetString());

        Assert.DoesNotContain("SELECT", text);
        Assert.DoesNotContain("Password", text);
        Assert.DoesNotContain("   at ", text);
        Assert.DoesNotContain(nameof(InvalidOperationException), text);
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<(string Category, Exception? Exception)> Errors { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Errors);

        public void Dispose() { }

        private sealed class CapturingLogger(string category, ConcurrentQueue<(string, Exception?)> errors) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (IsEnabled(logLevel))
                {
                    errors.Enqueue((category, exception));
                }
            }
        }
    }
}
