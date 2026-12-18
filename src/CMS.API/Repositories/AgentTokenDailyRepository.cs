using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

/// <summary>
/// Reads dbo.vw_AgentTokenDaily for the daily list and dbo.AgentTokenSession for the Token dashboard (read-only: the rows
/// are written through AgentTokenSessionRepository).
/// </summary>
public class AgentTokenDailyRepository(IDbConnectionFactory connectionFactory) : IAgentTokenDailyRepository
{
    private const string SelectSql = """
        SELECT d.UserId,
               u.UserName,
               d.UsageDate,
               d.Project,
               d.Model,
               d.TokensIn,
               d.TokensOut,
               d.CacheWriteTokens,
               d.CacheReadTokens,
               d.Cost,
               d.CostPartlyUnknown
        FROM dbo.vw_AgentTokenDaily d
        INNER JOIN dbo.AppUser u ON u.UserId = d.UserId
        """;

    private const string OrderBySql = " ORDER BY d.UsageDate DESC, d.UserId ASC, d.Project ASC, d.Model ASC";

    /// <summary>
    /// The filters, shared by the list and the dashboard so both select the same rows: each filter is a parameter, and a
    /// filter left empty (NULL) matches every row. The view and the table both go by the alias d.
    /// </summary>
    private const string FilterSql = " WHERE (@UserId IS NULL OR d.UserId = @UserId)"
        + " AND (@UsageDateFrom IS NULL OR d.UsageDate >= @UsageDateFrom)"
        + " AND (@UsageDateTo IS NULL OR d.UsageDate <= @UsageDateTo)"
        + " AND (@Project IS NULL OR d.Project LIKE @Project)"
        + " AND (@Model IS NULL OR d.Model = @Model)";

    /// <summary>The search. OPTION (RECOMPILE) lets SQL Server plan for the filters actually given.</summary>
    private const string QuerySql = SelectSql + FilterSql + OrderBySql + " OPTION (RECOMPILE)";

    /// <summary>Sums of the session rows, with the counts the cost rule needs (AgentTokenSummaryMath.Cost).</summary>
    private const string SumsSql = "SUM(d.TokensIn) AS TokensIn, SUM(d.TokensOut) AS TokensOut,"
        + " COUNT(*) AS [Rows], COUNT(d.Cost) AS PricedRows, SUM(d.Cost) AS KnownCost";

    private const string FromSessionSql = " FROM dbo.AgentTokenSession d";

    private const string DaysSql = "SELECT d.UsageDate, " + SumsSql
        + ", SUM(d.CacheWriteTokens) AS CacheWriteTokens, SUM(d.CacheReadTokens) AS CacheReadTokens,"
        + " COUNT(DISTINCT d.SessionId) AS SessionCount"
        + FromSessionSql + FilterSql + " GROUP BY d.UsageDate OPTION (RECOMPILE);";

    private const string DayModelsSql = "SELECT d.UsageDate, d.Model, " + SumsSql
        + FromSessionSql + FilterSql + " GROUP BY d.UsageDate, d.Model OPTION (RECOMPILE);";

    private const string ByModelSql = "SELECT d.Model AS [Key], d.Model AS Label, " + SumsSql
        + FromSessionSql + FilterSql + " GROUP BY d.Model OPTION (RECOMPILE);";

    private const string ByProjectSql = "SELECT d.Project AS [Key], d.Project AS Label, " + SumsSql
        + FromSessionSql + FilterSql + " GROUP BY d.Project OPTION (RECOMPILE);";

    private const string ByUserSql = "SELECT d.UserId AS [Key], MAX(u.UserName) AS Label, " + SumsSql
        + FromSessionSql + " INNER JOIN dbo.AppUser u ON u.UserId = d.UserId"
        + FilterSql + " GROUP BY d.UserId OPTION (RECOMPILE);";

    /// <summary>One row even when nothing matches (the sums are then NULL, read as 0).</summary>
    private const string TotalsSql = "SELECT ISNULL(SUM(d.TokensIn), 0) AS TokensIn, ISNULL(SUM(d.TokensOut), 0) AS TokensOut,"
        + " ISNULL(SUM(d.CacheWriteTokens), 0) AS CacheWriteTokens, ISNULL(SUM(d.CacheReadTokens), 0) AS CacheReadTokens,"
        + " COUNT(DISTINCT d.SessionId) AS SessionCount, COUNT(DISTINCT d.UsageDate) AS ActiveDays,"
        + " COUNT(*) AS [Rows], COUNT(d.Cost) AS PricedRows, SUM(d.Cost) AS KnownCost"
        + FromSessionSql + FilterSql + " OPTION (RECOMPILE);";

    private const string SummarySql = DaysSql + DayModelsSql + ByModelSql + ByProjectSql + ByUserSql + TotalsSql;

    public async Task<IEnumerable<AgentTokenDaily>> QueryAsync(AgentTokenDailyQuery query)
    {
        var parameters = Filters(query.UserId, query.Project, query.Model, query.UsageDateFrom, query.UsageDateTo);
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AgentTokenDaily>(QuerySql, parameters);
    }

    public async Task<AgentTokenSummaryData> SummaryAsync(AgentTokenSummaryQuery query, DateOnly previousFrom, DateOnly previousTo)
    {
        using var connection = connectionFactory.CreateConnection();

        var data = new AgentTokenSummaryData();
        var current = Filters(query.UserId, query.Project, query.Model, query.UsageDateFrom, query.UsageDateTo);
        using (var results = await connection.QueryMultipleAsync(SummarySql, current))
        {
            data.Days = (await results.ReadAsync<AgentTokenSummaryRow>()).ToList();
            data.DayModels = (await results.ReadAsync<AgentTokenSummaryRow>()).ToList();
            data.ByModel = (await results.ReadAsync<AgentTokenSummaryRow>()).ToList();
            data.ByProject = (await results.ReadAsync<AgentTokenSummaryRow>()).ToList();
            data.ByUser = (await results.ReadAsync<AgentTokenSummaryRow>()).ToList();
            data.Totals = await results.ReadSingleAsync<AgentTokenSummaryRow>();
        }

        var previous = Filters(query.UserId, query.Project, query.Model, previousFrom, previousTo);
        data.PreviousTotals = await connection.QuerySingleAsync<AgentTokenSummaryRow>(TotalsSql, previous);
        return data;
    }

    private static DynamicParameters Filters(string? userId, string? project, string? model, DateOnly? from, DateOnly? to)
    {
        var parameters = new DynamicParameters(new
        {
            UserId = SqlFilter.Text(userId),
            Project = SqlFilter.Contains(project),
            Model = SqlFilter.Text(model),
        });
        parameters.Add("UsageDateFrom", SqlFilter.Date(from), System.Data.DbType.Date);
        parameters.Add("UsageDateTo", SqlFilter.Date(to), System.Data.DbType.Date);
        return parameters;
    }
}
