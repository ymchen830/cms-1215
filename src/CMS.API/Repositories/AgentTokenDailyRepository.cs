using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

/// <summary>Reads dbo.vw_AgentTokenDaily (read-only: the rows are written through AgentTokenSessionRepository).</summary>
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
               d.Cost
        FROM dbo.vw_AgentTokenDaily d
        INNER JOIN dbo.AppUser u ON u.UserId = d.UserId
        """;

    private const string OrderBySql = " ORDER BY d.UsageDate DESC, d.UserId ASC, d.Project ASC, d.Model ASC";

    /// <summary>
    /// The search: fixed SQL in which each filter is a parameter, and a filter left empty (NULL) matches every row.
    /// OPTION (RECOMPILE) lets SQL Server plan for the filters actually given.
    /// </summary>
    private const string QuerySql = SelectSql
        + " WHERE (@UserId IS NULL OR d.UserId = @UserId)"
        + " AND (@UsageDateFrom IS NULL OR d.UsageDate >= @UsageDateFrom)"
        + " AND (@UsageDateTo IS NULL OR d.UsageDate <= @UsageDateTo)"
        + " AND (@Project IS NULL OR d.Project LIKE @Project)"
        + " AND (@Model IS NULL OR d.Model = @Model)"
        + OrderBySql + " OPTION (RECOMPILE)";

    public async Task<IEnumerable<AgentTokenDaily>> QueryAsync(AgentTokenDailyQuery query)
    {
        var parameters = new DynamicParameters(new
        {
            UserId = SqlFilter.Text(query.UserId),
            Project = SqlFilter.Contains(query.Project),
            Model = SqlFilter.Text(query.Model),
        });
        parameters.Add("UsageDateFrom", SqlFilter.Date(query.UsageDateFrom), System.Data.DbType.Date);
        parameters.Add("UsageDateTo", SqlFilter.Date(query.UsageDateTo), System.Data.DbType.Date);

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AgentTokenDaily>(QuerySql, parameters);
    }
}
