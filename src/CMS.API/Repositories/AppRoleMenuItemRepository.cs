using System.Data;
using CMS.API.Infrastructure;
using CMS.API.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CMS.API.Repositories;

/// <summary>
/// Saving a role's authorization locks, in this order: the role, the menu items involved, the role's grants.
/// MenuItemRepository also locks an item before its grants, so the two wait for each other instead of deadlocking.
/// </summary>
public class AppRoleMenuItemRepository(IDbConnectionFactory connectionFactory, IRowAuditWriter audit) : IAppRoleMenuItemRepository
{
    /// <summary>A role's authorization is part of the role, so its changes go into the history of the AppRole row.</summary>
    private const string AuditTableName = "AppRole";

    private const string SelectSql = """
        SELECT a.RoleId,
               a.MenuItemPkid
        FROM dbo.AppRoleMenuItem a
        """;

    private const string RoleSql = "SELECT r.pkid AS Pkid, r.RoleId FROM dbo.AppRole r WHERE r.RoleId = @RoleId";

    /// <summary>The same role, locked until the commit (UPDLOCK).</summary>
    private const string RoleLockedSql = "SELECT r.pkid AS Pkid, r.RoleId FROM dbo.AppRole r WITH (UPDLOCK) WHERE r.RoleId = @RoleId";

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

        // Before any grant is changed. The grants were read without keeping a lock on them.
        var existing = await LockItemsAsync(connection, transaction, before.MenuItemPkids.Union(menuItemPkids));
        if (!existing.IsSupersetOf(menuItemPkids))
        {
            return MenuWriteResult.Conflict;
        }

        // An item deleted since the grants were read took its grant along: not a change made here.
        before.MenuItemPkids = before.MenuItemPkids.Where(existing.Contains).ToList();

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
                // FK_AppRoleMenuItem_MenuItem or FK_AppRoleMenuItem_AppRole. Not expected: both rows are locked by now.
                return MenuWriteResult.Conflict;
            }
        }

        await audit.LogUpdateAsync(transaction, AuditTableName, before, after);
        transaction.Commit();
        return MenuWriteResult.Done;
    }

    /// <summary>
    /// Locks the items until the commit and returns the ones that exist. One statement for each, so that they are
    /// locked by pkid whatever the query plan; MenuItemRepository locks the items of a group in that order too.
    /// </summary>
    private static async Task<HashSet<int>> LockItemsAsync(
        IDbConnection connection, IDbTransaction transaction, IEnumerable<int> pkids)
    {
        var existing = new HashSet<int>();
        foreach (var pkid in pkids.Order())
        {
            if (await connection.QuerySingleOrDefaultAsync<int?>(
                    "SELECT i.pkid AS Pkid FROM dbo.MenuItem i WITH (UPDLOCK, INDEX(PK_MenuItem)) WHERE i.pkid = @Pkid",
                    new { Pkid = pkid }, transaction) is not null)
            {
                existing.Add(pkid);
            }
        }

        return existing;
    }

    private static async Task<MenuAuthorization?> GetByRoleIdAsync(
        IDbConnection connection, IDbTransaction? transaction, string roleId)
    {
        // When replacing, lock the role until the commit, so that two saves for it run one after the other.
        var sql = transaction is null ? RoleSql : RoleLockedSql;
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
