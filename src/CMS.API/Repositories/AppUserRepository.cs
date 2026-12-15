using System.Data;
using System.Data.Common;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class AppUserRepository(IDbConnectionFactory connectionFactory) : IAppUserRepository
{
    // PasswordHash is deliberately never selected.
    private const string SelectSql = """
        SELECT u.pkid AS Pkid,
               u.UserId,
               u.UserName,
               u.IsActive,
               u.PasswordUpdatedTime,
               (SELECT COUNT(*) FROM dbo.AppUserRole ur WHERE ur.UserId = u.UserId) AS RoleCount
        FROM dbo.AppUser u
        """;

    private const string OrderBySql = " ORDER BY u.UserId ASC";

    private const string RolesSql = """
        SELECT ur.UserId, r.RoleId, r.RoleName
        FROM dbo.AppUserRole ur
        INNER JOIN dbo.AppRole r ON r.RoleId = ur.RoleId
        """;

    private const string RolesOrderBySql = " ORDER BY r.RoleId ASC";

    private const string InsertRoleSql =
        "INSERT INTO dbo.AppUserRole (UserId, RoleId) VALUES (@UserId, @RoleId);";

    public async Task<IEnumerable<AppUser>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        var users = (await connection.QueryAsync<AppUser>(SelectSql + OrderBySql)).AsList();
        await AttachRolesAsync(connection, users);
        return users;
    }

    public async Task<IEnumerable<AppUser>> QueryAsync(AppUserQuery query)
    {
        var conditions = new List<string>();
        var parameters = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            conditions.Add("(u.UserId LIKE @Keyword OR u.UserName LIKE @Keyword)");
            parameters.Add("Keyword", $"%{EscapeLike(query.Keyword.Trim())}%");
        }

        if (query.IsActive.HasValue)
        {
            conditions.Add("u.IsActive = @IsActive");
            parameters.Add("IsActive", query.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.RoleId))
        {
            conditions.Add("EXISTS (SELECT 1 FROM dbo.AppUserRole f WHERE f.UserId = u.UserId AND f.RoleId = @RoleId)");
            parameters.Add("RoleId", query.RoleId);
        }

        var where = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : string.Empty;

        using var connection = connectionFactory.CreateConnection();
        var users = (await connection.QueryAsync<AppUser>(SelectSql + where + OrderBySql, parameters)).AsList();
        await AttachRolesAsync(connection, users);
        return users;
    }

    public async Task<AppUser?> GetByIdAsync(string userId)
    {
        using var connection = connectionFactory.CreateConnection();
        return await GetByIdAsync(connection, userId);
    }

    public async Task<AppUser> CreateAsync(AppUserRequest request, string passwordHash)
    {
        // PasswordUpdatedTime stays NULL: the user still has the default password ("never changed").
        const string sql = """
            INSERT INTO dbo.AppUser (UserId, UserName, IsActive, PasswordHash, PasswordUpdatedTime)
            VALUES (@UserId, @UserName, @IsActive, @PasswordHash, NULL);
            """;

        using var connection = connectionFactory.CreateConnection();
        await OpenAsync(connection);
        using (var transaction = connection.BeginTransaction())
        {
            await connection.ExecuteAsync(
                sql,
                new { request.UserId, request.UserName, request.IsActive, PasswordHash = passwordHash },
                transaction);
            await InsertRolesAsync(connection, transaction, request);
            transaction.Commit();
        }

        return (await GetByIdAsync(connection, request.UserId))!;
    }

    public async Task<bool> UpdateAsync(AppUserRequest request)
    {
        // PasswordHash / PasswordUpdatedTime are only changed by ResetPasswordAsync.
        const string sql = """
            UPDATE dbo.AppUser
            SET UserName = @UserName,
                IsActive = @IsActive
            WHERE UserId = @UserId;
            """;

        using var connection = connectionFactory.CreateConnection();
        await OpenAsync(connection);
        using var transaction = connection.BeginTransaction();

        var affected = await connection.ExecuteAsync(
            sql,
            new { request.UserId, request.UserName, request.IsActive },
            transaction);
        if (affected == 0)
        {
            transaction.Rollback();
            return false;
        }

        // n-n: delete-then-reinsert
        await connection.ExecuteAsync(
            "DELETE FROM dbo.AppUserRole WHERE UserId = @UserId;", new { request.UserId }, transaction);
        await InsertRolesAsync(connection, transaction, request);

        transaction.Commit();
        return true;
    }

    public async Task<bool> ResetPasswordAsync(string userId, string passwordHash)
    {
        const string sql = """
            UPDATE dbo.AppUser
            SET PasswordHash = @PasswordHash,
                PasswordUpdatedTime = GETDATE()
            WHERE UserId = @UserId;
            """;

        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(sql, new { UserId = userId, PasswordHash = passwordHash }) > 0;
    }

    public async Task<bool> DeleteAsync(string userId)
    {
        using var connection = connectionFactory.CreateConnection();
        await OpenAsync(connection);
        using var transaction = connection.BeginTransaction();

        await connection.ExecuteAsync(
            "DELETE FROM dbo.AppUserRole WHERE UserId = @UserId;", new { UserId = userId }, transaction);
        var affected = await connection.ExecuteAsync(
            "DELETE FROM dbo.AppUser WHERE UserId = @UserId;", new { UserId = userId }, transaction);

        transaction.Commit();
        return affected > 0;
    }

    private static async Task<AppUser?> GetByIdAsync(IDbConnection connection, string userId)
    {
        var user = await connection.QuerySingleOrDefaultAsync<AppUser>(
            SelectSql + " WHERE u.UserId = @UserId", new { UserId = userId });
        if (user is null)
        {
            return null;
        }

        var roles = await connection.QueryAsync<AppRoleLookup>(
            RolesSql + " WHERE ur.UserId = @UserId" + RolesOrderBySql, new { user.UserId });
        user.Roles = roles.AsList();
        return user;
    }

    /// <summary>Loads the role assignment with a separate query on the same connection.</summary>
    private static async Task AttachRolesAsync(IDbConnection connection, List<AppUser> users)
    {
        if (users.Count == 0)
        {
            return;
        }

        var rows = await connection.QueryAsync<UserRoleRow>(RolesSql + RolesOrderBySql);
        var byUser = rows.ToLookup(r => r.UserId, StringComparer.OrdinalIgnoreCase);
        foreach (var user in users)
        {
            user.Roles = byUser[user.UserId]
                .Select(r => new AppRoleLookup { RoleId = r.RoleId, RoleName = r.RoleName })
                .ToList();
        }
    }

    private static async Task InsertRolesAsync(IDbConnection connection, IDbTransaction transaction, AppUserRequest request)
    {
        var rows = request.RoleIds
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(roleId => new { request.UserId, RoleId = roleId })
            .ToList();
        if (rows.Count > 0)
        {
            await connection.ExecuteAsync(InsertRoleSql, rows, transaction);
        }
    }

    private static async Task OpenAsync(IDbConnection connection)
    {
        if (connection is DbConnection dbConnection)
        {
            await dbConnection.OpenAsync();
        }
        else
        {
            connection.Open();
        }
    }

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");

    private sealed class UserRoleRow
    {
        public string UserId { get; set; } = string.Empty;
        public string RoleId { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
    }
}
