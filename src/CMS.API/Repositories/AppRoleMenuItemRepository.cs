using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CMS.API.Repositories;

public class AppRoleMenuItemRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : IAppRoleMenuItemRepository
{
    /// <summary>A role's authorization is part of the role, so its changes go into the history of the AppRole row.</summary>
    private const string AuditTableName = "AppRole";

    private const string SelectSql = """
        SELECT a.RoleId,
               a.MenuItemPkid
        FROM dbo.AppRoleMenuItem a
        """;

    public async Task<IEnumerable<AppRoleMenuItem>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QueryAsync<AppRoleMenuItem>(SelectSql);
    }

    public async Task<MenuAuthorization?> GetByRoleIdAsync(string roleId)
    {
        using var connection = connectionFactory.CreateConnection();
        return await GetByRoleIdAsync(connection, null, roleId);
    }

    public async Task<MenuWriteResult> ReplaceAsync(string roleId, IReadOnlyCollection<int> menuItemPkids)
    {
        using var connection = connectionFactory.CreateConnection();
        using var transaction = await connection.OpenTransactionAsync();
        var before = await GetByRoleIdAsync(connection, transaction, roleId);
        if (before is null)
        {
            return MenuWriteResult.NotFound; // disposing the uncommitted transaction rolls it back
        }

        // Duplicates and order are not changes. Use the stored RoleId, which may differ in case from the argument.
        var after = new MenuAuthorization
        {
            Pkid = before.Pkid,
            RoleId = before.RoleId,
            MenuItemPkids = menuItemPkids.Distinct().Order().ToList(),
        };
        if (after.MenuItemPkids.SequenceEqual(before.MenuItemPkids))
        {
            return MenuWriteResult.Done;
        }

        // n-n: delete-then-reinsert
        await connection.ExecuteAsync(
            "DELETE FROM dbo.AppRoleMenuItem WHERE RoleId = @RoleId;", new { after.RoleId }, transaction);
        if (after.MenuItemPkids.Count > 0)
        {
            try
            {
                await connection.ExecuteAsync(
                    "INSERT INTO dbo.AppRoleMenuItem (RoleId, MenuItemPkid) VALUES (@RoleId, @MenuItemPkid);",
                    after.MenuItemPkids.Select(pkid => new { after.RoleId, MenuItemPkid = pkid }).ToList(),
                    transaction);
            }
            catch (SqlException ex) when (ex.Number == SqlErrors.ForeignKeyViolation)
            {
                // FK_AppRoleMenuItem_MenuItem: an item is gone. It cannot be the role, which is locked since it was read.
                return MenuWriteResult.Conflict;
            }
        }

        await audit.LogUpdateAsync(transaction, AuditTableName, before, after);
        transaction.Commit();
        return MenuWriteResult.Done;
    }

    private static async Task<MenuAuthorization?> GetByRoleIdAsync(
        IDbConnection connection, IDbTransaction? transaction, string roleId)
    {
        // When replacing, lock the role until the commit, so that two saves for it run one after the other.
        var sql = "SELECT r.pkid AS Pkid, r.RoleId FROM dbo.AppRole r"
            + (transaction is null ? "" : " WITH (UPDLOCK)")
            + " WHERE r.RoleId = @RoleId";
        var authorization = await connection.QuerySingleOrDefaultAsync<MenuAuthorization>(sql, new { RoleId = roleId }, transaction);
        if (authorization is not null)
        {
            var grants = await connection.QueryAsync<AppRoleMenuItem>(
                SelectSql + " WHERE a.RoleId = @RoleId ORDER BY a.MenuItemPkid ASC", new { authorization.RoleId }, transaction);
            authorization.MenuItemPkids = grants.Select(a => a.MenuItemPkid).ToList();
        }

        return authorization;
    }
}
