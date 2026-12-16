using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;

namespace CMS.API.Repositories;

public class AuthRepository(IDbConnectionFactory connectionFactory) : IAuthRepository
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
        return await connection.ExecuteAsync(sql, new { UserId = userId, UserName = userName }) > 0;
    }

    public async Task<bool> UpdatePasswordAsync(string userId, string passwordHash)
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
}
