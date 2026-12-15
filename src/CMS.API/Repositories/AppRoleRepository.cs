using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class AppRoleRepository(IDbConnectionFactory connectionFactory) : IAppRoleRepository
{
    private const string SelectSql = """
        SELECT r.pkid AS Pkid,
               r.RoleId,
               r.RoleName,
               r.PermissionLevel,
               r.Description,
               (SELECT COUNT(*) FROM dbo.AppUserRole ur WHERE ur.RoleId = r.RoleId) AS UserCount
        FROM dbo.AppRole r
        """;

    private const string OrderBySql = " ORDER BY r.RoleId ASC";

    public async Task<IEnumerable<AppRole>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AppRole>(SelectSql + OrderBySql);
    }

    public async Task<IEnumerable<AppRole>> QueryAsync(AppRoleQuery query)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            conditions.Add("(r.RoleId LIKE @Keyword OR r.RoleName LIKE @Keyword OR r.Description LIKE @Keyword)");
            parameters.Add("Keyword", $"%{EscapeLike(query.Keyword.Trim())}%");
        }

        if (query.PermissionLevelMin.HasValue)
        {
            conditions.Add("r.PermissionLevel >= @PermissionLevelMin");
            parameters.Add("PermissionLevelMin", query.PermissionLevelMin.Value);
        }

        if (query.PermissionLevelMax.HasValue)
        {
            conditions.Add("r.PermissionLevel <= @PermissionLevelMax");
            parameters.Add("PermissionLevelMax", query.PermissionLevelMax.Value);
        }

        var where = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : string.Empty;

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AppRole>(SelectSql + where + OrderBySql, parameters);
    }

    public async Task<AppRole?> GetByIdAsync(string roleId)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<AppRole>(
            SelectSql + " WHERE r.RoleId = @RoleId", new { RoleId = roleId });
    }

    public async Task<IEnumerable<AppRoleLookup>> GetLookupAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AppRoleLookup>(
            "SELECT r.RoleId, r.RoleName FROM dbo.AppRole r ORDER BY r.RoleId ASC");
    }

    public async Task<AppRole> CreateAsync(AppRoleRequest request)
    {
        const string sql = """
            INSERT INTO dbo.AppRole (RoleId, RoleName, PermissionLevel, Description)
            VALUES (@RoleId, @RoleName, @PermissionLevel, @Description);
            """;

        using var connection = connectionFactory.CreateConnection();
        await connection.ExecuteAsync(sql, request);
        return await connection.QuerySingleAsync<AppRole>(
            SelectSql + " WHERE r.RoleId = @RoleId", new { request.RoleId });
    }

    public async Task<bool> UpdateAsync(AppRoleRequest request)
    {
        const string sql = """
            UPDATE dbo.AppRole
            SET RoleName = @RoleName,
                PermissionLevel = @PermissionLevel,
                Description = @Description
            WHERE RoleId = @RoleId;
            """;

        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(sql, request) > 0;
    }

    public async Task<bool> DeleteAsync(string roleId)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(
            "DELETE FROM dbo.AppRole WHERE RoleId = @RoleId;", new { RoleId = roleId }) > 0;
    }

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
