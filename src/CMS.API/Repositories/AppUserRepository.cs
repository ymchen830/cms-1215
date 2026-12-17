using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CMS.API.Repositories;

public class AppUserRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : IAppUserRepository
{
    internal const string TableName = "AppUser";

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

    public async Task<IEnumerable<AppUserLookup>> GetLookupAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AppUserLookup>(
            "SELECT u.UserId, u.UserName FROM dbo.AppUser u ORDER BY u.UserId ASC");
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
        using var transaction = await connection.OpenTransactionAsync();
        await connection.ExecuteAsync(
            sql,
            new { request.UserId, request.UserName, request.IsActive, PasswordHash = passwordHash },
            transaction);
        await InsertRolesAsync(connection, transaction, request);

        var created = (await GetByIdAsync(connection, request.UserId, transaction))!;
        await audit.LogInsertAsync(transaction, TableName, created);
        transaction.Commit();
        return created;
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
        using var transaction = await connection.OpenTransactionAsync();

        var before = await GetByIdAsync(connection, request.UserId, transaction);
        if (before is null || await connection.ExecuteAsync(
                sql,
                new { request.UserId, request.UserName, request.IsActive },
                transaction) == 0)
        {
            return false; // disposing the uncommitted transaction rolls it back
        }

        // n-n: delete-then-reinsert
        await connection.ExecuteAsync(
            "DELETE FROM dbo.AppUserRole WHERE UserId = @UserId;", new { request.UserId }, transaction);
        await InsertRolesAsync(connection, transaction, request);

        // Roles is part of the model, so a changed role assignment shows up as "RoleCount,Roles".
        var after = (await GetByIdAsync(connection, request.UserId, transaction))!;
        await audit.LogUpdateAsync(transaction, TableName, before, after);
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
        using var transaction = await connection.OpenTransactionAsync();
        var before = await GetByIdAsync(connection, userId, transaction);
        if (before is null || await connection.ExecuteAsync(
                sql, new { UserId = userId, PasswordHash = passwordHash }, transaction) == 0)
        {
            return false;
        }

        // PasswordHash is not in the model (never exposed), so the audit shows "PasswordUpdatedTime".
        var after = (await GetByIdAsync(connection, userId, transaction))!;
        await audit.LogUpdateAsync(transaction, TableName, before, after);
        transaction.Commit();
        return true;
    }

    public async Task<AppUserDeleteResult> DeleteAsync(string userId)
    {
        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync(); // disposing it uncommitted rolls it back

        var deleted = await GetByIdAsync(connection, userId, transaction);
        if (deleted is null)
        {
            return AppUserDeleteResult.NotFound;
        }

        await connection.ExecuteAsync(
            "DELETE FROM dbo.AppUserRole WHERE UserId = @UserId;", new { UserId = userId }, transaction);
        try
        {
            if (await connection.ExecuteAsync(
                    "DELETE FROM dbo.AppUser WHERE UserId = @UserId;", new { UserId = userId }, transaction) == 0)
            {
                return AppUserDeleteResult.NotFound;
            }
        }
        catch (SqlException ex) when (ex.Number == SqlErrors.ForeignKeyViolation)
        {
            return AppUserDeleteResult.InUse; // e.g. FK_AgentTokenSession_AppUser; the role rows come back on rollback
        }

        await audit.LogDeleteAsync(transaction, TableName, deleted);
        transaction.Commit();
        return AppUserDeleteResult.Done;
    }

    /// <summary>The user with its roles. Internal so AuthRepository can audit its AppUser updates the same way.</summary>
    internal static async Task<AppUser?> GetByIdAsync(
        IDbConnection connection, string userId, IDbTransaction? transaction = null)
    {
        var user = await connection.QuerySingleOrDefaultAsync<AppUser>(
            SelectSql + " WHERE u.UserId = @UserId", new { UserId = userId }, transaction);
        if (user is null)
        {
            return null;
        }

        var roles = await connection.QueryAsync<AppRoleLookup>(
            RolesSql + " WHERE ur.UserId = @UserId" + RolesOrderBySql, new { user.UserId }, transaction);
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

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");

    private sealed class UserRoleRow
    {
        public string UserId { get; set; } = string.Empty;
        public string RoleId { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
    }
}
