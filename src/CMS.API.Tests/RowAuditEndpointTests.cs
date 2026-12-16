using System.Data;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;

namespace CMS.API.Tests;

public sealed class RowAuditEndpointTests : IDisposable
{
    private readonly CmsApiFactory _factory = new();
    private readonly HttpClient _client;

    public RowAuditEndpointTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<List<RowAuditEntry>> GetAsync(string tableName, int pkid) =>
        (await _client.GetFromJsonAsync<List<RowAuditEntry>>($"/api/rowaudit?tableName={tableName}&pkid={pkid}"))!;

    [Fact]
    public async Task Get_ReturnsOnlyTheRecordsRows_NewestFirst()
    {
        var rows = await GetAsync("Course", 1);

        // Not Course 12 and not Partner 1; Note and Hour share a DateTime, so the later row comes first.
        Assert.Equal(["Note", "Hour", "Title,ListPrice", "Azure 入門"], rows.Select(r => r.ActionDesc));
        Assert.Equal(["carol", "alice", "bob", "alice"], rows.Select(r => r.UserName));
        Assert.Equal(["Update", "Update", "Update", "Insert"], rows.Select(r => r.ActionType));
        Assert.Equal(new DateTime(2026, 6, 4, 14, 30, 0), rows[0].DateTime);
    }

    [Fact]
    public async Task Get_FiltersByPkid_AndByTableName()
    {
        Assert.Equal("Other course", Assert.Single(await GetAsync("Course", 12)).ActionDesc);
        Assert.Equal("Microsoft", Assert.Single(await GetAsync("Partner", 1)).ActionDesc);
    }

    [Fact]
    public async Task Get_ReturnsExactlyTheFourFields()
    {
        var json = await _client.GetFromJsonAsync<JsonElement>("/api/rowaudit?tableName=Partner&pkid=1");

        Assert.Equal(["dateTime", "userName", "actionType", "actionDesc"],
            json[0].EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Get_RecordWithoutHistory_ReturnsEmptyList() => Assert.Empty(await GetAsync("Course", 999));

    [Theory]
    [InlineData("/api/rowaudit")]
    [InlineData("/api/rowaudit?tableName=Course")]
    [InlineData("/api/rowaudit?pkid=1")]
    [InlineData("/api/rowaudit?tableName=&pkid=1")]
    [InlineData("/api/rowaudit?tableName=Course&pkid=abc")]
    public async Task Get_MissingOrInvalidParameter_Returns400(string url) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync(url)).StatusCode);

    // ---------- The history of an Admin-only table is Admin-only too ----------

    [Theory]
    [InlineData("AppUser", HttpStatusCode.Forbidden)]
    [InlineData("appuser", HttpStatusCode.Forbidden)]
    [InlineData("AppUser%20", HttpStatusCode.Forbidden)] // SQL Server ignores trailing spaces when comparing
    [InlineData("AppRole", HttpStatusCode.Forbidden)]
    [InlineData("PublishStatus", HttpStatusCode.Forbidden)]
    [InlineData("MenuGroup", HttpStatusCode.Forbidden)]
    [InlineData("MenuItem", HttpStatusCode.Forbidden)]
    [InlineData("SomethingElse", HttpStatusCode.Forbidden)]
    [InlineData("Course", HttpStatusCode.OK)]
    [InlineData("CourseGroup", HttpStatusCode.OK)]
    [InlineData("Partner", HttpStatusCode.OK)]
    [InlineData("FeaturedPromoItem", HttpStatusCode.OK)]
    public async Task Get_NonAdmin_OnlySeesOpenTables(string tableName, HttpStatusCode expected)
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _factory.CreateAccessToken(roleIds: "User"));

        var response = await _client.GetAsync($"/api/rowaudit?tableName={tableName}&pkid=1");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Get_Admin_SeesAdminTables() =>
        Assert.Equal("alice@example.com", Assert.Single(await GetAsync("AppUser", 1)).ActionDesc);

    // ---------- The real repository's SQL ----------

    [Fact]
    public async Task Repository_FiltersAndSortsInSql_WithParameters()
    {
        var factory = new ScriptedFactory();

        var row = Assert.Single(await new RowAuditRepository(factory).GetHistoryAsync("Course", 123));

        Assert.Equal("Course", factory.TableName);
        Assert.Equal("123", factory.PrimaryKeyValues);
        Assert.Contains("a.TableName = @TableName", factory.Sql);
        Assert.Contains("a.PrimaryKeyValues = @PrimaryKeyValues", factory.Sql);
        Assert.Contains("ORDER BY a.[DateTime] DESC, a.pkid DESC", factory.Sql);
        Assert.Equal(new DateTime(2026, 6, 4, 14, 30, 0), row.DateTime);
        Assert.Equal("alice", row.UserName);
        Assert.Equal("Update", row.ActionType);
        Assert.Null(row.ActionDesc);
    }

    private sealed class ScriptedFactory : IDbConnectionFactory
    {
        public string Sql { get; private set; } = string.Empty;
        public object? TableName { get; private set; }
        public object? PrimaryKeyValues { get; private set; }

        public IDbConnection CreateConnection() => new ScriptedDbConnection(command =>
        {
            Sql = command.CommandText;
            TableName = command.Param("TableName");
            PrimaryKeyValues = command.Param("PrimaryKeyValues");

            var table = new DataTable();
            table.Columns.Add("DateTime", typeof(DateTime));
            table.Columns.Add("UserName", typeof(string));
            table.Columns.Add("ActionType", typeof(string));
            table.Columns.Add("ActionDesc", typeof(string));
            table.Rows.Add(new DateTime(2026, 6, 4, 14, 30, 0), "alice", "Update", DBNull.Value);
            return table;
        });
    }
}
