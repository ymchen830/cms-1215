using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class AppRoleRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : IAppRoleRepository
{
    private const string TableName = "AppRole";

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

    /// <summary>
    /// The search: fixed SQL in which each filter is a parameter, and a filter left empty (NULL) matches every row.
    /// OPTION (RECOMPILE) lets SQL Server plan for the filters actually given.
    /// </summary>
    private const string QuerySql = SelectSql
        + " WHERE (@Keyword IS NULL OR r.RoleId LIKE @Keyword OR r.RoleName LIKE @Keyword OR r.Description LIKE @Keyword)"
        + " AND (@PermissionLevelMin IS NULL OR r.PermissionLevel >= @PermissionLevelMin)"
        + " AND (@PermissionLevelMax IS NULL OR r.PermissionLevel <= @PermissionLevelMax)"
        + OrderBySql + " OPTION (RECOMPILE)";

    public async Task<IEnumerable<AppRole>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AppRole>(SelectSql + OrderBySql);
    }

    public async Task<IEnumerable<AppRole>> QueryAsync(AppRoleQuery query)
    {
        var parameters = new
        {
            Keyword = SqlFilter.Contains(query.Keyword),
            query.PermissionLevelMin,
            query.PermissionLevelMax,
        };

        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AppRole>(QuerySql, parameters);
    }

    public async Task<AppRole?> GetByIdAsync(string roleId)
    {
        using var connection = connectionFactory.CreateConnection();
        return await GetByIdAsync(connection, null, roleId);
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
        using var transaction = await connection.OpenTransactionAsync();
        await connection.ExecuteAsync(sql, request, transaction);
        var created = (await GetByIdAsync(connection, transaction, request.RoleId))!;
        await audit.LogInsertAsync(transaction, TableName, created);
        transaction.Commit();
        return created;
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
        using var transaction = await connection.OpenTransactionAsync();
        var before = await GetByIdAsync(connection, transaction, request.RoleId);
        if (before is null || await connection.ExecuteAsync(sql, request, transaction) == 0)
        {
            return false; // disposing the uncommitted transaction rolls it back
        }

        var after = (await GetByIdAsync(connection, transaction, request.RoleId))!;
        await audit.LogUpdateAsync(transaction, TableName, before, after);
        transaction.Commit();
        return true;
    }

    public async Task<bool> DeleteAsync(string roleId)
    {
        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var deleted = await GetByIdAsync(connection, transaction, roleId);
        if (deleted is null || await connection.ExecuteAsync(
                "DELETE FROM dbo.AppRole WHERE RoleId = @RoleId;", new { RoleId = roleId }, transaction) == 0)
        {
            return false;
        }

        await audit.LogDeleteAsync(transaction, TableName, deleted);
        transaction.Commit();
        return true;
    }

    private static Task<AppRole?> GetByIdAsync(IDbConnection connection, IDbTransaction? transaction, string roleId) =>
        connection.QuerySingleOrDefaultAsync<AppRole>(SelectSql + " WHERE r.RoleId = @RoleId", new { RoleId = roleId }, transaction);
}
