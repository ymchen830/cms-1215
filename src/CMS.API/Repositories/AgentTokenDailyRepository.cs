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

    public async Task<IEnumerable<AgentTokenDaily>> QueryAsync(AgentTokenDailyQuery query)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.UserId))
        {
            conditions.Add("d.UserId = @UserId");
            parameters.Add("UserId", query.UserId.Trim());
        }

        if (query.UsageDateFrom.HasValue)
        {
            conditions.Add("d.UsageDate >= @UsageDateFrom");
            parameters.Add("UsageDateFrom", query.UsageDateFrom.Value.ToDateTime(TimeOnly.MinValue), System.Data.DbType.Date);
        }

        if (query.UsageDateTo.HasValue)
        {
            conditions.Add("d.UsageDate <= @UsageDateTo");
            parameters.Add("UsageDateTo", query.UsageDateTo.Value.ToDateTime(TimeOnly.MinValue), System.Data.DbType.Date);
        }

        if (!string.IsNullOrWhiteSpace(query.Project))
        {
            conditions.Add("d.Project LIKE @Project");
            parameters.Add("Project", $"%{EscapeLike(query.Project.Trim())}%");
        }

        if (!string.IsNullOrWhiteSpace(query.Model))
        {
            conditions.Add("d.Model = @Model");
            parameters.Add("Model", query.Model.Trim());
        }

        var where = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : string.Empty;

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AgentTokenDaily>(SelectSql + where + OrderBySql, parameters);
    }

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
