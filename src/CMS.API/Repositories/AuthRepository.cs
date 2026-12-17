using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class AuthRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : IAuthRepository
{
    public async Task<LoginCredential?> GetCredentialAsync(string userId)
    {
        const string sql = """
            SELECT UserId, UserName, IsActive, PasswordHash
            FROM dbo.AppUser
            WHERE UserId = @UserId;
            """;

        using var connection = connectionFactory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<LoginCredential>(sql, new { UserId = userId });
    }

    public async Task<IReadOnlyList<string>> GetRoleIdsAsync(string userId)
    {
        const string sql = "SELECT RoleId FROM dbo.AppUserRole WHERE UserId = @UserId ORDER BY RoleId;";

        using var connection = connectionFactory.CreateConnection();
        return (await connection.QueryAsync<string>(sql, new { UserId = userId })).AsList();
    }

    public async Task<bool> UpdateUserNameAsync(string userId, string userName)
    {
        // Only UserName: UserId, IsActive, password and roles are never touched here.
        const string sql = "UPDATE dbo.AppUser SET UserName = @UserName WHERE UserId = @UserId;";

        using var connection = connectionFactory.CreateConnection();
        return await UpdateAppUserAsync(connection, userId, sql, new { UserId = userId, UserName = userName });
    }

    public async Task<bool> UpdatePasswordAsync(string userId, string passwordHash, string? auditUserName = null)
    {
        const string sql = """
            UPDATE dbo.AppUser
            SET PasswordHash = @PasswordHash,
                PasswordUpdatedTime = GETDATE()
            WHERE UserId = @UserId;
            """;

        using var connection = connectionFactory.CreateConnection();
        return await UpdateAppUserAsync(connection, userId, sql, new { UserId = userId, PasswordHash = passwordHash }, auditUserName);
    }

    /// <summary>Runs an UPDATE of dbo.AppUser and writes its RowAudit row in the same transaction.</summary>
    private async Task<bool> UpdateAppUserAsync(
        System.Data.IDbConnection connection, string userId, string sql, object parameters, string? auditUserName = null)
    {
        using var transaction = await connection.OpenTransactionAsync();
        var before = await AppUserRepository.GetByIdAsync(connection, userId, transaction);
        if (before is null || await connection.ExecuteAsync(sql, parameters, transaction) == 0)
        {
            return false;
        }

        var after = (await AppUserRepository.GetByIdAsync(connection, userId, transaction))!;
        await audit.LogUpdateAsync(transaction, AppUserRepository.TableName, before, after, auditUserName);
        transaction.Commit();
        return true;
    }
}
